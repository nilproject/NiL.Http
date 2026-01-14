using System;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using NiL.Cryptography.Pkcs;
using NiL.Cryptography.Tls;
using NiL.Http.Http2;
using NiL.Http.Http2.Frames;
using NiL.Http.Listeners;
using NiL.Tools;

namespace NiL.Http.Server
{
    public partial class HttpServer : IDisposable
    {
        private CancellationTokenSource _workToken = new();
        internal readonly byte[] _serializedSettings;

        private readonly ClientsWorker[] _clientWorkers;
        private readonly List<(IClientsListener Listener, Func<Task> StartReceiver)> _listeners;
        private readonly List<Task> _tasks = new();
        private readonly bool _tickChangeAllowed;
        private TlsManager _tlsSessionManager;

        public int KeepAliveTimeout { get; set; }
#if DEBUG
            = 300_000;
#else
            = 180_000;
#endif

        public bool Working => !_workToken.IsCancellationRequested;
        public HandlersCollection Handlers { get; }
        public HstsSettings Hsts { get; set; }
        public int ReadPoolTimeout { get; set; } = 1000;
        public PkcsContaniner Certificate { get; }
        public TlsManager TlsSessionManager
        {
            get => _tlsSessionManager;
            set
            {
                //if (value == null && _listeners.Any(x => x.Secure))
                //    throw new InvalidOperationException();

                _tlsSessionManager = value;
            }
        }

        public HttpServer(int threadsCount = 0)
        {
            Handlers = new HandlersCollection();
            _listeners = new();

            _clientWorkers = new ClientsWorker[threadsCount > 0 ? threadsCount : Math.Max(1, Environment.ProcessorCount - 1)];
            for (int i = 0; i < _clientWorkers.Length; i++)
                _clientWorkers[i] = new ClientsWorker(this);

            var settings = new SettingsFrame();
            var writeBuffer = new BigEndianWriteBuffer(settings.Length + Http2Constants.FrameHeaderSize, true);
            settings.WriteTo(writeBuffer);
            var data = writeBuffer.Buffer;
            Array.Resize(ref data, writeBuffer.Length);
            _serializedSettings = data;

            _tickChangeAllowed = true;
            try
            {
                WinApi.TimeBeginPeriod(1);
            }
            catch
            {
                _tickChangeAllowed = false;
            }
        }

        public void AddEndpoint(IPEndPoint endPoint, bool secure, bool exclusive = true)
        {
            if (secure && _tlsSessionManager == null)
                throw new InvalidOperationException("TlsSessionManager must be set before");

            var listener = new RegularListener(endPoint, exclusive);
            _listeners.Add((listener, () => waitForClients(listener, secure)));
        }

        public void AddListener(IClientsListener listener, bool secure)
        {
            _listeners.Add((listener, () => waitForClients(listener, secure)));
        }

        private Task waitForClients(IClientsListener listener, bool secure)
        {
            return Task.Run(async () =>
            {
                while (!_workToken.IsCancellationRequested)
                {
                    var client = await listener.DequeueClient(_workToken.Token);

                    var minCount = int.MaxValue;
                    int holderIndex = 0;
                    for (int i = 0; i < _clientWorkers.Length; i++)
                    {
                        if (_clientWorkers[i].Clients.Count < minCount)
                        {
                            minCount = _clientWorkers[i].Clients.Count;
                            holderIndex = i;
                        }
                    }

                    _clientWorkers[holderIndex].AddSocket(client, secure);
                }
            });
        }

        public void WaitStop()
        {
            for (; ; )
            {
                var work = false;
                for (var i = 0; i < _tasks.Count; i++)
                    work |= !_tasks[i].IsCompleted;

                if (work)
                    Thread.Sleep(100);
                else
                    break;
            }
        }

        public void Start()
        {
            _workToken.Cancel();
            _workToken = new();

            for (int i = 0; i < _clientWorkers.Length; i++)
                _clientWorkers[i].Start();

            for (var i = 0; i < _listeners.Count; i++)
            {
                _listeners[i].StartReceiver();
                _tasks.Add(_listeners[i].Listener.WorkerLoop(_workToken.Token));
            }
        }

        public void Stop()
        {
            _workToken?.Cancel();
        }

        public void Dispose()
        {
            Stop();
            if (_tickChangeAllowed)
            {
                WinApi.TimeEndPeriod(1);
            }
        }
    }
}
