namespace ATLab.Records;

/// <summary>Whether a measured value is within the limits, and its deviation from nominal in percent (null if nominal is 0).</summary>
public record TestEvaluationResult(bool IsValid, double? Deviation);