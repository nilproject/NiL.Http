using System.Text;
using System;
using NiL.Http.Http2.Errors;
using NiL.Http.Server;

namespace NiL.Http.Http2
{
    public sealed class Http2MessageMeta : HttpMessageMeta
    {
        public Http2MessageMeta(HttpMetaSide side) : base(side)
        {
        }

        public static unsafe HttpMessageMeta ParseMeta(HttpMetaSide side, HPack inputHPack, ArraySegment<byte> headerBytes)
        {
            fixed (byte* buffer = &headerBytes.Array[headerBytes.Offset])
            {
                var header = new Http2MessageMeta(side);
                header.Version = "HTTP/2";
                var pos = 0;
                var literalSize = 0;
                var pseudoFieldOccurance = default(PseudoField);
                for (; pos < headerBytes.Count; pos += literalSize)
                {
                    var kvp = inputHPack.DecodeLiteral(new ReadOnlySpan<byte>(buffer + pos, headerBytes.Count - pos), out literalSize);

                    switch (kvp.Key)
                    {
                        case Http2Constants.Authority:
                        {
                            pseudoFieldOccured(ref pseudoFieldOccurance, PseudoField.Authority);

                            header.Host = kvp.Value;
                            break;
                        }

                        case Http2Constants.MethodPseudoField:
                        {
                            pseudoFieldOccured(ref pseudoFieldOccurance, PseudoField.Method);

                            header.Method = new HttpMethod(kvp.Value);
                            break;
                        }

                        case "x-http2-method":
                        {
                            if ((pseudoFieldOccurance & PseudoField.Method) != 0)
                                break;

                            pseudoFieldOccurance |= PseudoField.Method;

                            header.Method = new HttpMethod(kvp.Value);
                            break;
                        }

                        case Http2Constants.PathPseudoField:
                        {
                            pseudoFieldOccured(ref pseudoFieldOccurance, PseudoField.Path);

                            var queryDelimiter = kvp.Value.IndexOf('?');
                            header.Path = kvp.Value;
                            header.Query = header.Path.Substring((header.Path.Length + queryDelimiter) % header.Path.Length + 1);
                            if (queryDelimiter >= 0)
                                header.Path = header.Path[0..queryDelimiter];
                            break;
                        }

                        case Http2Constants.SchemePseudoField:
                        {
                            pseudoFieldOccured(ref pseudoFieldOccurance, PseudoField.Scheme);

                            header.Scheme = kvp.Value;
                            break;
                        }

                        case Http2Constants.StatusPseudoField:
                        {
                            if (side == HttpMetaSide.Client)
                                throw new Http2Error(":status in request is not allowed", ErrorCode.ProtocolError);

                            int.TryParse(kvp.Value, out var status);
                            header.Status = (StatusCode)status;
                            break;
                        }

                        case "content-type":
                        {
                            var contentType = kvp.Value;
                            int eni = contentType.IndexOf("charset");
                            if (eni != -1)
                            {
                                string enc = contentType.Substring(eni + 8);
                                contentType = contentType.Substring(0, eni);
                                header.Encoding = Encoding.GetEncoding(enc);
                            }

                            header.ContentType = new MimeType(contentType);
                            break;
                        }

                        case "content-length":
                        {
                            long.TryParse(kvp.Value, out var contentLength);
                            header.ContentLength = contentLength;
                            break;
                        }

                        case "cookie":
                        {
                            var cookieItems = kvp.Value.Split(';');
                            foreach (var cookie in cookieItems)
                            {
                                if (cookie.Contains('='))
                                {
                                    var sc = cookie.Split('=', 2);
                                    header.Cookies.Add(Cookie.CreateUnsafe(sc[0].Trim(), sc[1].Trim()));
                                }
                                else
                                {
                                    header.Cookies.Add(Cookie.CreateUnsafe(cookie.Trim(), string.Empty));
                                }
                            }

                            break;
                        }

                        default:
                        {
                            header.Headers[kvp.Key] = kvp.Value;
                            break;
                        }
                    }
                }

                // disabled. there are too many clients that missing some pseudofields
                //const PseudoField pseudoFieldExpected = PseudoField.Method | PseudoField.Scheme | PseudoField.Authority | PseudoField.Path;
                //if (pseudoFieldOccurance is not pseudoFieldExpected)
                //    throw new Http2Error("missing field(s): " + (pseudoFieldOccurance ^ pseudoFieldExpected).ToString().Replace(" |", ",") + "", ErrorCode.Http1Required);

                return header;
            }
        }

        private static void pseudoFieldOccured(ref PseudoField pseudoHeaderOccurance, PseudoField pseudoField)
        {
            if ((pseudoHeaderOccurance & pseudoField) != 0)
                throw new Http2Error(pseudoField + " duplicated", ErrorCode.ProtocolError);
            pseudoHeaderOccurance |= pseudoField;
        }

        public byte[] Serialize(HPack hPack)
        {
            var result = new Tools.BigEndianWriteBuffer(512);

            if (Side == HttpMetaSide.Server)
                result.Bytes(hPack.EncodeLiteral(Http2Constants.StatusPseudoField, ((int)Status).ToString(), Indexing.Allow, true));
            else if (Side == HttpMetaSide.Client)
            {
                result.Bytes(hPack.EncodeLiteral(Http2Constants.Authority, Host.ToString(), Indexing.Allow, true));
                result.Bytes(hPack.EncodeLiteral(Http2Constants.MethodPseudoField, Method.ToString(), Indexing.Allow, true));
                result.Bytes(hPack.EncodeLiteral(Http2Constants.PathPseudoField, Path, Indexing.Allow, true));
                result.Bytes(hPack.EncodeLiteral(Http2Constants.SchemePseudoField, Scheme, Indexing.Allow, true));
            }

            if (Side == HttpMetaSide.Server || Method == HttpMethod.Post)
            {
                if (!string.IsNullOrWhiteSpace(ContentType.Type))
                {
                    var type = ContentType.Type;
                    if (Encoding != Encoding.ASCII)
                        type += "; charset=" + Encoding.WebName;

                    result.Bytes(hPack.EncodeLiteral(Http2Constants.ContentTypeField, toLower(type), Indexing.Allow, true));
                }

                result.Bytes(hPack.EncodeLiteral(Http2Constants.ContentLengthField, toLower(ContentLength.ToString()), Indexing.Allow, true));
            }

            foreach (var kvp in Headers)
            {
                result.Bytes(
                    hPack.EncodeLiteral(toLower(kvp.Key), kvp.Value, Indexing.Allow, true));
            }

            var cookieKey = Side == HttpMetaSide.Server ? "set-cookie" : "cookie";
            for (var i = 0; i < Cookies.Count; i++)
            {
                result.Bytes(
                    hPack.EncodeLiteral(cookieKey, Cookies[i].ToString(), Indexing.Never, false));
            }

            var buf = result.Buffer;
            Array.Resize(ref buf, result.Length);

            return buf;
        }

        private static unsafe string toLower(string v)
        {
            for (var i = 0; i < v.Length; i++)
            {
                if (v[i] >= 'A' && v[i] <= 'Z')
                {
                    var buffer = stackalloc char[v.Length];
                    for (i = 0; i < v.Length; i++)
                    {
                        buffer[i] = v[i];
                        if (buffer[i] >= 'A' && buffer[i] <= 'Z')
                            buffer[i] = (char)(buffer[i] - 'A' + 'a');
                    }

                    return new string(buffer, 0, v.Length);
                }
            }

            return v;
        }
    }
}
