using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DcsBios.Communicator.Configuration;
using DcsBios.Communicator.DataParsers;
using Microsoft.Extensions.Logging;

namespace DcsBios.Communicator;

public class BiosListener(IBiosReceiveClient client, in ILoggerFactory? loggerFactory)
    : IBiosListener
{
    public const string AircraftNameBiosCode = "_ACFT_NAME";

    public event EventHandler<BiosPacket<string>>? OnStringDataReceived;
    public event EventHandler<BiosPacket<int>>? OnIntDataReceived;
    public event EventHandler? OnFrameSyncReceived;
    public event EventHandler? OnMissionEnd;
    public event EventHandler<IBiosListener.AircraftChangedEventArgs>? OnAircraftChanged;
    public event EventHandler<IBiosListener.RawBiosData>? OnRawBiosDataReceived;

    private readonly BiosStateMachine _parser = new(
        loggerFactory?.CreateLogger<BiosStateMachine>()
    );
    private readonly Dictionary<int, IntegerHandler> _integerActions = new();
    private readonly Dictionary<int, IList<StringParser>> _stringActions = new();
    private readonly Dictionary<string, Dictionary<int, IntegerHandler>> _moduleIntegerActions =
        new();
    private readonly Dictionary<string, Dictionary<int, StringParser>> _moduleStringActions = new();
    private readonly HashSet<string> _allAliases = [];
    private string? _activeAircraft;
    private Task? _delegateThread;

    private readonly CancellationTokenSource _cts = new();

    private readonly ILogger<BiosListener>? _log = loggerFactory?.CreateLogger<BiosListener>();

    public void RegisterConfiguration(IAircraftBiosConfiguration configuration)
    {
        _log?.LogDebug("Loading config for module {Module}", configuration.AircraftName);
        foreach (var control in configuration.Values.SelectMany(c => c.Values))
        {
            foreach (var alias in configuration.Aliases.Union([configuration.AircraftName]))
            {
                _allAliases.Add(alias);
                RegisterControl(alias, control);
            }
        }
    }

    private void RegisterControl(string module, BiosControl control)
    {
        foreach (var output in control.Outputs)
        {
            _log?.LogTrace(
                "Registering control {Control} at {Address}",
                control.Identifier,
                output.Address
            );

            switch (output)
            {
                case OutputInteger io:
                    RegisterIntegerControl(module, control, io);
                    break;
                case OutputString so:
                    RegisterStringControl(module, control, so);
                    break;
                default:
                    _log?.LogCritical("invalid control output type {OutputType}", output.GetType());
                    throw new ArgumentException($"invalid output type: {output.GetType()}");
            }
        }
    }

    private void RegisterIntegerControl(string module, BiosControl control, OutputInteger output)
    {
        var newParser = new IntegerParser(output.Mask, output.ShiftBy, control.Identifier, module);
        if (!_moduleIntegerActions.ContainsKey(module))
        {
            _moduleIntegerActions[module] = new Dictionary<int, IntegerHandler>();
        }

        if (_moduleIntegerActions[module].TryGetValue(output.Address, out var moduleHandler))
        {
            moduleHandler.MaskShifts.Add(newParser);
        }
        else
        {
            RegisterIntegerAddress(module, new IntegerHandler(output.Address, new[] { newParser }));
        }

        if (_integerActions.TryGetValue(output.Address, out var handler))
        {
            handler.MaskShifts.Add(newParser);
        }
        else
        {
            RegisterIntegerAddress(new IntegerHandler(output.Address, new[] { newParser }));
        }
    }

    private void RegisterStringControl(string module, BiosControl control, OutputString output)
    {
        RegisterStringAddress(
            module,
            new StringParser(output.Address, output.MaxLength, control.Identifier, module)
        );
    }

    private void RegisterIntegerAddress(IntegerHandler handler)
    {
        _integerActions[handler.Address] = handler;
    }

    private void RegisterIntegerAddress(string module, IntegerHandler handler)
    {
        if (!_moduleIntegerActions.ContainsKey(module))
        {
            _moduleIntegerActions[module] = new Dictionary<int, IntegerHandler>();
        }

        _moduleIntegerActions[module][handler.Address] = handler;
    }

    private void RegisterStringAddress(string module, StringParser parser)
    {
        if (!_moduleStringActions.TryGetValue(module, out var moduleParsers))
        {
            moduleParsers = new Dictionary<int, StringParser>();
        }

        for (var i = 0; i < parser.Length; i++)
        {
            moduleParsers.Add(parser.Address + i, parser);

            // the master list can have more than one item for a given module. Frankly if we ever have to use this we're probably
            // in some deep doo-doo, but it's better to be defensive given https://github.com/charliefoxtwo/TouchDCS/issues/18
            if (!_stringActions.TryGetValue(parser.Address + i, out var parsers))
            {
                parsers = new List<StringParser>();
            }

            parsers.Add(parser);
            _stringActions[parser.Address + i] = parsers;
        }

        _moduleStringActions[module] = moduleParsers;
    }

    private void OnBiosFrameSyncReceived()
    {
        OnFrameSyncReceived?.Invoke(this, EventArgs.Empty);
    }

    private void OnBiosDataReceived(ushort address, ushort data)
    {
        _log?.LogTrace("{Address:x4} -> got data -> {Data:x4}", address, data);

        if (
            _activeAircraft is not null
                && _moduleIntegerActions.TryGetValue(_activeAircraft, out var integerActions)
                && integerActions.TryGetValue(address, out var handler)
            || _integerActions.TryGetValue(address, out handler)
        )
        {
            _log?.LogTrace("{Address:x4} -> got int data -> {Data:x4}", address, data);
            foreach (var mask in handler.MaskShifts)
            {
                var oldData = mask.CurrentValue;
                mask.AddData(address, data);

                OnIntDataReceived?.Invoke(
                    this,
                    new BiosPacket<int>(mask.ModuleName, mask.BiosCode, oldData, mask.CurrentValue)
                );
            }
        }

        // some controls are registered to both strings and integers, because life is fun like that.
        if (
            _activeAircraft is not null
            && _moduleStringActions.TryGetValue(_activeAircraft, out var stringActions)
            && stringActions.TryGetValue(address, out var parser)
        )
        {
            ProcessStringData(parser, address, data);
        }
        else if (_stringActions.TryGetValue(address, out var parsers))
        {
            foreach (var p in parsers)
            {
                ProcessStringData(p, address, data);
            }
        }
    }

    private void ProcessStringData(StringParser parser, ushort address, ushort data)
    {
        _log?.LogTrace("{Address:x4} -> got string data -> {Data:x4}", address, data);

        var oldData = parser.CurrentValue;

        parser.AddData(address, data);

        if (!parser.DataReady)
        {
            // don't send string data if we haven't built up the full string yet
            // otherwise, we'll just send an empty string
            return;
        }

        var result = parser.CurrentValue;

        if (parser.BiosCode == AircraftNameBiosCode)
        {
            // name is fixed-length and null-terminated. fun.
            var trimmedName = result.Split('\0')[0];
            if (trimmedName == string.Empty && _activeAircraft != null)
            {
                _activeAircraft = null;
                _log?.LogInformation("received empty aircraft name indicating end of mission");
                OnMissionEnd?.Invoke(this, EventArgs.Empty);
            }
            else if (
                trimmedName != string.Empty
                && _activeAircraft != trimmedName
                && (_allAliases.Contains(trimmedName) || trimmedName == "NONE")
            )
            {
                _activeAircraft = trimmedName;
                _log?.LogInformation(
                    "New aircraft detected -> {{{ActiveAircraft}}}",
                    _activeAircraft
                );
                OnAircraftChanged?.Invoke(
                    this,
                    new IBiosListener.AircraftChangedEventArgs(trimmedName)
                );
            }
        }

        OnStringDataReceived?.Invoke(
            this,
            new BiosPacket<string>(parser.ModuleName, parser.BiosCode, oldData, result)
        );
    }

    public void Start()
    {
        _log?.LogDebug("Starting DCS-BIOS listener...");

        _parser.OnDataWrite += OnBiosDataReceived;
        _parser.OnFrameSync += OnBiosFrameSyncReceived;

        if (_delegateThread is not null)
        {
            _log?.LogWarning("DCS-BIOS listener thread already started");
        }
        else if (_cts.IsCancellationRequested)
        {
            _log?.LogWarning("DCS-BIOS listener cancellation requested, aborting start...");
        }
        else
        {
            _delegateThread = Task.Run(async () => await Listener(_cts.Token), _cts.Token);
        }

        _log?.LogInformation("DCS-BIOS listener started");
    }

    /// <summary>
    /// Stops the existing listener thread and enacts a blacking wait until it is complete.
    /// </summary>
    public void Stop()
    {
        _log?.LogDebug("Stopping DCS-BIOS listener...");

        _parser.OnDataWrite -= OnBiosDataReceived;
        _parser.OnFrameSync -= OnBiosFrameSyncReceived;

        _cts.Cancel();
        _delegateThread?.Wait();
        _delegateThread = null;
        _log?.LogInformation("DCS-BIOS listener stopped");
    }

    private async Task Listener(CancellationToken ctx)
    {
        while (!ctx.IsCancellationRequested)
        {
            try
            {
                _log?.LogTrace("awaiting bios data...");
                var data = await client.ReceiveAsync(ctx);
                OnRawBiosDataReceived?.Invoke(this, new IBiosListener.RawBiosData(data.Buffer));
                _log?.LogTrace("bios data received of length {DataLength}", data.Buffer.Length);
                _parser.ProcessBytes(data.Buffer);
            }
            catch (OperationCanceledException)
            {
                _log?.LogInformation("listener closed");
            }
            catch (Exception ex)
            {
                _log?.LogCritical(ex, "Critical exception in Bios Listener");
                throw;
            }
        }

        _log?.LogWarning("Stopping DCS-BIOS Listener...");
    }

    public void Dispose()
    {
        GC.SuppressFinalize(this);
        Stop();
        _delegateThread?.Dispose();
        _cts.Dispose();
    }
}
