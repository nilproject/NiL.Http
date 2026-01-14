using System;
using System.Collections.Generic;
using System.Text;
using NiL.Http.Server;

namespace NiL.Http.Http1
{
    public sealed class Http1MessageMeta : HttpMessageMeta
    {
        public Http1MessageMeta(HttpMetaSide side) : base(side)
        {
        }

        public static Http1MessageMeta ParseRequestMeta(byte[] bytes)
        {
            var meta = new Http1MessageMeta(HttpMetaSide.Client);
            meta.Version = "HTTP/1.1";
            meta.Status = StatusCode.None;
            int startIndex = 0;
            int length = 0;

            selectNextToken(bytes, ref startIndex, ref length);
            if (length == 0)
                return meta;

            meta.Method = new HttpMethod(Encoding.ASCII.GetString(bytes, 0, length));

            selectNextToken(bytes, ref startIndex, ref length);
            if (length == 0)
                return meta;

            meta.Path = Encoding.ASCII.GetString(bytes, startIndex, length);
            meta.Query = meta.Path.Substring((meta.Path.Length + meta.Path.IndexOf('?')) % meta.Path.Length + 1);

            if (meta.Path.Contains(":"))
                meta.Scheme = meta.Path.Substring(0, meta.Path.IndexOf(":"));
            else
                meta.Scheme = "http";

            if (meta.Query != "")
                meta.Path = meta.Path.Substring(0, meta.Path.Length - meta.Query.Length - 1);

            selectNextToken(bytes, ref startIndex, ref length);
            if (length == 0)
                return meta;

            meta.Version = Encoding.ASCII.GetString(bytes, startIndex, length);

            meta.Encoding = Encoding.Default;

            for (; ; )
            {
                if (!skipNewLine(bytes, ref startIndex, ref length))
                    throw new InvalidOperationException();

                if (skipNewLine(bytes, ref startIndex, ref length))
                    break;

                selectNextToken(bytes, ref startIndex, ref length);
                if (length == 0)
                    return meta;

                if (bytes[startIndex + length - 1] != ':')
                    throw new InvalidOperationException();

                var headerKey = Encoding.ASCII.GetString(bytes, startIndex, length - 1);

                switch (true)
                {
                    case true when string.Compare(headerKey, "host", StringComparison.OrdinalIgnoreCase) == 0:
                    {
                        selectNextToken(bytes, ref startIndex, ref length);
                        if (length == 0)
                            return meta;

                        var headerValue = Encoding.ASCII.GetString(bytes, startIndex, length);
                        meta.Host = headerValue;
                        break;
                    }

                    case true when string.Compare(headerKey, "content-type", StringComparison.OrdinalIgnoreCase) == 0:
                    {
                        selectNextToken(bytes, ref startIndex, ref length);
                        if (length == 0)
                            return meta;

                        var headerValue = Encoding.ASCII.GetString(bytes, startIndex, length);
                        var ct = headerValue;
                        int eni = ct.IndexOf("charset");
                        if (eni != -1)
                        {
                            string enc = ct.Substring(eni + 8);
                            ct = ct.Substring(0, eni);
                            meta.Encoding = Encoding.GetEncoding(enc);
                        }

                        meta.ContentType = new MimeType(ct);
                        break;
                    }

                    case true when string.Compare(headerKey, "cookie", StringComparison.OrdinalIgnoreCase) == 0:
                    {
                        startIndex += length;
                        while (bytes[startIndex] != '\n' && char.IsWhiteSpace((char)bytes[startIndex]))
                            startIndex++;

                        length = 0;
                        while (bytes[startIndex + length] != '\n')
                            length++;

                        while (length > 0)
                        {
                            var eqIndex = Array.IndexOf(bytes, (byte)'=', startIndex, length);

                            var endIndex = Array.IndexOf(bytes, (byte)';', startIndex, length);
                            if (endIndex < 0)
                                endIndex = startIndex + length;

                            var nextStart = endIndex + 1;
                            endIndex--;

                            while (endIndex > startIndex && char.IsWhiteSpace((char)bytes[endIndex]))
                                endIndex--;

                            var cookieName = Encoding.ASCII.GetString(bytes, startIndex, eqIndex - startIndex);

                            var cookieValue = Encoding.ASCII.GetString(bytes, eqIndex + 1, endIndex - eqIndex);
                            if (cookieValue.Length > 1 && cookieValue[0] == '"' && cookieValue[cookieValue.Length - 1] == '"')
                                cookieValue = cookieValue.Substring(1, cookieValue.Length - 2);

                            meta.Cookies.Add(Cookie.CreateUnsafe(cookieName, cookieValue));

                            length -= nextStart - startIndex;
                            startIndex = nextStart;

                            while (length > 0 && bytes[startIndex] != '\n' && char.IsWhiteSpace((char)bytes[startIndex]))
                            {
                                startIndex++;
                                length--;
                            }
                        }

                        break;
                    }

                    case true when string.Compare(headerKey, "content-length", StringComparison.OrdinalIgnoreCase) == 0:
                    {
                        selectNextToken(bytes, ref startIndex, ref length);
                        if (length == 0)
                            return meta;

                        var headerValue = Encoding.ASCII.GetString(bytes, startIndex, length);
                        long.TryParse(headerValue, out var contentLength);
                        meta.ContentLength = contentLength;
                        break;
                    }

                    default:
                    {
                        startIndex += length;

                        while (char.IsWhiteSpace((char)bytes[startIndex]))
                            startIndex++;

                        length = startIndex;

                        while (bytes[length] != '\n' && bytes[length] != '\r')
                            length++;

                        length -= startIndex;

                        meta.Headers[headerKey] = Encoding.ASCII.GetString(bytes, startIndex, length);
                        break;
                    }
                }
            }

            if (meta.Host is null && meta.Path.Contains("//"))
                meta.Host = meta.Path.Split("//")[1].Split('/', 2)[0];

            return meta;
        }

