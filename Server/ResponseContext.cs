using System;
using System.IO;
using System.Threading.Tasks;
using NiL.Http.Http1;
using NiL.Http.Http2;
using NiL.Http.Http2.Frames;

namespace NiL.Http.Server
{
    public class ResponseContext : IAsyncDisposable
    {
        private bool _metaSent;
        private readonly ClientHandler _client;
        private readonly StreamHandle _streamHandle;
        private readonly Stream _stream;

        public HttpMessageMeta Metadata { get; }

        public Stream Stream
        {
            get
            {
                if (!_metaSent)
                    throw new InvalidOperationException("Meta not sent");

                return _stream;
            }
        }

        internal ResponseContext(ClientHandler client, Stream stream, StreamHandle streamHandle)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _stream = stream ?? throw new ArgumentNullException(nameof(stream));
            _streamHandle = streamHandle ?? throw new ArgumentNullException(nameof(streamHandle));

            Metadata = _client.Protocol switch
            {
                Protocol.Http1 => new Http1MessageMeta(HttpMetaSide.Server),
                Protocol.Http2 => new Http2MessageMeta(HttpMetaSide.Server),
                _ => throw new NotImplementedException("Unknown protocol " + _client.Protocol)
            };
        }

        public async Task SendMeta()
        {
            if (_metaSent)
                throw new InvalidOperationException("Meta sent");

            if (Metadata is Http2MessageMeta http2Header)
            {
                var http2Stream = _stream as Http2Stream;

                if (http2Stream == null || !http2Stream.ResponseOpened)
                    throw new InvalidOperationException("Inconsistent state");

                http2Stream.AdjustNotClosed();

                using var _ = await _streamHandle.Lock();

                http2Stream.SetOutputContentLength(http2Header.ContentLength);

                http2Stream.AddOutputFrame(new HeadersFrame
                {
                    Flags = (http2Header.ContentLength == 0 ? FrameFlags.EndStream : 0) | FrameFlags.EndHeaders,
                    HeaderBlockFragment = http2Header.Serialize(_client.OutputHPack),
                    StreamIdentifier = http2Stream.StreamIdentifier,
                });

                await http2Stream.FlushAsync(false, false);
            }
            else if (Metadata is Http1MessageMeta http1Meta)
            {
                http1Meta.WriteToHttp1Stream(_stream);
            }
            else
            {
                throw new NotImplementedException("Unknown header type " + Metadata.GetType().FullName);
            }

            _metaSent = true;
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                if (!_metaSent)
                    await SendMeta();
            }
            catch
            {
                throw;
            }

            if (_stream is Http2Stream http2Stream)
            {
                try
                {
                    if (http2Stream.State == StreamState.Closed)
                        return;

                    if (http2Stream.State == StreamState.Open)
                        http2Stream.State = StreamState.HalfClosedLocal;

                    http2Stream.AddOutputFrame(new ResetFrame
                    {
                        StreamIdentifier = http2Stream.StreamIdentifier,
                        Flags = FrameFlags.EndStream,
                    });

                    var attempt = 0;
                    await http2Stream.FlushAsync(true);

                    while (http2Stream.HasOutputFrames && ++attempt < 1000)
                    {
                        await Task.Delay(100);
                        await http2Stream.FlushAsync(true);
                    }
                }
                catch
                {
                    throw;
                }

                _streamHandle.Done();
            }

            _stream.Flush();
        }
    }
}