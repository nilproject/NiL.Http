using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using NiL.Cryptography.Tls;

namespace NiL.Http.Server
{
    internal sealed class ConnectionStream : Stream
    {
        private readonly Socket _socket;
        private readonly Stream _stream;

        private ConnectionStream()
        {
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            _socket?.Disconnect(false);
            _socket?.Dispose();
            _stream.Dispose();
        }

        internal ConnectionStream(TlsStream stream)
        {
            if (stream == null)
                throw new ArgumentNullException();

            _stream = stream;
        }

        internal ConnectionStream(TcpClient tcpClient)
        {
            if (tcpClient == null || tcpClient.Client is null)
                throw new ArgumentNullException();

            _socket = tcpClient.Client;
            _stream = tcpClient.GetStream();
        }

        internal ConnectionStream(Socket socket)
        {
            if (socket == null)
                throw new ArgumentNullException();

            _socket = socket;
            _stream = new NetworkStream(socket);
        }

        public bool Connected
        {
            get
            {
                return _socket.Connected;
            }
        }

        public int Available
        {
            get
            {
                if (_stream is NetworkStream)
                    return _socket.Available;

                if (_stream is TlsStream tlsStream)
                    return tlsStream.Available;

                throw new InvalidOperationException();
            }
        }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override void Flush()
        {
            _stream.Flush();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var readCount = _stream.Read(buffer, offset, count);
            //ContentBytesLeft -= readCount;
            return readCount;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            _stream.Write(buffer);
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            _stream.Write(buffer, offset, count);
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            return _stream.WriteAsync(buffer, offset, count, cancellationToken);
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            return _stream.WriteAsync(buffer, cancellationToken);
        }

        public override IAsyncResult BeginWrite(byte[] buffer, int offset, int count, AsyncCallback callback, object state)
        {
            return _stream.BeginWrite(buffer, offset, count, callback, state);
        }
    }
}
