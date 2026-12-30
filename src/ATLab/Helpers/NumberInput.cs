using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace ATLab.Helpers;

/// <summary>
/// Lets every number field accept comma and point as decimal separator, whatever the system uses. ShadUI's own filter
/// drops the comma, so "2,5" would become 25; it is switched off in App.axaml.
/// </summary>
public static class NumberInput
{
    private const string AllowedCharacters = "0123456789.,-";

    public static void Register()
    {
        InputElement.TextInputEvent.AddClassHandler<NumericUpDown>((_, e) =>
        {
            if (e.Text is { } text && !text.All(AllowedCharacters.Contains))
                e.Handled = true;
        }, RoutingStrategies.Tunnel);

        // Covers typed and pasted text
        NumericUpDown.TextProperty.Changed.AddClassHandler<NumericUpDown>((field, _) =>
        {
            if (field.Text is not { } text)
                return;

            var normalized = Normalize(text, CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator);
            if (normalized != text)
                field.Text = normalized;
        });
    }

    /// <summary>A single comma or point is the decimal separator; a text with more of them stays as it is.</summary>
    public static string Normalize(string text, string decimalSeparator) =>
        text.Count(c => c is ',' or '.') == 1
            ? text.Replace(",", decimalSeparator).Replace(".", decimalSeparator)
            : text;
}
