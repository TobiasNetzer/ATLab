using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Models;

namespace ATLab.Interfaces;

/// <summary>
/// An oscilloscope as the scope steps see it, however it is reached: an instrument with a profile, or later hardware
/// of its own. The exchanged commands, if any, are added to the log shown when a step fails.
/// </summary>
public interface IOscilloscope
{
    ScopeCapabilities Capabilities { get; }

    /// <summary>Sets up channel, time base and trigger and starts a single acquisition.</summary>
    Task<OperationResult<bool>> ArmAsync(ScopeStepConfig config, List<string> log, CancellationToken token);

    /// <summary>Waits until the armed acquisition is complete and reads the waveform of the step's channel.</summary>
    Task<OperationResult<ScopeWaveform>> AcquireAsync(ScopeStepConfig config, List<string> log, CancellationToken token);
}
