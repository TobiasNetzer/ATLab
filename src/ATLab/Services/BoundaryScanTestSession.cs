using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ATLab.BoundaryScan;
using ATLab.BoundaryScan.Bsdl;
using ATLab.BoundaryScan.Buses;
using ATLab.BoundaryScan.Interconnect;
using ATLab.BoundaryScan.Probes;
using ATLab.Enums;
using ATLab.Interfaces;
using ATLab.Models;

namespace ATLab.Services;

/// <summary>
/// Boundary scan state of a test run. The pins belong to the step like the relays: PrepareStepAsync releases what the
/// step no longer needs before the relays switch, ApplyPinsAsync sets and checks its pins afterwards. The probe stays
/// connected between steps, chips that no step needs run normally.
/// </summary>
public class BoundaryScanTestSession : IBoundaryScanTestSession
{
    private readonly IBoundaryScanService _boundaryScanService;
    private readonly ProjectModel _projectModel;
    private readonly BoardService _boardService;

    // Steps and the end of the session must not interleave, a cancel waits for the running scan
    private readonly SemaphoreSlim _lock = new(1, 1);

    private List<SessionDevice> _devices = [];
    private StepPlan? _plan;

    // The probe is connected by the session
    private bool _isConnected;

    // The chain was verified and carries instructions; false while all chips run normally
    private bool _isOn;

    private sealed class SessionDevice(BoundaryScanDeviceConfig config, BsdlDevice? bsdl, int position)
    {
        public BoundaryScanDeviceConfig Config { get; } = config;
        public string Name { get; } = DeviceName(config, bsdl, position);
        public BsdlDevice? Bsdl { get; } = bsdl;

        /// <summary>The boundary register content last shifted into the chip.</summary>
        public bool[] Outputs { get; set; } = bsdl?.CreateSafeOutputs() ?? [];
        public BoundaryScanInstruction? ActiveInstruction { get; set; }

        /// <summary>The pins the current step drives.</summary>
        public List<PinDrive> Drives { get; set; } = [];

        public string PinName(string port)
        {
            var label = Config.GetPinLabel(port);
            return label.Length > 0
                ? $"{Name} {port} ({label})"
                : $"{Name} {port}";
        }
    }

    private sealed record PinCheck(SessionDevice Device, BsdlCell Cell, string Port, bool Expected, bool IsReadBack);

    /// <summary>What a step needs from the chain, resolved and checked before anything is switched.</summary>
    private sealed class StepPlan
    {
        public Dictionary<SessionDevice, List<PinDrive>> Drives { get; } = new();
        public List<PinCheck> Checks { get; } = [];
        public HashSet<SessionDevice> TestModeDevices { get; } = [];
        public int SettleTimeMs { get; init; }
        public BoundaryScanBus? Bus { get; set; }
        public InterconnectPlan? Interconnect { get; set; }

        public List<PinDrive> DrivesOf(SessionDevice device) => Drives.GetValueOrDefault(device) ?? [];

        public BoundaryScanInstruction InstructionOf(SessionDevice device) =>
            TestModeDevices.Contains(device) ? BoundaryScanInstruction.EXTEST
            : Checks.Any(c => c.Device == device) ? BoundaryScanInstruction.SAMPLE
            : BoundaryScanInstruction.BYPASS;
    }

    public bool IsActive => _isConnected;

    public event Action? ActiveChanged;

    public BoundaryScanTestSession(
        IBoundaryScanService boundaryScanService,
        ProjectModel projectModel,
        BoardService boardService)
    {
        _boundaryScanService = boundaryScanService;
        _projectModel = projectModel;
        _boardService = boardService;

        // Loading or creating a project replaces the chain, the session belongs to the old one
        _projectModel.BoundaryScan.Devices.CollectionChanged += (_, _) =>
        {
            if (IsActive)
                _ = EndAsync();
        };
    }

