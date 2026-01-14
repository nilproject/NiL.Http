#nullable enable

using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace NiL.Http.Server;

public interface IClientsListener
{
    Task<Socket?> DequeueClient(CancellationToken cancellationToken);
    Task WorkerLoop(CancellationToken cancellationToken);
}