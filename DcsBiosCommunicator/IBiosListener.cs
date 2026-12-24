using System;
using DcsBios.Communicator.Configuration;

namespace DcsBios.Communicator;

public interface IBiosListener : IDisposable
{
    /// <summary>
    /// Fires when new string data is received from dcs-bios.
    /// </summary>
    public event EventHandler<BiosPacket<string>>? OnStringDataReceived;

    /// <summary>
    /// Fires when new integer data is received from dcs-bios.
    /// </summary>
    public event EventHandler<BiosPacket<int>>? OnIntDataReceived;

    /// <summary>
    /// Fires when a frame sync event is received from dcs-bios.
    /// </summary>
    public event EventHandler? OnFrameSyncReceived;

    /// <summary>
    /// Fires on mission end.
    /// </summary>
    public event EventHandler? OnMissionEnd;

    /// <summary>
    /// Fires when the current aircraft is changed.
    /// </summary>
    public event EventHandler<AircraftChangedEventArgs>? OnAircraftChanged;

    /// <summary>
    /// Fires when a data frame is received from DCS-BIOS.
    /// </summary>
    public event EventHandler<RawBiosData>? OnRawBiosDataReceived;

    /// <summary>
    /// Adds a configuration file to the listener for reference when parsing data.
    /// </summary>
    /// <param name="configuration">the configuration to register</param>
    void RegisterConfiguration(IAircraftBiosConfiguration configuration);

    /// <summary>
    /// Starts a background thread to listen for dcs-bios data.
    /// </summary>
    void Start();

    /// <summary>
    /// Stops the existing listener thread and enacts a blocking wait until it is complete.
    /// </summary>
    void Stop();

    public class AircraftChangedEventArgs(in string aircraftName) : EventArgs
    {
        public string AircraftName { get; } = aircraftName;
    }

    public record struct RawBiosData(in byte[] Data);
}
