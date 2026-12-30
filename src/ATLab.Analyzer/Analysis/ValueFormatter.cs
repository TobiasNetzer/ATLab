using System;
using System.Globalization;

namespace ATLab.Analyzer.Analysis;

/// <summary>
/// Formats values like ATLab: with an SI prefix (0.0047 "V" → "4.7mV"), or unscaled when the unit is in braces
/// ("{°C}" → "23.5°C").
/// </summary>
public static class ValueFormatter
{
    private static readonly (double Factor, string Prefix)[] Prefixes =
    [
        (1e9, "G"), (1e6, "M"), (1e3, "k"), (1, ""), (1e-3, "m"), (1e-6, "u"), (1e-9, "n"), (1e-12, "p"), (1e-15, "f")
    ];

    /// <param name="value">The value without prefix.</param>
    /// <param name="unit">The unit as in the result file, may be empty or in braces.</param>
    /// <param name="significantDigits">Digits shown, trailing zeros are dropped (111.7057 mA → 111.71mA).</param>
    /// <param name="culture">Number format, the current culture if null.</param>
    public static string Format(double? value, string? unit, int significantDigits = 5, CultureInfo? culture = null)
    {
        if (value is not { } v || !double.IsFinite(v))
            return string.Empty;

        unit ??= string.Empty;
        var (factor, prefix) = Scale(v, unit);
        return Round(v / factor, significantDigits, culture ?? CultureInfo.CurrentCulture) + prefix + DisplayUnit(unit);
    }

    /// <summary>
    /// Like <see cref="Format"/>, with more digits if rounding would show a value outside the limits as one inside or
    /// vice versa (3.30004 V with the limit 3.3 V).
    /// </summary>
    public static string FormatResult(double? value, string? unit, double? lowerLimit, double? upperLimit)
    {
        const int maxDigits = 15;

        if (value is not { } v || !double.IsFinite(v))
            return string.Empty;

        var factor = Scale(v, unit ?? string.Empty).Factor;
        var isWithin = IsWithin(v, lowerLimit, upperLimit);
        var digits = 5;
        while (digits < maxDigits)
        {
            var shown = double.Parse(Round(v / factor, digits, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture) * factor;
            if (IsWithin(shown, lowerLimit, upperLimit) == isWithin)
                break;
            digits++;
        }

        return Format(v, unit, digits);
    }

    // The tolerance covers the rounding error of the scaling
    private static bool IsWithin(double value, double? lowerLimit, double? upperLimit) =>
        (lowerLimit is not { } l || value >= l - Math.Abs(l) * 1e-13) &&
        (upperLimit is not { } u || value <= u + Math.Abs(u) * 1e-13);

    /// <summary>A share as percentage, with more decimals if rounding would show it as 0 or 100 %.</summary>
    public static string Percent(double share)
    {
        const int maxDecimals = 6;

        var decimals = 1;
        if (share is > 0 and < 1)
        {
            while (decimals < maxDecimals && Math.Round(share * 100, decimals) is 0 or 100)
                decimals++;
        }

        return share.ToString("P" + decimals, CultureInfo.CurrentCulture);
    }

    /// <summary>Factor and SI prefix a value is shown with; none without a unit or with a unit in braces.</summary>
    private static (double Factor, string Prefix) Scale(double v, string unit)
    {
        if (unit.Length == 0 || IsUnscaled(unit))
            return (1, "");

        var abs = Math.Abs(v);
        var (factor, prefix) = (1d, "");

        if (abs > 0)
        {
            foreach (var candidate in Prefixes)
            {
                (factor, prefix) = candidate;
                if (abs >= candidate.Factor)
                    break;
            }
        }

        return (factor, prefix);
    }

    /// <summary>
    /// Reads a value typed by the user, with an optional SI prefix and unit: "5m", "5 mV", "0,005", "2.5k".
    /// Both decimal separators are accepted.
    /// </summary>
    public static bool TryParse(string? text, string? unit, out double value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        var s = text.Trim().Replace(" ", "");
        var unitText = DisplayUnit(unit);
        if (unitText.Length > 0 && s.EndsWith(unitText, StringComparison.OrdinalIgnoreCase))
            s = s[..^unitText.Length];

        var factor = 1d;
        if (s.Length > 1 && !char.IsDigit(s[^1]))
        {
            factor = s[^1] switch
            {
                'G' => 1e9, 'M' => 1e6, 'k' or 'K' => 1e3, 'm' => 1e-3, 'u' or 'µ' or 'μ' => 1e-6, 'n' => 1e-9, 'p' => 1e-12,
                _ => double.NaN
            };
            s = s[..^1];
        }

        if (double.IsNaN(factor) ||
            !double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
            return false;

        value = number * factor;
        return double.IsFinite(value);
    }

    /// <summary>True for a unit in braces, which ATLab shows without SI prefix.</summary>
    public static bool IsUnscaled(string? unit) =>
        unit is { Length: >= 2 } && unit[0] == '{' && unit[^1] == '}';

    /// <summary>The unit text without braces, for tables and exports.</summary>
    public static string DisplayUnit(string? unit) =>
        IsUnscaled(unit) ? unit![1..^1] : unit ?? string.Empty;

    private static string Round(double value, int significantDigits, CultureInfo culture)
    {
        // Digits before the decimal point; negative for leading zeros after it (0.0012 → -2)
        var integerDigits = value == 0 ? 1 : (int)Math.Floor(Math.Log10(Math.Abs(value))) + 1;
        var decimals = Math.Clamp(significantDigits - integerDigits, 0, 20);
        return value.ToString("0." + new string('#', decimals), culture);
    }
}