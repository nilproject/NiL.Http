using System;
using System.Net.Sockets;
using System.Collections.Generic;
using System.Threading;
using NiL.Cryptography.Tls;
using System.Threading.Tasks;

namespace NiL.Http.Server
{
    internal class ClientsWorker
    {
        private EventWaitHandle waitHandle;
        private HttpServer _server;
        private Thread _processThread;
        private readonly object _clientsSync = new object();

        public LinkedList<ClientHandler> Clients { get; private set; }
        public bool IsRunning { get; internal set; }

        private ClientsWorker() { }

        public ClientsWorker(HttpServer server)
        {
            _server = server;
            Clients = new LinkedList<ClientHandler>();
            waitHandle = new EventWaitHandle(true, EventResetMode.ManualReset);
        }

        public void AddSocket(Socket socket, bool secure)
        {
            lock (_clientsSync)
            {
                var client = new ClientHandler(socket)
                {
                    Secure = secure,
                    Stream = secure ? null : new ConnectionStream(socket),
                    LastActivity = Environment.TickCount,
                };

                client.RequestReceived += client_RequestReceived;
                Clients.AddLast(client);
            }

            waitHandle.Set();
        }

        private async Task client_RequestReceived(object sender, RequestReceivedEventArgs e)
        {
            var header = e.RequestContext.Meta;
            foreach (var httpHandler in _server.Handlers.SuitableForDomain(header.Host))
            {
                var match = httpHandler.Regex.Match(header.Path ?? string.Empty);
                if (match.Success)
                {
                    if (await httpHandler.Handle(match, e.RequestContext))
                        break;
                }
            }
        }

        internal void WorkLoop()
        {
            var didSomeStuff = 0;

            while (_server.Working)
            {
                var wait = false;
                lock (_clientsSync)
                {
                    if (Clients.Count == 0)
                    {
                        wait = true;
                        waitHandle.Reset();
                    }
                }

                if (wait)
                {
                    waitHandle.WaitOne();
                }

                for (var clientNode = Clients.Last; clientNode != null; clientNode = clientNode.Previous)
                {
                    try
                    {
                        var client = clientNode.Value;

                        if (!client.Connected)
                        {
                            clientNode.Value.Dispose();
                            lock (_clientsSync)
                                clientNode.List?.Remove(clientNode);

                            continue;
                        }

                        if (client.HasDataAvailable)
                            didSomeStuff = 0;

                        if (client.CurrentTask != null)
                        {
                            if (!client.CurrentTask.IsCompleted)
                                continue;

                            if (client.CurrentTask.IsFaulted)
                                throw new AggregateException(client.CurrentTask.Exception);
                        }

                        if (client.Secure)
                        {
                            if (client.TlsSession == null)
                                client.SetupServerSideTlsSession(_server.TlsSessionManager);

                            client.TlsSession.Pump(client.Stream == null ? 10 : 1);

                            if (client.Stream == null
                                && (client.TlsSession.State == TlsState.Ready))
                            {
                                client.Stream = new ConnectionStream(client.TlsSession.TlsStream);

                                if (client.TlsSession.ApplicationLayerProtocol == "h2")
                                {
                                    client.Protocol = Protocol.Http2;
                                }
                                else
                                {
                                    client.Protocol = Protocol.Http1;
                                }
                            }
                        }
                        else
                        {
                            client.Protocol = Protocol.Http1;
                        }

                        if (client.Stream != null && client.Stream.Available > 0)
                        {
                            client.ReceiveData();
                        }

                        if (!client.Connected
                            || Environment.TickCount - client.LastActivity > _server.KeepAliveTimeout)
                        {
                            clientNode.Value.Dispose();
                            lock (_clientsSync)
                                clientNode.List?.Remove(clientNode);
                        }
                    }
                    catch (Exception)
                    {
                        clientNode.Value?.Dispose();
                        lock (_clientsSync)
                            clientNode.List?.Remove(clientNode);
                    }
                }

                if (Clients.Count > 0)
                {
                    if (didSomeStuff >= 100)
                    {
                        Thread.Sleep(1);
                    }
                    else
                    {
                        didSomeStuff++;
                        Thread.Sleep(0);
                    }
                }
            }
        }

        public void Start()
        {
            if (IsRunning)
                return;

            _processThread = new Thread(() =>
            {
                IsRunning = true;
                try
                {
                    WorkLoop();
                }
                finally
                {
                    IsRunning = false;
                }
            });
            _processThread.Start();
        }
    }
}