        private static bool skipNewLine(byte[] header, ref int startPos, ref int length)
        {
            startPos += length;
            length = 0;

            if (header[startPos] == '\r')
            {
                startPos++;
                if (header[startPos] != '\n')
                {
                    startPos--;
                    return false;
                }
            }
            else if (header[startPos] != '\n')
            {
                return false;
            }

            startPos++;
            return true;
        }

        private static void selectNextToken(byte[] header, ref int startPos, ref int length)
        {
            startPos += length;

            while (header.Length > length
                && header[startPos] != '\n'
                && char.IsWhiteSpace((char)header[startPos])
                && header[length] != 0)
                startPos++;

            if (header[startPos] == 0)
            {
                length = 0;
                return;
            }

            length = startPos;

            do
                length++;
            while (header.Length > length
                && !char.IsWhiteSpace((char)header[length])
                && header[length] != 0);

            length -= startPos;
        }

        public string FormatHttp1Meta()
        {
            if (Version is null)
                Version = "HTTP/1.1";

            List<KeyValuePair<string, string>> headers = new List<KeyValuePair<string, string>>();
            foreach (var f in Headers)
                headers.Add(new KeyValuePair<string, string>(f.Key, f.Value));

            if (!string.IsNullOrWhiteSpace(ContentType.Type))
            {
                var type = ContentType.Type;
                if (Encoding != Encoding.ASCII)
                    type += "; charset=" + Encoding.WebName;

                headers.Add(new KeyValuePair<string, string>("Content-Type", type));
            }

            if (Status != StatusCode.None)
            {
                for (var i = 0; i < Cookies.Count; i++)
                    headers.Add(new KeyValuePair<string, string>("Set-Cookie", Cookies[i].ToString()));
            }
            else
            {
                for (var i = 0; i < Cookies.Count; i++)
                    headers.Add(new KeyValuePair<string, string>("Cookie", Cookies[i].ToString()));
            }

            headers.Sort((x, y) => string.CompareOrdinal(x.Key, y.Key));

            StringBuilder res = new StringBuilder();
            if (Status == StatusCode.None)
            {
                res.Append(Method.ToString()).Append(" ").Append(Path).Append(" ")
                    .Append(Version).Append("\n")
                    .Append("Host: ")
                    .Append(Host).Append("\n");
            }
            else
            {
                res.Append(Version).Append(" ").Append((int)Status).Append(" ")
                    .Append(Status.ToString()).Append("\n");
            }

            for (int i = 0; i < headers.Count; i++)
            {
                var startPos = res.Length;
                res.Append(headers[i].Key);
                decorateHeader(res, startPos);

                res.Append(": ")
                    .Append(headers[i].Value)
                    .Append("\n");
            }

            if (Status != StatusCode.None)
                res.Append("Content-Length: ").Append(ContentLength);

            res.Append("\n\n");

            return res.ToString();
        }

        private static void decorateHeader(StringBuilder res, int startPos)
        {
            var upper = true;
            for (var i = startPos; i < res.Length; i++)
            {
                if (upper)
                {
                    if (res[i] >= 'a' && res[i] <= 'z')
                        res[i] = (char)(res[i] - 'a' + 'A');
                }
                else
                {
                    if (res[i] >= 'A' && res[i] <= 'Z')
                        res[i] = (char)(res[i] - 'A' + 'a');
                }

                upper = false;

                if (res[i] == '-')
                    upper = true;
            }
        }
    }
}
