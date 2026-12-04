namespace ATLab.Enums;

/// <summary>
/// Where a test step gets its measured value from, in the order of the selection list: instruments, devices and
/// interfaces, boundary scan, the operator, calculations and other sources.
/// </summary>
public enum TestEvaluationSource
{
    NONE,
    MULTIMETER,
    SCOPE,
    COMMAND,
    SCRIPT,
    INTERFACE,
    BOUNDARY_SCAN,
    BOUNDARY_SCAN_BUS,
    BOUNDARY_SCAN_INTERCONNECT,
    USER_CONFIRMATION,
    USER_INPUT,
    EXPRESSION,
    FILE,
    EXTERNAL_PROGRAM
}
