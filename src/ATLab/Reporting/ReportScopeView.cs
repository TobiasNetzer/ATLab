namespace ATLab.Reporting;

/// <summary>A scope step's waveform for the PDF test report: SVG of the waveform, the measurement and its result.</summary>
public sealed record ReportScopeView(int StepNumber, string StepName, string Measurement, string Result, bool IsPassed, string Svg);
