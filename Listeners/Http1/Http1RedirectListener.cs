using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using NiL.Http.Http1;
using NiL.Http.Server;

namespace NiL.Http.Listeners.Http1
{
    public sealed class Http1RedirectListener : IClientsListener
    {
        public readonly TcpListener TcpListener;
        public readonly string Target;

        public Thread Thread;

        public Http1RedirectListener(IPEndPoint endPoint, string target, bool exclusive = true)
        {
            TcpListener = new TcpListener(endPoint)
            {
                ExclusiveAddressUse = exclusive,
            };
            Target = target ?? throw new ArgumentNullException(nameof(target));
        }

        public async Task<Socket> DequeueClient(CancellationToken cancellationToken)
        {
            await Task.Delay(-1, cancellationToken);
            return null;
        }

        public Task WorkerLoop(CancellationToken cancellationToken)
        {
            return Task.Run(async () =>
            {
                var stringsChunks = new List<string>();
                var strBuffer = new char[100];
                var strBufPos = 0;

                void flushString()
                {
                    if (strBufPos == 0)
                        return;

                    stringsChunks.Add(new string(strBuffer, 0, strBufPos));
                    strBufPos = 0;
                }

                TcpListener.Start();

                var buffer = new byte[1024];
                var clients = new List<TcpClient>();
                var errors = 0;
                while (!cancellationToken.IsCancellationRequested)
                {
                    try
                    {
                        var client = await TcpListener.AcceptTcpClientAsync();
                        if (client is not null)
                            clients.Add(client);

                        for (var i = 0; i < clients.Count; i++)
                        {
                            if (clients[i].Available > 0)
                            {
                                if (buffer.Length < clients[i].Available)
                                    buffer = new byte[clients[i].Available];

                                try
                                {
                                    clients[i].Client.Receive(buffer, clients[i].Available, SocketFlags.None);

                                    var header = Http1MessageMeta.ParseRequestMeta(buffer);

                                    var inVar = false;
                                    for (var j = 0; j < Target.Length; j++)
                                    {
                                        if (Target[j] == '$')
                                        {
                                            flushString();

                                            inVar ^= true;
                                            if (!inVar)
                                            {
                                                if (stringsChunks.Count > 0)
                                                {
                                                    var varName = stringsChunks[^1];
                                                    var value = header.GetVariableValue(varName);
                                                    stringsChunks[^1] = value;
                                                }
                                            }
                                        }
                                        else
                                            strBuffer[strBufPos++] = Target[j];
                                    }

                                    flushString();

                                    var response = new Http1MessageMeta(HttpMetaSide.Server);
                                    response.Status = StatusCode.FOUND;
                                    response.Headers["Location"] = string.Concat(stringsChunks);
                                    response.WriteToHttp1Stream(clients[i].GetStream(), buffer);
                                }
                                catch (Exception e)
                                {
                                    Console.Error.WriteLine(e);
                                }
                                finally
                                {
                                    stringsChunks.Clear();
                                    strBufPos = 0;
                                    clients[i].Close();

                                    if (i < clients.Count - 1)
                                    {
                                        clients[i] = clients[^1];
                                        clients.RemoveAt(clients.Count - 1);
                                    }
                                    else
                                    {
                                        clients.RemoveAt(i);
                                    }
                                }
                            }
                        }

                        errors = 0;
                    }
                    catch (Exception e)
                    {
                        Console.Error.WriteLine(e);

                        if (++errors >= 3)
                        {
                            try
                            {
                                Console.Error.WriteLine("Listener at " + TcpListener.LocalEndpoint + " stopped");
                            }
                            catch { }

                            break;
                        }
                    }
                }

                TcpListener.Stop();
            }, cancellationToken);
        }
    }
}
