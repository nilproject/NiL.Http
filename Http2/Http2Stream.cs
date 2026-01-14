using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NiL.Http.Http2.Frames;
using NiL.Http.Server;
using NiL.Tools;

namespace NiL.Http.Http2
{
    internal sealed class Http2Stream : Stream
    {
        private readonly Queue<FrameBase> _inputFrames = new Queue<FrameBase>();
        private readonly Queue<FrameBase> _outputFrames = new Queue<FrameBase>();
        private readonly Stream _targetStream;
        private readonly ClientHandler _client;
        private readonly BigEndianWriteBuffer _writteBuffer = new BigEndianWriteBuffer();

        private int _inputFramePos = 0;
        private int _outputFramePos = 0;
        private Task _flushTask = Task.CompletedTask;

        private long _inputContentLength;
        private long _inputContentPosition;
        private long _outputContentLength = long.MaxValue;
        private long _outputContentPosition;

        public override int WriteTimeout { get; set; }

        public override int ReadTimeout { get; set; }

        public override bool CanTimeout => true;

        public Http2Stream(int inputWindowSize, int outputWindowSize, StreamHandle parentHandle, Stream targetStream, int streamIdentifier, ClientHandler owner)
        {
            InputWindowSize = inputWindowSize;
            RemoteWindowSize = outputWindowSize;
            _targetStream = targetStream ?? throw new ArgumentNullException(nameof(targetStream));
            StreamIdentifier = streamIdentifier;
            _client = owner;
            Handle = new StreamHandle("Stream #" + streamIdentifier);
            Handle.Parent = parentHandle ?? throw new ArgumentNullException(nameof(parentHandle));
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            if (disposing)
            {
                State = (StreamState)Math.Max((int)State, (int)StreamState.Closed);
            }
        }

        public int StreamIdentifier { get; }

        public bool ResponseOpened { get; internal set; }

        public StreamHandle Handle { get; }

        public StreamState State { get; internal set; }

        public int Weight { get; set; }

        public bool HasOutputFrames => _outputFrames.Count != 0;

        public override void Flush() => FlushAsync(true).GetAwaiter().GetResult();

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            return _flushTask = _flushTask
                .ContinueWith(_ => FlushAsync(true), cancellationToken)
                .Unwrap();
        }

        private volatile int _concurentFlushes = 0;

