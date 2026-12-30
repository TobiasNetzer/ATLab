using System;
using System.Globalization;

namespace ATLab.Helpers;

/// <summary>
/// Formats measured values with the decimal places of the project settings, and with more where rounding would mislead:
/// a value outside the limits is not shown as the limit, and a small value not as 0 or far off.
/// </summary>
public static class ResultFormatter
{
    private const int MaxPrecision = 15;

    // For values below 1 without SI prefix
    private const double MaxRoundingError = 0.05;

    public static string Format(double value, string? unit, int precision, double lowerLimit, double upperLimit)
    {
        // Without prefix: no unit, or one in braces
        var isPlain = string.IsNullOrEmpty(unit) || unit.StartsWith('{') && unit.EndsWith('}');
        var plainUnit = isPlain ? unit?.Trim('{', '}') ?? string.Empty : string.Empty;

        for (var p = Math.Min(precision, MaxPrecision); p <= MaxPrecision; p++)
        {
            string text;
            double shown;
            bool isTooCoarse;

            if (isPlain)
            {
                shown = Math.Round(value, p);
                text = shown.ToString("0." + new string('#', p), CultureInfo.CurrentCulture) + plainUnit;
                // 0.0000012 is neither 0 nor 0.000001
                isTooCoarse = Math.Abs(value) < 1 && Math.Abs(shown - value) > Math.Abs(value) * MaxRoundingError;
            }
            else
            {
                text = UnitParser.Format(value, unit, p);
                if (!UnitParser.TryParse(UnitParser.Format(value, unit, p, useInvariantCulture: true), out shown, unit))
                    return text;
                isTooCoarse = shown == 0 && value != 0;
            }

            if (!isTooCoarse && IsWithin(shown, lowerLimit, upperLimit) == IsWithin(value, lowerLimit, upperLimit))
                return text;
        }

        return value.ToString("G15", CultureInfo.CurrentCulture) + (isPlain ? plainUnit : unit);
    }

    private static bool IsWithin(double value, double lowerLimit, double upperLimit)
    {
        var rounded = NumberHelper.RoundToSignificantDigits(value);
        return rounded >= NumberHelper.RoundToSignificantDigits(lowerLimit) &&
               rounded <= NumberHelper.RoundToSignificantDigits(upperLimit);
    }
}
