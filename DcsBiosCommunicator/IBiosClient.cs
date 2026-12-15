using System;

namespace DcsBios.Communicator;

public interface IBiosClient : IDisposable, IBiosReceiveClient, IBiosSendClient
{
    void OpenConnection();
    void Close();
}
