using ATLab.Enums;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ATLab.Models;

/// <summary>
/// Settings of an "Oscilloscope" test step: how the scope is set up and triggered, when it is armed and what is
/// calculated from the captured waveform. The device is the step's target device.
/// </summary>
public partial class ScopeStepConfig : ObservableObject
{
    /// <summary>Evaluate the waveform of the last scope step instead of capturing a new one.</summary>
    [ObservableProperty]
    private bool _isUsePreviousCapture;

    [ObservableProperty]
    private int _channel = 1;

    [ObservableProperty]
    private ScopeCoupling _coupling = ScopeCoupling.DC;

    /// <summary>Volts per division.</summary>
    [ObservableProperty]
    private double _verticalScale = 1;

    /// <summary>Offset in volts.</summary>
    [ObservableProperty]
    private double _verticalOffset;

    /// <summary>Seconds per division.</summary>
    [ObservableProperty]
    private double _timeScale = 1e-3;

    /// <summary>Horizontal position (trigger offset) in seconds.</summary>
    [ObservableProperty]
    private double _timePosition;

    [ObservableProperty]
    private ScopeTriggerSource _triggerSource = ScopeTriggerSource.CH1;

    [ObservableProperty]
    private ScopeTriggerSlope _triggerSlope = ScopeTriggerSlope.RISING;

    [ObservableProperty]
    private ScopeTriggerMode _triggerMode = ScopeTriggerMode.NORMAL;

    /// <summary>Trigger level in volts.</summary>
    [ObservableProperty]
    private double _triggerLevel;

    /// <summary>How long the step waits for the trigger, in seconds.</summary>
    [ObservableProperty]
    private double _triggerTimeout = 5;

    [ObservableProperty]
    private ScopeArmTiming _armTiming = ScopeArmTiming.BEFORE_STIMULUS;

    [ObservableProperty]
    private ScopeMeasurement _measurement = ScopeMeasurement.PEAK_TO_PEAK;

    /// <summary>Envelope: allowed deviation from the reference waveform in volts.</summary>
    [ObservableProperty]
    private double _envelopeVoltageTolerance = 0.1;

    /// <summary>Envelope: allowed shift of the reference waveform in time, in seconds.</summary>
    [ObservableProperty]
    private double _envelopeTimeTolerance;

    [ObservableProperty]
    private ScopeReferenceWaveform? _referenceWaveform;

    public ScopeStepConfig()
    {
    }

    public ScopeStepConfig(ScopeStepConfig other)
    {
        IsUsePreviousCapture = other.IsUsePreviousCapture;
        Channel = other.Channel;
        Coupling = other.Coupling;
        VerticalScale = other.VerticalScale;
        VerticalOffset = other.VerticalOffset;
        TimeScale = other.TimeScale;
        TimePosition = other.TimePosition;
        TriggerSource = other.TriggerSource;
        TriggerSlope = other.TriggerSlope;
        TriggerMode = other.TriggerMode;
        TriggerLevel = other.TriggerLevel;
        TriggerTimeout = other.TriggerTimeout;
        ArmTiming = other.ArmTiming;
        Measurement = other.Measurement;
        EnvelopeVoltageTolerance = other.EnvelopeVoltageTolerance;
        EnvelopeTimeTolerance = other.EnvelopeTimeTolerance;
        // The reference waveform is never changed in place, the copy may share it
        ReferenceWaveform = other.ReferenceWaveform;
    }
}