    public async Task BeginRunAsync()
    {
        await EndAsync();

        await _lock.WaitAsync();
        try
        {
            await CloseManualConnectionAsync();
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<OperationResult> PrepareStepAsync(TestStep step, CancellationToken token)
    {
        await _lock.WaitAsync(token);
        try
        {
            _plan = null;
            await CloseManualConnectionAsync();

            if (!IsUsedBy(step))
            {
                // A programming tool may need the same probe
                if (step.EvaluationSource == TestEvaluationSource.EXTERNAL_PROGRAM)
                    await DisconnectAsync();

                return _isOn ? await TurnOffAsync() : OperationResult.Success();
            }

            if (!_isConnected)
            {
                var devices = CreateDevices();
                if (devices.IsFailure)
                    return OperationResult.Failure(devices.ErrorMessage);
                _devices = devices.Value!;
            }

            var plan = CreatePlan(step);
            if (plan.IsFailure)
                return OperationResult.Failure(plan.ErrorMessage);

            _plan = plan.Value!;
            return _isOn ? await ReleaseUnusedAsync(_plan) : OperationResult.Success();
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<OperationResult<IReadOnlyList<string>>> ApplyPinsAsync(CancellationToken token)
    {
        await _lock.WaitAsync(token);
        try
        {
            if (_plan is not { } plan)
                return OperationResult<IReadOnlyList<string>>.Success([]);

            if (!_isOn)
            {
                var turnedOn = await TurnOnAsync();
                if (turnedOn.IsFailure)
                    return OperationResult<IReadOnlyList<string>>.Failure(turnedOn.ErrorMessage);
            }

            var updated = await UpdateChainAsync(plan.InstructionOf, plan.DrivesOf);
            if (updated.IsFailure)
                return OperationResult<IReadOnlyList<string>>.Failure(updated.ErrorMessage);

            return await CheckPinsAsync(plan, token);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<OperationResult<BusTransactionResult>> ExecuteBusTransactionAsync(
        BoundaryScanBusStepConfig step, byte[] write, CancellationToken token)
    {
        await _lock.WaitAsync(token);
        try
        {
            return _isOn && _plan?.Bus is { } bus
                ? await ExecuteBusAsync(bus, step, write)
                : OperationResult<BusTransactionResult>.Failure(NotOnMessage);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<OperationResult<BoundaryScanInterconnectOutcome>> ExecuteInterconnectAsync(CancellationToken token)
    {
        await _lock.WaitAsync(token);
        try
        {
            return _isOn && _plan?.Interconnect is { } plan
                ? await ExecuteInterconnectAsync(plan)
                : OperationResult<BoundaryScanInterconnectOutcome>.Failure(NotOnMessage);
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task EndAsync()
    {
        await _lock.WaitAsync();
        try
        {
            _plan = null;
            await DisconnectAsync();
        }
        finally
        {
            _lock.Release();
        }
    }

    private const string NotOnMessage = "Boundary scan was ended while the step was running.";

    private bool IsUsedBy(TestStep step) =>
        step.EvaluationSource is TestEvaluationSource.BOUNDARY_SCAN_BUS or TestEvaluationSource.BOUNDARY_SCAN_INTERCONNECT ||
        step.BoundaryScan.PinActions.Count > 0 ||
        _projectModel.BoundaryScan.Devices.Any(d => step.BoundaryScan.TestModeDevices.Contains(d.Id));

    private OperationResult<List<SessionDevice>> CreateDevices()
    {
        var configuration = _projectModel.BoundaryScan;

        if (configuration.Devices.Count == 0)
            return OperationResult<List<SessionDevice>>.Failure("No boundary scan chain is configured in the Boundary Scan tab.");

        var devices = new List<SessionDevice>();

        for (var i = 0; i < configuration.Devices.Count; i++)
        {
            var config = configuration.Devices[i];
            var bsdl = LoadBsdl(config, i + 1);
            if (bsdl.IsFailure)
                return OperationResult<List<SessionDevice>>.Failure(bsdl.ErrorMessage);

            devices.Add(new SessionDevice(config, bsdl.Value, i + 1));
        }

        return OperationResult<List<SessionDevice>>.Success(devices);
    }

    /// <summary>
    /// Connects the probe if necessary and verifies the chain. It is verified every time, as the board may have lost
    /// its supply since the last step that used boundary scan.
    /// </summary>
    private async Task<OperationResult> TurnOnAsync()
    {
        var configuration = _projectModel.BoundaryScan;

        if (!_isConnected)
        {
            var connected = await _boundaryScanService.ConnectAsync(
                configuration.ProbeType,
                configuration.ProbeSerialNumber,
                new JtagProbeOptions(configuration.FrequencyKHz, configuration.FtdiLowByteValue, configuration.FtdiLowByteDirection));

            if (connected.IsFailure)
                return OperationResult.Failure($"Boundary scan probe: {connected.ErrorMessage}");

            _isConnected = true;
            ActiveChanged?.Invoke();
        }

        var chain = await _boundaryScanService.DetectChainAsync();
        var verified = chain.IsSuccess
            ? VerifyChain(_devices, chain.Value!)
            : OperationResult.Failure($"Boundary scan chain: {chain.ErrorMessage}");

        if (verified.IsFailure)
        {
            await DisconnectAsync();
            return verified;
        }

        foreach (var device in _devices)
            Forget(device);

        _isOn = true;
        return OperationResult.Success();
    }

    /// <summary>Returns all chips to normal operation, the probe stays connected.</summary>
    private async Task<OperationResult> TurnOffAsync()
    {
        _isOn = false;

        var reset = await _boundaryScanService.ResetChainAsync();
        return reset.IsSuccess ? OperationResult.Success() : await FailAsync(reset.ErrorMessage);
    }

    private async Task DisconnectAsync()
    {
        if (!_isConnected)
            return;

        // Disconnecting resets all TAP controllers, the chips return to normal operation
        await _boundaryScanService.DisconnectAsync();
        _isConnected = false;
        _isOn = false;
        ActiveChanged?.Invoke();
    }

    /// <summary>
    /// Closes a connection opened in the Boundary Scan tab. It could hold chips in EXTEST while a step expects them to
    /// run normally, or keep the probe from an external program.
    /// </summary>
    private async Task CloseManualConnectionAsync()
    {
        if (!_isConnected && _boundaryScanService.IsConnected)
            await _boundaryScanService.DisconnectAsync();
    }

    /// <summary>
    /// A failed scan leaves the chain in an unknown state. The session ends, so the next step connects again and
    /// verifies the chain.
    /// </summary>
    private async Task<OperationResult> FailAsync(string message)
    {
        await DisconnectAsync();
        return OperationResult.Failure($"Boundary scan: {message}");
    }

    private static void Forget(SessionDevice device)
    {
        device.ActiveInstruction = null;
        device.Outputs = device.Bsdl?.CreateSafeOutputs() ?? [];
        device.Drives = [];
    }

    private static OperationResult<BsdlDevice?> LoadBsdl(BoundaryScanDeviceConfig config, int position)
    {
        if (string.IsNullOrWhiteSpace(config.BsdlFilePath))
            return OperationResult<BsdlDevice?>.Success(null);

        if (!File.Exists(config.BsdlFilePath))
            return OperationResult<BsdlDevice?>.Failure($"BSDL file of {DeviceName(config, null, position)} not found: {config.BsdlFilePath}");

        var parsed = BsdlParser.ParseFile(config.BsdlFilePath);
        return parsed.IsSuccess
            ? OperationResult<BsdlDevice?>.Success(parsed.Value)
            : OperationResult<BsdlDevice?>.Failure($"{DeviceName(config, null, position)}: {parsed.ErrorMessage}");
    }

    /// <summary>Makes sure the board in the fixture has the chain the project was set up for.</summary>
    private static OperationResult VerifyChain(List<SessionDevice> devices, JtagChainInfo chain)
    {
        var problems = BoundaryScanChainMatcher.Compare(
            devices.Select(d => new ConfiguredChainDevice(d.Name, d.Config, d.Bsdl)).ToList(), chain);

        return problems.Count == 0
            ? OperationResult.Success()
            : OperationResult.Failure($"Boundary scan chain: {problems[0]}");
    }

    /// <summary>
    /// Resolves the pins, bus or nets of a step. A set-up that is not possible fails here, before relays and pins switch.
    /// </summary>
    private OperationResult<StepPlan> CreatePlan(TestStep step)
    {
        static OperationResult<StepPlan> Fail(string message) => OperationResult<StepPlan>.Failure(message);

        var config = step.BoundaryScan;
        var plan = new StepPlan { SettleTimeMs = config.SettleTimeMs };

        foreach (var device in _devices.Where(d => config.TestModeDevices.Contains(d.Config.Id)))
        {
            if (device.Bsdl == null)
                return Fail($"{device.Name} has no BSDL file.");

            plan.TestModeDevices.Add(device);
        }

        foreach (var action in config.PinActions)
        {
            var device = _devices.FirstOrDefault(d => d.Config.Id == action.DeviceId);
            if (device == null)
                return Fail($"Boundary scan device of pin {action.Port} is no longer part of the chain.");

            if (device.Bsdl == null)
                return Fail($"{device.Name} has no BSDL file.");

            var cells = device.Bsdl.GetPortCells(action.Port);

            if (!action.IsDrive)
            {
                if (cells.Input == null)
                    return Fail($"{device.PinName(action.Port)} cannot be read.");

                plan.Checks.Add(new PinCheck(device, cells.Input, action.Port, action.Action == BoundaryScanPinActionType.EXPECT_HIGH, false));
                continue;
            }

            if (cells.Output == null || device.Bsdl.TapPorts.Contains(action.Port))
                return Fail($"{device.PinName(action.Port)} cannot be driven.");

            var drive = new PinDrive(action.Port, cells.Output, action.DriveState);
            if (drive.Cells == null)
                return Fail($"{device.PinName(action.Port)} cannot be switched to Z.");

            if (!plan.Drives.TryGetValue(device, out var drives))
                plan.Drives[device] = drives = [];

            drives.Add(drive);
            plan.TestModeDevices.Add(device);
        }

        foreach (var (device, drives) in plan.Drives)
        {
            if (PinDrive.FindConflict(drives) is { } conflict)
                return Fail($"{device.Name}: {conflict}");
        }

        // Read back driven pins, an explicit expect action for the same pin takes precedence
        if (config.IsVerifyDrivenPins)
        {
            foreach (var (device, drives) in plan.Drives)
            {
                foreach (var drive in drives.Where(d => d.State != PinDriveState.HIGH_Z))
                {
                    var input = device.Bsdl!.GetPortCells(drive.Port).Input;

                    if (input != null && !plan.Checks.Any(c => c.Device == device && string.Equals(c.Port, drive.Port, StringComparison.OrdinalIgnoreCase)))
                        plan.Checks.Add(new PinCheck(device, input, drive.Port, drive.State == PinDriveState.HIGH, true));
                }
            }
        }

        var problem = step.EvaluationSource switch
        {
            TestEvaluationSource.BOUNDARY_SCAN_BUS => PlanBus(plan, step.BoundaryScanBus),
            TestEvaluationSource.BOUNDARY_SCAN_INTERCONNECT => PlanInterconnect(plan),
            _ => null
        };

        return problem == null ? OperationResult<StepPlan>.Success(plan) : Fail(problem);
    }

    /// <summary>Adds the bus of a step to its plan. Returns the reason if the bus cannot be used.</summary>
    private string? PlanBus(StepPlan plan, BoundaryScanBusStepConfig step)
    {
        var bus = _projectModel.BoundaryScan.Buses.FirstOrDefault(b => b.Id == step.BusId);
        if (bus == null)
        {
            return string.IsNullOrEmpty(step.BusId)
                ? "No boundary scan bus selected."
                : "The selected boundary scan bus no longer exists.";
        }

        BusPinDevice? FindDevice(string id) =>
            _devices.FirstOrDefault(d => d.Config.Id == id) is { } d ? new BusPinDevice(d.Name, d.Bsdl) : null;

        var problems = BoundaryScanBusValidator.Validate(bus, FindDevice,
            write: !string.IsNullOrWhiteSpace(step.Command), read: step.BytesToRead > 0);
        if (problems.Count > 0)
            return $"Bus {bus.Name}: {problems[0]}";

        foreach (var pin in bus.Pins.Where(p => p.IsAssigned))
        {
            var device = _devices.First(d => d.Config.Id == pin.DeviceId);
            plan.TestModeDevices.Add(device);

            if (device.Bsdl!.GetPortCells(pin.Port).Output is not { } output)
                continue;

            foreach (var drive in plan.DrivesOf(device))
            {
                if (drive.Cell == output)
                    return $"{device.PinName(drive.Port)} belongs to the bus {bus.Name} and cannot be driven by a pin action.";

                // The enable may only be shared if both pins are driven all the time
                var isDrivenTogether = drive.State != PinDriveState.HIGH_Z && BoundaryScanBusValidator.IsAlwaysDriven(pin.Signal);
                if (output.ControlCell is { } control && control == drive.Cell.ControlCell && !isDrivenTogether)
                    return $"{device.PinName(drive.Port)} shares its output enable with {pin.SignalName} of the bus {bus.Name}.";
            }
        }

        plan.Bus = bus;
        return null;
    }

    /// <summary>Adds the interconnect test to the plan. Returns the reason if it cannot run.</summary>
    private string? PlanInterconnect(StepPlan plan)
    {
        if (_boardService.Board is not { } board)
        {
            return _boardService.LoadError.Length > 0
                ? $"Interconnect test: the board could not be read: {_boardService.LoadError}"
                : "Interconnect test: the project has no board. Choose the KiCad board in the Configuration tab (Board and Nets).";
        }

        var nets = InterconnectNetlist.Build(board, _devices.Select(d => new InterconnectDevice(d.Config, d.Name, d.Bsdl)).ToList());
        var interconnect = InterconnectPlan.Create(nets, _projectModel.BoundaryScan.InterconnectNets);

        if (interconnect.IsEmpty)
            return "Interconnect test: no net is set to Drive, Expect high or Expect low in the Boundary Scan tab.";

        if (interconnect.HasProblems)
        {
            var first = interconnect.Problems.First();
            return $"Interconnect test not run, net {first.Key}: {first.Value[0]}" +
                   (interconnect.Problems.Count > 1 ? $" ({interconnect.Problems.Count} nets with problems, see the Boundary Scan tab)" : "");
        }

        // A pin action must not switch an output of a tested net
        foreach (var pin in TestedOutputs(interconnect))
        {
            var device = DeviceOf(pin);
            var output = pin.Output!;

            if (plan.DrivesOf(device).FirstOrDefault(d => d.Cell == output ||
                    (output.ControlCell is { } control && control == d.Cell.ControlCell)) is { } drive)
                return $"Interconnect test not run: {device.PinName(drive.Port)} is on a tested net or shares its output enable with one, so it cannot be driven by a pin action.";
        }

        plan.TestModeDevices.UnionWith(_devices.Where(d => d.Bsdl != null));
        plan.Interconnect = interconnect;
        return null;
    }

    private static IEnumerable<InterconnectPin> TestedOutputs(InterconnectPlan plan) =>
        plan.DriveNets.SelectMany(n => n.Outputs).Concat(plan.ExpectNets.SelectMany(n => n.Released));

    private SessionDevice DeviceOf(InterconnectPin pin) => _devices.First(d => d.Config.Id == pin.DeviceId);

    /// <summary>
    /// Runs before the relays switch: pins the step does not drive go to their safe values, chips it does not hold in
    /// test mode run normally again. Pins it goes on driving keep their level until ApplyPinsAsync.
    /// </summary>
    private Task<OperationResult> ReleaseUnusedAsync(StepPlan plan) =>
        UpdateChainAsync(
            // Chips that are not in test mode yet only enter it after the relays have switched
            device => device.ActiveInstruction == BoundaryScanInstruction.EXTEST
                ? plan.InstructionOf(device)
                : device.ActiveInstruction ?? BoundaryScanInstruction.BYPASS,
            device => device.Drives
                .Where(d => plan.DrivesOf(device).Any(n => n.Cell == d.Cell))
                .ToList());

    /// <summary>
    /// Brings all chips to the given instructions and driven pins, every other pin of a chip in test mode is at its
    /// safe value. Nothing is shifted if nothing changes.
    /// </summary>
    private async Task<OperationResult> UpdateChainAsync(
        Func<SessionDevice, BoundaryScanInstruction> instructionOf, Func<SessionDevice, List<PinDrive>> drivesOf)
    {
        var targets = _devices
            .Select(device =>
            {
                var instruction = instructionOf(device);
                var drives = instruction == BoundaryScanInstruction.EXTEST ? drivesOf(device) : [];
                return (Device: device, Instruction: instruction, Drives: drives, Outputs: CreateOutputs(device, drives));
            })
            .ToList();

        var isInstructionChanged = targets.Any(t => t.Instruction != t.Device.ActiveInstruction);
        var isOutputChanged = targets.Any(t => t.Instruction == BoundaryScanInstruction.EXTEST && !t.Outputs.SequenceEqual(t.Device.Outputs));

        if (isInstructionChanged || isOutputChanged)
        {
            var entries = targets
                .Select(t => new BoundaryScanChainEntry(t.Device.Config.IrLength, t.Device.Bsdl, t.Instruction, t.Device.ActiveInstruction, t.Outputs))
                .ToList();

            // Loading instructions also shifts the outputs
            var result = isInstructionChanged
                ? await _boundaryScanService.LoadInstructionsAsync(entries)
                : await _boundaryScanService.ScanAsync(entries);

            if (result.IsFailure)
                return await FailAsync(result.ErrorMessage);
        }

        foreach (var (device, instruction, drives, outputs) in targets)
        {
            device.ActiveInstruction = instruction;
            device.Drives = drives;
            device.Outputs = outputs;
        }

        return OperationResult.Success();
    }

    private static bool[] CreateOutputs(SessionDevice device, List<PinDrive> drives)
    {
        var outputs = device.Bsdl?.CreateSafeOutputs() ?? [];

        foreach (var drive in drives)
            BsdlDevice.ApplyDrive(outputs, drive.Cell, drive.State);

        return outputs;
    }

    /// <summary>Returns one message per pin that does not have the expected level.</summary>
    private async Task<OperationResult<IReadOnlyList<string>>> CheckPinsAsync(StepPlan plan, CancellationToken token)
    {
        if (plan.Checks.Count == 0)
            return OperationResult<IReadOnlyList<string>>.Success([]);

        if (plan.SettleTimeMs > 0)
            await Task.Delay(plan.SettleTimeMs, token);

        // Pins are captured at the start of a scan, so this one sees the outputs set before
        var captured = await _boundaryScanService.ScanAsync(Entries());
        if (captured.IsFailure)
            return OperationResult<IReadOnlyList<string>>.Failure((await FailAsync(captured.ErrorMessage)).ErrorMessage);

        var messages = new List<string>();

        foreach (var check in plan.Checks)
        {
            var actual = captured.Value![_devices.IndexOf(check.Device)]![check.Cell.Number];

            if (actual != check.Expected)
                messages.Add($"{check.Device.PinName(check.Port)}: {(check.IsReadBack ? "driven" : "expected")} {(check.Expected ? 1 : 0)}, read {(actual ? 1 : 0)}");
        }

        return OperationResult<IReadOnlyList<string>>.Success(messages);
    }

    /// <summary>
    /// Runs the transaction. The bus pins keep their last state until the step is over, the next step returns them to
    /// their safe values.
    /// </summary>
    private async Task<OperationResult<BusTransactionResult>> ExecuteBusAsync(
        BoundaryScanBus bus, BoundaryScanBusStepConfig step, byte[] write)
    {
        var readCount = Math.Max(0, step.BytesToRead);

        var lines = bus.Pins
            .Where(p => p.IsAssigned)
            .ToDictionary(
                p => new BusLine(p.Signal, p.Index),
                p =>
                {
                    var device = _devices.First(d => d.Config.Id == p.DeviceId);
                    return (Device: device, Cells: device.Bsdl!.GetPortCells(p.Port));
                });

        IBusTransaction transaction = bus.Type switch
        {
            BoundaryScanBusType.I2C => new I2CTransaction(step.I2CAddress, write, readCount),
            BoundaryScanBusType.SPI => new SpiTransaction(bus.SpiMode, bus.IsCsActiveHigh, bus.IsLsbFirst, write, readCount,
                lines.Keys.Select(l => l.Signal).ToHashSet()),
            _ => new PinGroupTransaction(bus.Width, write, readCount)
        };

        // Every state is one scan. Scan n captures the pins of state n-1, so one more scan reads the last state.
        var scans = new List<IReadOnlyList<BoundaryScanChainEntry>>();

        foreach (var state in transaction.Waveform.States)
        {
            foreach (var (line, drive) in state)
            {
                // Releasing an input-only pin needs nothing, it is never driven
                if (lines.TryGetValue(line, out var pin) && pin.Cells.Output is { } output)
                    BsdlDevice.ApplyDrive(pin.Device.Outputs, output, drive);
            }

            scans.Add(Entries());
        }

        scans.Add(Entries());

        var captured = await _boundaryScanService.ScanSequenceAsync(scans);
        if (captured.IsFailure)
            return OperationResult<BusTransactionResult>.Failure((await FailAsync(captured.ErrorMessage)).ErrorMessage);

        var samples = transaction.Waveform.Samples
            .Select(s =>
            {
                var pin = lines[s.Line];
                return captured.Value![s.State + 1][_devices.IndexOf(pin.Device)]![pin.Cells.Input!.Number];
            })
            .ToList();

        // A NACK is a result, not an error: it is explained in the result tooltip and not logged
        return OperationResult<BusTransactionResult>.Success(transaction.Decode(samples));
    }

    /// <summary>
    /// The interconnect test of the nets set up in the Boundary Scan tab. Keeps every pin of a tested net from driving
    /// except its driver, runs all patterns in one sequence of scans and returns to the pins of the step at the end.
    /// </summary>
    private async Task<OperationResult<BoundaryScanInterconnectOutcome>> ExecuteInterconnectAsync(InterconnectPlan plan)
    {
        var before = _devices.Select(d => (bool[])d.Outputs.Clone()).ToList();
        var outputs = plan.DriveNets.SelectMany(n => n.Outputs).ToList();

        // Every pin of a tested net released; only the drivers are enabled below
        foreach (var pin in TestedOutputs(plan))
            BsdlDevice.ApplyDrive(DeviceOf(pin).Outputs, pin.Output!, PinDriveState.HIGH_Z);

        // Every pattern is one scan; scan n captures the pins of pattern n-1, so one more scan reads the last one.
        // Each round has other drivers: all outputs of the drive nets are switched off first, then the drivers of the
        // round are switched on, so a shared output enable is never switched off again by another pin
        var scans = new List<IReadOnlyList<BoundaryScanChainEntry>>();
        for (var pattern = 0; pattern < plan.PatternCount; pattern++)
        {
            var round = plan.RoundOf(pattern);

            foreach (var pin in outputs)
                BsdlDevice.ApplyDrive(DeviceOf(pin).Outputs, pin.Output!, PinDriveState.HIGH_Z);

            for (var i = 0; i < plan.DriveNets.Count; i++)
            {
                var driver = plan.DriveNets[i].DriverIn(round);
                BsdlDevice.ApplyDrive(DeviceOf(driver).Outputs, driver.Output!,
                    plan.DriveLevel(i, pattern) ? PinDriveState.HIGH : PinDriveState.LOW);
            }

            scans.Add(Entries());
        }

        // The last scan already releases the drivers again
        for (var i = 0; i < _devices.Count; i++)
            _devices[i].Outputs = before[i];
        scans.Add(Entries());

        var captured = await _boundaryScanService.ScanSequenceAsync(scans);
        if (captured.IsFailure)
            return OperationResult<BoundaryScanInterconnectOutcome>.Failure((await FailAsync(captured.ErrorMessage)).ErrorMessage);

        var faults = plan.Evaluate((pin, pattern) =>
            captured.Value![pattern + 1][_devices.IndexOf(DeviceOf(pin))]![pin.Input!.Number]);

        var messages = faults.Count > 0
            ? faults
            : [$"{plan.DriveNets.Count} nets driven by {plan.DriveNets.Sum(n => n.Drivers.Count)} pins in turn, " +
               $"{plan.ExpectNets.Count} nets checked for a fixed level, {plan.PatternCount} patterns."];

        // Faults are measured results like an out-of-limit reading: shown in the result tooltip, not logged
        return OperationResult<BoundaryScanInterconnectOutcome>.Success(new BoundaryScanInterconnectOutcome(faults.Count, messages));
    }

    private List<BoundaryScanChainEntry> Entries() =>
        _devices
            .Select(d => new BoundaryScanChainEntry(d.Config.IrLength, d.Bsdl, d.ActiveInstruction ?? BoundaryScanInstruction.BYPASS,
                d.ActiveInstruction, (bool[])d.Outputs.Clone()))
            .ToList();

    // Same fallback as the Boundary Scan tab: user name, BSDL entity, position
    private static string DeviceName(BoundaryScanDeviceConfig config, BsdlDevice? bsdl, int position) =>
        !string.IsNullOrWhiteSpace(config.Name) ? config.Name
        : bsdl != null ? bsdl.EntityName
        : $"Device {position}";
}