        public async Task FlushAsync(bool flushTarget, bool lockStreams = true)
        {
            Interlocked.Increment(ref _concurentFlushes);

            var timeoutWatch = new Stopwatch();

            if (WriteTimeout > 0)
                timeoutWatch.Start();

            while (HasOutputFrames)
            {
                if (timeoutWatch.ElapsedMilliseconds > WriteTimeout)
                    throw new TimeoutException();

                //adjustNotClosed(); // в _outputFrames могут быть header пакеты. Их необходимо отправить. На той стороне разберутся

                var maxFrameSize = Math.Min(11 << 12, MaxFrameSize);

                IDisposable lockHolder = null;
                if (lockStreams)
                    lockHolder = await Handle.Lock();

                try
                {
                    while (_outputFrames.Count > 0 && RemoteWindowSize > 0 && _client.RemoteWindowSize > 0)
                    {
                        if (_outputFrames.Count == 0)
                            break;

                        var frame = _outputFrames.Peek();

                        _writteBuffer.ResetSize();

                        if (State >= StreamState.Closed && frame is not HeadersFrame and not ResetFrame)
                            continue;

                        switch (frame)
                        {
                            case HeadersFrame headersFrame when frame.Length > maxFrameSize:
                            {
                                if (State == StreamState.Idle)
                                    State = StreamState.Open;

                                while (_outputFramePos < headersFrame.HeaderBlockFragment.Count)
                                {
                                    _writteBuffer.ResetSize();

                                    var bytesToWrite = Math.Min(
                                        maxFrameSize - FrameBase.HeaderSize,
                                        headersFrame.HeaderBlockFragment.Count - _outputFramePos);

                                    var chunk = new ArraySegment<byte>(
                                        headersFrame.HeaderBlockFragment.Array,
                                        headersFrame.HeaderBlockFragment.Offset + _outputFramePos,
                                        bytesToWrite);

                                    _outputFramePos += bytesToWrite;

                                    if (_outputFramePos == chunk.Count)
                                    {
                                        new HeadersFrame
                                        {
                                            ExclusivePriority = headersFrame.ExclusivePriority,
                                            StreamDependency = headersFrame.StreamDependency,
                                            StreamIdentifier = headersFrame.StreamIdentifier,
                                            Weight = headersFrame.Weight,
                                            HeaderBlockFragment = chunk,
                                            Flags = headersFrame.Flags & FrameFlags.Priority,
                                        }
                                        .WriteTo(_writteBuffer);
                                    }
                                    else
                                    {
                                        new ContinuationFrame
                                        {
                                            HeaderBlockFragment = chunk,
                                            StreamIdentifier = headersFrame.StreamIdentifier,
                                            Flags = _outputFramePos == headersFrame.HeaderBlockFragment.Count ? FrameFlags.EndHeaders : default
                                        }
                                        .WriteTo(_writteBuffer);
                                    }

                                    _targetStream.Write(_writteBuffer);
                                }

                                _outputFramePos = 0;
                                _outputFrames.Dequeue();

                                break;
                            }

                            case DataFrame dataFrame:
                            {
                                if (_outputFrames.Count == 1
                                    && (State == StreamState.HalfClosedLocal || State == StreamState.Closed))
                                    frame.Flags |= FrameFlags.EndStream;

                                if (_outputFramePos == 0
                                    && frame.Length <= maxFrameSize - FrameBase.HeaderSize
                                    && frame.Length <= Math.Min(RemoteWindowSize, _client.RemoteWindowSize)
                                    && frame.Length <= maxFrameSize - FrameBase.HeaderSize)
                                {
                                    goto default;
                                }

                                var tempDataFrame = new DataFrame
                                {
                                    StreamIdentifier = dataFrame.StreamIdentifier,
                                };

                                for (; ; )
                                {
                                    _writteBuffer.ResetSize();

                                    var bytesToWrite = Math.Min(
                                        maxFrameSize - FrameBase.HeaderSize,
                                        Math.Min(
                                            Math.Min(RemoteWindowSize, _client.RemoteWindowSize),
                                            dataFrame.Data.Count - _outputFramePos));

                                    if (bytesToWrite == 0)
                                        break;

                                    var chunk = new ArraySegment<byte>(
                                        dataFrame.Data.Array,
                                        dataFrame.Data.Offset + _outputFramePos,
                                        bytesToWrite);

                                    _outputFramePos += bytesToWrite;

                                    if (_outputFramePos == dataFrame.Data.Count)
                                    {
                                        tempDataFrame.Flags = dataFrame.Flags;
                                    }

                                    tempDataFrame.Data = chunk;
                                    tempDataFrame.WriteHeaderTo(_writteBuffer);

                                    _targetStream.Write(new ReadOnlySpan<byte>(_writteBuffer.Buffer, 0, _writteBuffer.Length));
                                    _targetStream.Write(chunk);

                                    RemoteWindowSize -= bytesToWrite;
                                    _client.RemoteWindowSize -= bytesToWrite;

                                    if (_outputFramePos == dataFrame.Data.Count)
                                    {
                                        _outputFrames.Dequeue();
                                        _outputFramePos = 0;
                                        break;
                                    }
                                }

                                break;
                            }

                            case WindowUpdateFrame windowUpdateFrame:
                            {
                                if (windowUpdateFrame.StreamIdentifier == StreamIdentifier)
                                {
                                    lock (_inputFrames)
                                    {
                                        InputWindowSize += windowUpdateFrame.WindowSizeIncrement;
                                    }
                                }

                                if (windowUpdateFrame.StreamIdentifier == 0)
                                {
                                    _client.LocalWindowSize += windowUpdateFrame.WindowSizeIncrement;
                                }

                                goto default;
                            }

                            default:
                                frame.WriteTo(_writteBuffer);
                                _targetStream.Write(new ReadOnlySpan<byte>(_writteBuffer.Buffer, 0, _writteBuffer.Length));
                                _outputFrames.Dequeue();
                                break;
                        }
                    }
                }
                finally
                {
                    lockHolder?.Dispose();
                }

                if (flushTarget)
                    _targetStream.Flush();

                if (HasOutputFrames)
                    await Task.Delay(100); // если мы здесь, значит закончилось окно на той стороне.
                                           // Нужно подождать расширения окна
            }

            Interlocked.Decrement(ref _concurentFlushes);
        }

