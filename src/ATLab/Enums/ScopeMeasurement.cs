namespace ATLab.Enums;

/// <summary>
/// What a scope step calculates from the captured waveform. New values are appended so stored projects keep their
/// numbers.
/// </summary>
public enum ScopeMeasurement
{
    MAXIMUM,
    MINIMUM,
    PEAK_TO_PEAK,
    MEAN,
    RMS,
    TOP,
    BASE,
    AMPLITUDE,
    FREQUENCY,
    PERIOD,
    RISE_TIME,
    FALL_TIME,
    POSITIVE_PULSE_WIDTH,
    NEGATIVE_PULSE_WIDTH,
    DUTY_CYCLE,
    POSITIVE_OVERSHOOT,
    NEGATIVE_OVERSHOOT,
    ENVELOPE
}
