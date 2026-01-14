using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NiL.Cryptography.Tls;
using NiL.Http.Html;
using NiL.Http.Http1;
using NiL.Http.Http2;
using NiL.Http.Http2.Errors;
using NiL.Http.Http2.Frames;
using NiL.Tools;

namespace NiL.Http.Server
{
    internal sealed class ClientHandler : IDisposable
    {
        private readonly static int _ReceiveTimeout = (int)TimeSpan.FromSeconds(10).TotalMilliseconds;

        // common

        public Task CurrentTask { get; private set; }

        public int LastActivity;
        public bool Secure;
        public TlsSession TlsSession { get; private set; }
        public ConnectionStream Stream;
        public Protocol Protocol;
        public event AsyncEventHandler<RequestReceivedEventArgs> RequestReceived;

        public bool Connected => _socket.Connected;
        public bool HasDataAvailable => _socket.Available != 0;

        // http2
        public bool WaitForHttp2Preface { get; private set; } = true;
        public HPack OutputHPack { get; private set; }
        public int RemoteWindowSize = Http2Constants.InitialWindowSize;
        public int LocalWindowSize = Http2Constants.InitialWindowSize;

        private FrameType _prevFrameType = FrameType.Unknown;
        private FrameExtractor _http2FrameExtractor;
        private Dictionary<int, BigEndianWriteBuffer> _headers;
        private Dictionary<int, Http2Stream> _streams;
        private HPack _inputHPack;
        private readonly Socket _socket;

        private readonly Dictionary<Setting, int> _remoteSettings = new Dictionary<Setting, int>
        {
            [Setting.InitialWindowSize] = Http2Constants.InitialWindowSize,
            [Setting.MaxFrameSize] = 1 << 14,
        };

        public readonly StreamHandle RootStreamHandle = new StreamHandle(nameof(RootStreamHandle));
        private readonly MemoryStream _inputBuf = new MemoryStream();

        public ClientHandler(Socket socket)
        {
            RootStreamHandle.Done();
            _socket = socket ?? throw new ArgumentNullException(nameof(socket));
        }

        public void Dispose()
        {
            GC.SuppressFinalize(this);

            if (_streams != null)
                foreach (var stream in _streams.Values)
                    stream.Dispose();

            _socket.Dispose();
        }

        ~ClientHandler()
        {
            Dispose();
        }

        public void SetupServerSideTlsSession(TlsManager tlsManager)
        {
            TlsSession = tlsManager.GetServerSideSession(_socket);
        }

        public FrameExtractor GetHttp2FrameExtractor()
        {
            _headers = new Dictionary<int, BigEndianWriteBuffer>();
            _streams = new Dictionary<int, Http2Stream>();
            _inputHPack = new HPack(0);
            OutputHPack = new HPack(32);

            var frameExtractor = new FrameExtractor();
            return frameExtractor;
        }

        private void processDataFrame(DataFrame frame)
        {
            if (!_streams.TryGetValue(frame.StreamIdentifier, out var stream))
            {
                // TODO: send error
                _socket.Dispose();
                throw new InvalidOperationException("Protocol error");
            }

            LocalWindowSize -= frame.Length;
            if (LocalWindowSize < 0)
            {
                _socket.Dispose();
                throw new InvalidOperationException("Flow control error");
            }

            stream.AddInputFrame(frame);
        }

        private void processHeadersFrame(HeadersFrame frame)
        {
            if (!_streams.TryGetValue(frame.StreamIdentifier, out var stream))
            {
                _streams[frame.StreamIdentifier] = stream = new Http2Stream(
                    Http2Constants.InitialWindowSize,
                    _remoteSettings[Setting.InitialWindowSize],
                    getStreamHandle(frame.StreamDependency),
                    Stream,
                    frame.StreamIdentifier,
                    this);

                stream.MaxFrameSize = _remoteSettings[Setting.MaxFrameSize];

                // Console.WriteLine("Created stream " + frame.StreamIdentifier + " depend on " + frame.StreamDependency + " with weight " + frame.Weight);
            }
            else
            {
                stream.Handle.Parent = getStreamHandle(frame.StreamDependency);
            }

            if (stream.State == StreamState.Idle)
                stream.State = StreamState.Open;

            stream.Weight = frame.Weight;

            appendHeaderBytes(frame.HeaderBlockFragment, frame.Flags, stream);
        }