        public void AdjustNotClosed()
        {
            if (State >= StreamState.Closed)
            {
                Handle.Done();

                if (State == StreamState.Reset)
                    throw new StreamHasBeenResetException("Stream #" + StreamIdentifier + " has been reset");

                throw new InvalidOperationException("Stream #" + StreamIdentifier + " has been closed");
            }
        }

        public unsafe override void Write(ReadOnlySpan<byte> buffer)
        {
            AdjustNotClosed();

            _outputContentPosition += buffer.Length;

            AddOutputFrame(new DataFrame
            {
                Data = buffer.ToArray(),
                Flags = _outputContentPosition >= _outputContentLength ? FrameFlags.EndStream : FrameFlags.None,
                StreamIdentifier = StreamIdentifier,
            });
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (buffer.Length < offset + count)
                throw new ArgumentOutOfRangeException(nameof(offset) + " + " + nameof(count) + " > " + nameof(buffer) + "." + nameof(Array.Length));

            Write(new ReadOnlySpan<byte>(buffer, offset, count));
        }

        internal void AddOutputFrame(FrameBase frame)
        {
            if (frame.StreamIdentifier != StreamIdentifier)
                throw new ArgumentException("Invalid StreamIdentifier");

            // adjustNotClosed();

            lock (_outputFrames)
            {
                _outputFrames.Enqueue(frame);
            }
        }

        internal void AddInputFrame(FrameBase frame)
        {
            if (frame.StreamIdentifier != StreamIdentifier)
                throw new ArgumentException("Invalid StreamIdentifier");

            // adjustNotClosed();

            if (frame is WindowUpdateFrame windowUpdateFrame)
            {
                lock (_outputFrames)
                {
                    if (RemoteWindowSize + windowUpdateFrame.WindowSizeIncrement < 0)
                        throw new InvalidOperationException("Flow control error");

                    RemoteWindowSize += windowUpdateFrame.WindowSizeIncrement;
                }
            }

            lock (_inputFrames)
            {
                if (frame is DataFrame dataFrame)
                {
                    InputWindowSize -= dataFrame.Length;

                    if (InputWindowSize < 0)
                        throw new InvalidOperationException("Flow control error");
                }

                _inputFrames.Enqueue(frame);
            }
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var readed = 0;
            while (readed < count && _inputFrames.Count > 0)
            {
                lock (_inputFrames)
                {
                    var frame = _inputFrames.Peek();
                    if (frame is not DataFrame dataFrame)
                    {
                        processFrame(_inputFrames.Dequeue());
                        continue;
                    }

                    if (dataFrame.Data.Count == _inputFramePos)
                    {
                        _inputFramePos = 0;
                        _inputFrames.Dequeue();
                        continue;
                    }

                    while (readed < count && _inputFramePos < dataFrame.Data.Count)
                    {
                        buffer[offset++] = dataFrame.Data[_inputFramePos++];
                        readed++;
                    }
                }
            }

            if (readed != 0)
            {
                lock (_outputFrames)
                {
                    _outputFrames.Enqueue(new WindowUpdateFrame
                    {
                        StreamIdentifier = StreamIdentifier,
                        WindowSizeIncrement = readed,
                    });

                    _outputFrames.Enqueue(new WindowUpdateFrame
                    {
                        StreamIdentifier = 0,
                        WindowSizeIncrement = readed,
                    });

                    _inputContentPosition += readed;
                }

                Flush();
            }

            return readed;
        }

        private void processFrame(FrameBase frame)
        {
            switch (frame)
            {
                case WindowUpdateFrame windowUpdateFrame:
                {
                    RemoteWindowSize += windowUpdateFrame.WindowSizeIncrement;
                    break;
                }

                default:
                    throw new NotImplementedException();
            }
        }

        public async Task CloseAsync()
        {
            //using var _ = await Handle.Lock();

            var state = (StreamState)Math.Max((int)State, (int)StreamState.Closed);

            Handle.Done();

            _outputFrames.Clear();
            _inputFrames.Clear();

            State = state;
            base.Close();
        }

        public override void Close()
        {
            CloseAsync().Wait();
        }

        internal void SetInputContentLength(long length)
        {
            _inputContentLength = length;
        }

        internal void SetOutputContentLength(long length)
        {
            _outputContentLength = length;
        }

        #region stream base
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => _inputContentLength;

        public override long Position { get => _inputContentPosition; set => throw new NotSupportedException(); }

        public int MaxFrameSize { get; internal set; }

        public int InputWindowSize { get; private set; }

        public int RemoteWindowSize { get; private set; }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }
        #endregion
    }
}
