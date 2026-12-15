using System;
using DcsBios.Communicator.Configuration;

namespace DcsBios.Communicator;

public interface IBiosListener : IDisposable
{
    void RegisterConfiguration(IAircraftBiosConfiguration configuration);
    void Start();

    /// <summary>
    /// Stops the existing listener thread and enacts a blacking wait until it is complete.
    /// </summary>
    void Stop();
}
