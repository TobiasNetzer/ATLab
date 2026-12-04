using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ATLab.Interfaces;
using ATLab.Models;

namespace ATLab.Services;

/// <summary>
/// Oscilloscope source of the test steps: finds the oscilloscope of the step's device and keeps the last captured
/// waveform for steps that evaluate it again.
/// </summary>
public class ScopeSession : IScopeSession
{
    private readonly IInstrumentProvider _instruments;

    public ScopeSession(IInstrumentProvider instruments)
    {
        _instruments = instruments;
    }

    public ScopeWaveform? LastCapture { get; private set; }

    public void Reset() => LastCapture = null;

    public async Task<OperationResult<bool>> ArmAsync(ScopeStepConfig config, string deviceId, List<string> log, CancellationToken token)
    {
        var scope = _instruments.GetOscilloscope(deviceId);
        return scope.IsSuccess
            ? await scope.Value!.ArmAsync(config, log, token)
            : OperationResult<bool>.Failure(scope.ErrorMessage);
    }

    public async Task<OperationResult<ScopeWaveform>> AcquireAsync(ScopeStepConfig config, string deviceId, List<string> log, CancellationToken token)
    {
        var scope = _instruments.GetOscilloscope(deviceId);
        if (scope.IsFailure)
            return OperationResult<ScopeWaveform>.Failure(scope.ErrorMessage);

        var waveform = await scope.Value!.AcquireAsync(config, log, token);
        if (waveform.IsSuccess)
            LastCapture = waveform.Value;
        return waveform;
    }
}
