using System;
using System.Collections.Generic;
using System.Linq;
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

    public bool IsCaptureMissing { get; private set; }

    public void Reset()
    {
        LastCapture = null;
        IsCaptureMissing = false;
    }

    public void SkipCapture()
    {
        // Without a new waveform, later steps must not evaluate the one of an earlier step
        LastCapture = null;
        IsCaptureMissing = true;
    }

    public async Task<OperationResult<bool>> ArmAsync(ScopeStepConfig config, string deviceId, List<string> log, CancellationToken token)
    {
        SkipCapture();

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
        if (!waveform.IsSuccess)
            return waveform;
        if (waveform.Value!.Values.Any(IsInvalid))
            return OperationResult<ScopeWaveform>.Failure("The waveform contains invalid samples.");

        LastCapture = waveform.Value;
        IsCaptureMissing = false;
        return waveform;
    }

    // SCPI devices send 9.9E37 (infinity) or 9.91E37 (not a number) for a missing value
    private static bool IsInvalid(float value) => !(Math.Abs(value) < 9.8e37f);
}
