using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NiL.Http.Http1;
using NiL.Http.Http2;

namespace NiL.Http.Server
{
    public class RequestContext
    {
        private readonly ClientHandler _client;
        private readonly StreamHandle _streamHandle;
        private ResponseContext _response;

        internal RequestContext(HttpMessageMeta meta, ClientHandler client, StreamHandle streamHandle, Stream stream)
        {
            Meta = meta ?? throw new ArgumentNullException(nameof(meta));
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _streamHandle = streamHandle ?? throw new ArgumentNullException(nameof(streamHandle));
            Stream = stream ?? throw new ArgumentNullException(nameof(stream));
        }

        public HttpMessageMeta Meta { get; }

        public Stream Stream { get; }

        public bool IsResponseOpened => _response != null;

        public Task<ResponseContext> OpenResponse()
        {
            if (_response != null)
                throw new InvalidOperationException("Response already opened");

            var response = new ResponseContext(_client, Stream, _streamHandle);

            if (Interlocked.CompareExchange(ref _response, response, null) != null)
                throw new InvalidOperationException("Response already opened");

            if (response.Metadata is Http2MessageMeta http2Header)
            {
                var http2Stream = Stream as Http2Stream;

                if (http2Stream == null || http2Stream.ResponseOpened)
                    throw new InvalidOperationException("Inconsistent state");

                http2Stream.AdjustNotClosed();

                http2Stream.ResponseOpened = true;

                //if (closeImmediately)
                //{
                //    using var _ = await _streamHandle.Lock();

                //    http2Stream.AddOutputFrame(new HeadersFrame
                //    {
                //        Flags = FrameFlags.EndHeaders,
                //        HeaderBlockFragment = http2Header.Serialize(_client.OutputHPack),
                //        StreamIdentifier = http2Stream.StreamIdentifier,
                //    });

                //    await http2Stream.Flush(closeImmediately, false);
                //}
            }
            else if (response.Metadata is Http1MessageMeta http1Meta)
            {
                //http1Meta.WriteToHttp1Stream(response.Stream);
            }
            else
            {
                throw new NotImplementedException("Unknown header type " + response.Metadata.GetType().FullName);
            }

            //if (closeImmediately)
            //{
            //    _response.Dispose();
            //    return null;
            //}

            return Task.FromResult(_response);
        }
    }
}
