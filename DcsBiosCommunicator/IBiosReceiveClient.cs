using System.Threading;
using System.Threading.Tasks;

namespace DcsBios.Communicator;

public interface IBiosReceiveClient
{
    Task<ReceiveResult> ReceiveAsync(CancellationToken ctx = default);
}
