using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Models;

namespace ATLab.Interfaces;

/// <summary>
/// Drives an oscilloscope of the Device Manager through its profile: sets it up and arms it, waits for the
/// acquisition and reads the waveform. Keeps the last captured waveform for steps that evaluate it again.
/// </summary>
public interface IScopeSession
{
    /// <summary>The waveform of the last scope step; null at the start of a run and if that step got none.</summary>
    ScopeWaveform? LastCapture { get; }

    /// <summary>The last scope step got no waveform, e.g. because the trigger was missing.</summary>
    bool IsCaptureMissing { get; }

    /// <summary>Forgets the last capture, called when a run starts.</summary>
    void Reset();

    /// <summary>Discards the last capture because a step that should capture ended before it.</summary>
    void SkipCapture();

    /// <summary>
    /// Sets up channel, time base and trigger and starts a single acquisition; the last capture is discarded. The exchanged commands are added to
    /// <paramref name="log"/>, shown when the step fails.
    /// </summary>
    Task<OperationResult<bool>> ArmAsync(ScopeStepConfig config, string deviceId, List<string> log, CancellationToken token);

    /// <summary>Waits until the armed acquisition is complete and reads the waveform of the step's channel.</summary>
    Task<OperationResult<ScopeWaveform>> AcquireAsync(ScopeStepConfig config, string deviceId, List<string> log, CancellationToken token);
}
