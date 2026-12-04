namespace ATLab.Enums;

/// <summary>
/// When a scope step arms the oscilloscope: before the step switches its relays (to catch what the stimulus
/// causes) or after the relays and the step delay.
/// </summary>
public enum ScopeArmTiming
{
    BEFORE_STIMULUS,
    AFTER_STIMULUS
}
