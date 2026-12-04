namespace ATLab.Enums;

/// <summary>Why a run in development mode is paused.</summary>
public enum DebugPauseReason
{
    /// <summary>Before a step: a breakpoint or the previous single step.</summary>
    BEFORE_STEP,

    /// <summary>After a failed step, before its Fail-Action and with the hardware state kept.</summary>
    FAILURE
}
