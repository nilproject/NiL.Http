using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using NiL.Http.Server;

namespace NiL.Http.Listeners;

public sealed class RegularListener : IClientsListener
{
    private ConcurrentQueue<Socket> _clients { get; } = new();
    private readonly TcpListener _tcpListener;
    private readonly SemaphoreSlim _newClientAwailableSemaphore = new(0);

    public RegularListener(IPEndPoint endPoint, bool exclusive = true)
    {
        _tcpListener = new TcpListener(endPoint)
        {
            ExclusiveAddressUse = exclusive,
        };
    }

    public async Task<Socket> DequeueClient(CancellationToken cancellationToken)
    {
        if (_clients.TryDequeue(out var client))
            return client;

        while (!cancellationToken.IsCancellationRequested)
        {
            if (!await _newClientAwailableSemaphore.WaitAsync(TimeSpan.FromSeconds(1), cancellationToken))
                continue;

            if (_clients.TryDequeue(out client))
                return client;
        }

        return null;
    }

    public Task WorkerLoop(CancellationToken cancellationToken)
    {
        return Task.Run(async () =>
        {
            _tcpListener.Start();

            var errors = 0;
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    var tcpClient = await _tcpListener.AcceptSocketAsync();
                    if (tcpClient is not null)
                    {
                        tcpClient.NoDelay = true;

                        _clients.Enqueue(tcpClient);
                        _newClientAwailableSemaphore.Release();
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
                            Console.Error.WriteLine("Listener at " + _tcpListener.LocalEndpoint + " stopped");
                        }
                        catch { }

                        break;
                    }
                }
            }

            _tcpListener.Stop();
        });
    }
}
