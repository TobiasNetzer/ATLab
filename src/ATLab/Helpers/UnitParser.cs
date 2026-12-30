using System;
using System.Globalization;

namespace ATLab.Helpers;

/// <summary>Parses and formats values with SI prefixes, e.g. "4k7" or "500ms", relative to a step's unit.</summary>
public static class UnitParser
{
    public static bool TryParse(string? input, out double result, string? unit = null)
    {
        result = 0;
        if (string.IsNullOrWhiteSpace(input)) return false;

        input = TrimParentheses(input);

        // A unit in braces is shown without them, so it is also entered without them
        if (unit != null && unit.StartsWith('{') && unit.EndsWith('}'))
            unit = unit.Trim('{', '}');
        
        if (!string.IsNullOrEmpty(unit) && EndsWithUnit(input, unit))
        {
            input = TrimParentheses(input.Substring(0, input.Length - unit.Length));
        }

        var multiplier = 1.0;
        
        if (input.EndsWith('p'))
        {
            multiplier = 1e-12;
            input = input.Substring(0, input.Length - 1);
        }
        else if (input.EndsWith('n'))
        {
            multiplier = 1e-9;
            input = input.Substring(0, input.Length - 1);
        }
        // Micro sign and Greek mu
        else if (input.EndsWith('u') || input.EndsWith('\u00B5') || input.EndsWith('\u03BC'))
        {
            multiplier = 1e-6;
            input = input.Substring(0, input.Length - 1);
        }
        else if (input.EndsWith('m'))
        {
            multiplier = 1e-3;
            input = input.Substring(0, input.Length - 1);
        }
        else if (input.EndsWith('k'))
        {
            multiplier = 1e3;
            input = input.Substring(0, input.Length - 1);
        }
        else if (input.EndsWith('M'))
        {
            multiplier = 1e6;
            input = input.Substring(0, input.Length - 1);
        }
        else if (input.EndsWith('G'))
        {
            multiplier = 1e9;
            input = input.Substring(0, input.Length - 1);
        }

        input = TrimParentheses(input).Replace(',', '.');

        if (!double.TryParse(
                input,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var value) || !double.IsFinite(value)) return false;
        result = NumberHelper.RoundToSignificantDigits(value * multiplier);
        return true;

    }

    // ({Ref}) with Ref = 5 is 5
    private static string TrimParentheses(string input)
    {
        input = input.Trim();
        while (input.StartsWith('(') && input.EndsWith(')'))
            input = input[1..^1].Trim();
        return input;
    }

    // The unit is also accepted in the wrong case (5v), unless it reads as an SI prefix: with unit N, 5n means 5 nN
    private static bool EndsWithUnit(string input, string unit) =>
        input.EndsWith(unit, StringComparison.Ordinal) ||
        input.EndsWith(unit, StringComparison.OrdinalIgnoreCase) && !(unit.Length == 1 && "pnumkMG".Contains(input[^1]));

    public static string Format(double value, string? unit = null, int precision = 6, bool useInvariantCulture = false)
    {
        var culture = useInvariantCulture ? CultureInfo.InvariantCulture : CultureInfo.CurrentCulture;

        if (unit != null && unit.StartsWith('{') && unit.EndsWith('}'))
        {
            var trimmedUnit = unit.Trim('{', '}');
            var valueString = value.ToString("G15", culture);
            return $"{valueString}{trimmedUnit}";
        }
        
        var absValue = Math.Abs(value);
        var suffix = "";
        var displayValue = value;

        switch (absValue)
        {
            case >= 1e6:
                displayValue = value / 1e6;
                suffix = "M";
                break;
            case >= 1e3:
                displayValue = value / 1e3;
                suffix = "k";
                break;
            case >= 1:
            case 0:
                displayValue = value;
                suffix = "";
                break;
            case >= 1e-3:
                displayValue = value / 1e-3;
                suffix = "m";
                break;
            case >= 1e-6:
                displayValue = value / 1e-6;
                suffix = "u";
                break;
            case >= 1e-9:
                displayValue = value / 1e-9;
                suffix = "n";
                break;
            case >= 1e-12:
                displayValue = value / 1e-12;
                suffix = "p";
                break;
        }

        var format = "0." + new string('#', precision);
        var formattedValue = displayValue.ToString(format, culture);
        return $"{formattedValue}{suffix}{unit ?? ""}";
    }
}