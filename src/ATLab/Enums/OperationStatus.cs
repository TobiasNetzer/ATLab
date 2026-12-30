namespace ATLab.Enums;

/// <summary>Outcome of an operation, see OperationResult.</summary>
public enum OperationStatus
{
    SUCCESS,
    FAILURE,
    TIMEOUT,
    NACK,

    /// <summary>The waveform has nothing to measure (no amplitude, edges or pulse): a result of the board under test.</summary>
    NO_SIGNAL,

    /// <summary>A boundary scan pin does not have the expected level: a result of the board under test.</summary>
    PIN_MISMATCH
}