        private void appendHeaderBytes(ArraySegment<byte> bytes, FrameFlags flags, Http2Stream stream)
        {
            var headerBytes = bytes;
            if ((flags & FrameFlags.EndHeaders) == 0)
            {
                if (!_headers.TryGetValue(stream.StreamIdentifier, out BigEndianWriteBuffer headerBuffer))
                {
                    _headers[stream.StreamIdentifier] = headerBuffer = new BigEndianWriteBuffer();
                }

                headerBuffer.Bytes(bytes);
            }
            else
            {
                if (_headers.TryGetValue(stream.StreamIdentifier, out var headerBuffer))
                {
                    headerBuffer.Bytes(bytes);
                    headerBytes = new ArraySegment<byte>(headerBuffer.Buffer, 0, headerBuffer.Length);
                }

                var header = Http2MessageMeta.ParseMeta(HttpMetaSide.Client, _inputHPack, headerBytes);

                stream.SetInputContentLength(header.ContentLength);

                if (RequestReceived is not null)
                {
                    ThreadPool.QueueUserWorkItem(async _ =>
                    {
                        try
                        {
                            Thread.CurrentThread.Name = "Request processing for stream #" + stream.StreamIdentifier;
                            var requestEventArgs = new RequestReceivedEventArgs(new RequestContext(header, this, stream.Handle, stream));

                            var invocationList = RequestReceived.GetInvocationList();
                            foreach (AsyncEventHandler<RequestReceivedEventArgs> handler in invocationList)
                            {
                                await handler(this, requestEventArgs);
                            }
                        }
                        catch (StreamHasBeenResetException)
                        { }
                        catch (Exception e)
                        {
                            Console.Error.WriteLine(e);
                        }
                    });
                }
            }
        }

        private StreamHandle getStreamHandle(int streamDependency)
        {
            if (streamDependency == 0 || !_streams.TryGetValue(streamDependency, out var stream))
                return RootStreamHandle;

            return stream.Handle;
        }

        public void SendPreface(byte[] serializedSettings)
        {
            // Stream.Write(Constants.Preface);
            Stream.Write(serializedSettings);
            Stream.Flush();
            WaitForHttp2Preface = true;
        }

        public void ReceiveData()
        {
            Func<Task> newCurrentTask = null;
            switch (Protocol)
            {
                case Protocol.Http1:
                    newCurrentTask = () => receiveDataHttp1();
                    break;

                case Protocol.Http2:
                    newCurrentTask = () =>
                    {
                        try
                        {
                            receiveDataHttp2();
                        }
                        catch (Http2Error error)
                        {
                            var writteBuffer = new BigEndianWriteBuffer(64);
                            new GoAwayFrame
                            {
                                AdditionalDebugData = Encoding.ASCII.GetBytes(error.Message),
                                ErrorCode = error.ErrorCode,
                                LastStreamId = error.LastStreamId
                            }.WriteTo(writteBuffer);

                            Stream.Write(writteBuffer);
                            Stream.Flush();
                            Stream.Close();
                            throw;
                        }

                        return Task.CompletedTask;
                    };
                    break;

                default:
                    throw new InvalidOperationException("Unknown protocol");
            }

            if (CurrentTask == null || CurrentTask.IsCompleted)
            {
                CurrentTask = newCurrentTask();
            }
            else
            {
                CurrentTask = CurrentTask.ContinueWith(_ => newCurrentTask()).Unwrap();
            }

        }

