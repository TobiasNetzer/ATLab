namespace ATLab.Helpers;

/// <summary>Units that the Oscilloscope and Multimeter sources set by themselves.</summary>
public static class MeasurementUnits
{
    /// <summary>True for an empty unit and one of these units. A unit entered by the user, e.g. "mm", is kept.</summary>
    public static bool IsReplaceable(string unit) =>
        unit.Trim() is "" or "V" or "A" or "Ω" or "Hz" or "s" or "F" or "°C" or "%";
}