        private async Task receiveDataHttp1()
        {
            var socket = _socket;

            HttpMessageMeta meta = null;

            lock (_inputBuf)
            {
                var tempBuf = new byte[1];

                _inputBuf.SetLength(0);
                if (_inputBuf.Capacity < 256)
                    _inputBuf.Capacity = 256;

                var lastLineLength = 0;

                var validEnd = false;
                var start = Environment.TickCount;
                while (Environment.TickCount - start < _ReceiveTimeout || Stream.Available > 0)
                {
                    if (Stream.Available == 0 && !socket.Poll(_ReceiveTimeout * 1000, SelectMode.SelectRead))
                        continue;

                    if (Stream.Read(tempBuf, 0, 1) == 0)
                        break;

                    LastActivity = Environment.TickCount;

                    _inputBuf.Write(tempBuf, 0, 1);

                    var buffer = _inputBuf.GetBuffer();
                    if (buffer[_inputBuf.Length - 1] == '\n')
                    {
                        if (lastLineLength == 0)
                        {
                            validEnd = true;
                            break;
                        }

                        lastLineLength = 0;
                    }
                    else if (buffer[_inputBuf.Length - 1] != '\r')
                    {
                        lastLineLength++;
                    }
                }

                if (!validEnd) // timeout
                {
                    var responseCode = StatusCode.REQUEST_TIMEOUT;
                    var errorPage = Encoding.UTF8.GetBytes(new ErrorPage(responseCode, "Request timeout").ToString());
                    var httpPack = new Http1MessageMeta(HttpMetaSide.Server)
                    {
                        ContentType = MimeType.TextHtml,
                        Encoding = Encoding.UTF8,
                        ContentLength = errorPage.Length,
                        Status = responseCode,
                        Headers =
                        {
                            ["Connection"] = "close"
                        }
                    };

                    httpPack.WriteToHttp1Stream(Stream);
                    Stream.Write(errorPage, 0, errorPage.Length);
                    Stream.Flush();
                    _socket.Close();
                    _socket.Dispose();
                    return;
                }

                meta = Http1MessageMeta.ParseRequestMeta(_inputBuf.GetBuffer());
                //Stream.ContentBytesLeft = header.ContentLength;
            }

            try
            {
                var request = new RequestContext(meta, this, new StreamHandle(RootStreamHandle, "HTTP 1.1 request handle"), Stream);
                var requestEventArgs = new RequestReceivedEventArgs(request);

                var invocationList = RequestReceived.GetInvocationList();
                foreach (AsyncEventHandler<RequestReceivedEventArgs> handler in invocationList)
                {
                    await handler(this, requestEventArgs);
                }
            }
            catch (Exception e)
            {
                var responseCode = StatusCode.INTERNAL_SERVER_ERROR;
                var errorPage = Encoding.UTF8.GetBytes(new ErrorPage(responseCode, e.ToString()).ToString());
                var httpPack = new Http1MessageMeta(HttpMetaSide.Server)
                {
                    ContentType = MimeType.TextHtml,
                    Encoding = Encoding.UTF8,
                    ContentLength = errorPage.Length,
                    Status = responseCode
                };

                httpPack.WriteToHttp1Stream(Stream);
                Stream.Write(errorPage, 0, errorPage.Length);
            }
        }

        //private static readonly object __debug__ = new object();

        private void receiveDataHttp2()
        {
            //lock (__debug__)
            {
                var socket = _socket;

                lock (_inputBuf)
                {
                    _inputBuf.SetLength(0);
                    if (_inputBuf.Capacity < 256)
                        _inputBuf.Capacity = 256;

                    if (WaitForHttp2Preface)
                    {
                        var tempBuf = _inputBuf.GetBuffer();

                        socket.ReceiveTimeout = _ReceiveTimeout * 1000;
                        if (Stream.Read(tempBuf, 0, Http2Constants.Preface.Length) != Http2Constants.Preface.Length
                            || !ArrayTools.StartsWith(tempBuf, Http2Constants.Preface))
                        {
                            _socket.Close();
                            _socket.Dispose();
                            return;
                        }

                        WaitForHttp2Preface = false;
                        _http2FrameExtractor = GetHttp2FrameExtractor();

                        var buffer = new BigEndianWriteBuffer();
                        var settings = new SettingsFrame();
                        settings.Settings.Add((Setting.MaxConcurrentStreams, 100));
                        settings.WriteTo(buffer);
                        RootStreamHandle.Lock().ContinueWith(x =>
                        {
                            using (x.Result)
                            {
                                Stream.Write(buffer.Buffer, 0, buffer.Length);
                            }
                        }, TaskContinuationOptions.ExecuteSynchronously);
                    }
                }

                while (Stream.Available != 0)
                {
                    LastActivity = Environment.TickCount;
                    var frame = _http2FrameExtractor.ExtractFrame(Stream);
                    switch (frame.Type)
                    {
                        case FrameType.Headers:
                            {
                                processHeadersFrame(frame as HeadersFrame);
                                break;
                            }

                        case FrameType.Data:
                            {
                                processDataFrame(frame as DataFrame);
                                break;
                            }

                        case FrameType.Settings:
                            {
                                processSettingsFrame(frame as SettingsFrame);
                                break;
                            }

                        case FrameType.WindowUpdate:
                            {
                                processWindowUpdateFrame(frame as WindowUpdateFrame);
                                break;
                            }

                        case FrameType.Reset:
                            {
                                if (_streams.TryGetValue(frame.StreamIdentifier, out var stream))
                                {
                                    stream.State = StreamState.Reset;
                                    _ = stream.CloseAsync();
                                }

                                break;
                            }

                        case FrameType.GoAway:
                            {
                                var goAwayFrame = frame as GoAwayFrame;
                                Console.Error.WriteLine(
                                    "GoAway: 0x"
                                    + ((int)goAwayFrame.ErrorCode).ToString("X2") + " (" + goAwayFrame.ErrorCode + ")"
                                    + ", Debug data: "
                                    + Encoding.UTF8.GetString(goAwayFrame.AdditionalDebugData));

                                Stream.Close();
                                _socket.Dispose();
                                break;
                            }

                        case FrameType.Ping:
                            {
                                if ((frame.Flags & FrameFlags.Ack) == 0)
                                {
                                    // Console.WriteLine(DateTime.Now + " received ping");

                                    var buffer = new BigEndianWriteBuffer();
                                    new PingFrame
                                    {
                                        Flags = FrameFlags.Ack,
                                        Opaque = (frame as PingFrame).Opaque,
                                    }.WriteTo(buffer);

                                    RootStreamHandle.Lock().ContinueWith(x =>
                                    {
                                        using (x.Result)
                                        {
                                            Stream.Write(buffer.Buffer, 0, buffer.Length);
                                            Stream.Flush();
                                        }
                                    }, TaskContinuationOptions.ExecuteSynchronously);
                                }

                                break;
                            }

                        case FrameType.Priority:
                            {
                                processPriorityFrame(frame as PriorityFrame);
                                break;
                            }

                        case FrameType.Continuation:
                            {
                                if (_prevFrameType == FrameType.Headers)
                                {
                                    appendHeaderBytes((frame as ContinuationFrame).HeaderBlockFragment, frame.Flags, _streams[frame.StreamIdentifier]);
                                }
                                else
                                    throw new NotImplementedException(nameof(FrameType.Continuation) + " for " + _prevFrameType);

                                break;
                            }

                        default:
                            throw new NotImplementedException("Frame type: " + frame.Type);
                    }

                    _prevFrameType = frame.Type;
                }
            }
        }

        private void processPriorityFrame(PriorityFrame frame)
        {
            if (frame.StreamDependency == frame.StreamIdentifier)
            {
                Console.Error.WriteLine($"Invalid PriorityFrame ({frame.StreamDependency} == {frame.StreamIdentifier})");
                return;
            }

            // Console.WriteLine("Stream " + frame.StreamIdentifier + " depend on " + frame.StreamDependency + " with weight " + frame.Weight);

            if (!_streams.TryGetValue(frame.StreamIdentifier, out var targetStream))
                return;

            if (frame.StreamDependency != 0)
            {
                if (_streams.TryGetValue(frame.StreamDependency, out var dependencyStream))
                {
                    var handle = dependencyStream.Handle.Parent;
                    while (handle != null)
                    {
                        if (handle == targetStream.Handle)
                        {
                            dependencyStream.Handle.Parent = RootStreamHandle;
                            // Console.WriteLine("Auto reprioritization. Stream " + dependencyStream.StreamIdentifier + " depend on " + nameof(RootStreamHandle));
                            break;
                        }

                        handle = handle.Parent;
                    }

                    targetStream.Handle.Parent = dependencyStream.Handle;
                }
            }

            targetStream.Weight = frame.Weight;
        }

        private void processWindowUpdateFrame(WindowUpdateFrame frame)
        {
            if (frame.StreamIdentifier == 0)
            {
                RemoteWindowSize += frame.WindowSizeIncrement;
            }
            else
            {
                if (_streams.TryGetValue(frame.StreamIdentifier, out var stream))
                {
                    stream.AddInputFrame(frame);
                }
                else
                {
                    _socket.Dispose();
                    throw new InvalidOperationException("Flow control error");
                }
            }
        }

        private void processSettingsFrame(SettingsFrame settingsFrame)
        {
            if (settingsFrame.Settings.Count == 0
                && (settingsFrame.Flags & FrameFlags.Ack) != 0)
                return;

            foreach (var setting in settingsFrame.Settings)
            {
                _remoteSettings[setting.Identifier] = (int)setting.Value;

                if (setting.Identifier == Setting.HeaderTableSize)
                {
                    OutputHPack.MaxDynamicTableSize = Math.Min(4096, (int)setting.Value); // chrome bug
                }

                if (setting.Identifier == Setting.InitialWindowSize)
                {
                    if (setting.Value < 0)
                    {
                        _socket.Dispose();
                        throw new InvalidOperationException("Negative window size");
                    }
                }
            }

            var buffer = new BigEndianWriteBuffer();
            var response = new SettingsFrame
            {
                Flags = FrameFlags.Ack,
            };

            response.WriteTo(buffer);

            RootStreamHandle.Lock().ContinueWith(x =>
            {
                using (x.Result)
                {
                    Stream.Write(buffer.Buffer, 0, buffer.Length);
                }
            }, TaskContinuationOptions.ExecuteSynchronously);
        }
    }
}
