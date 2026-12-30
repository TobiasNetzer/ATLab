using System.Globalization;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ATLab.Models;

/// <summary>
/// Named value used in commands and expressions: a runtime variable, a script variable or a system variable.
/// </summary>
public partial class CustomVariable : ObservableObject
{
    [ObservableProperty]
    private string _name = string.Empty;
    
    [ObservableProperty]
    private string _value = string.Empty;

    // System variables use reserved names (e.g. "sys.Date") that bypass normalization
    public bool IsSystem { get; init; }

    // Set while the value is a measured number: the same number with a decimal point
    private string? _invariantNumber;

    partial void OnValueChanged(string value) => _invariantNumber = null;

    /// <summary>Stores a measured number, shown in the culture of the user.</summary>
    public void SetNumber(double number)
    {
        Value = number.ToString("G15", CultureInfo.CurrentCulture);
        _invariantNumber = number.ToString("G15", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The value for commands: measured numbers always have a decimal point, a value entered by the user is used as
    /// it is (e.g. the channel list "1,2").
    /// </summary>
    public string GetCommandValue() => _invariantNumber ?? Value;

    partial void OnNameChanged(string value)
    {
        if (IsSystem)
            return;

        var normalized = value.Replace(" ", "_");
        
        normalized = Regex.Replace(normalized, @"[^A-Za-z0-9_]", "");
        
        if (normalized != value)
            Name = normalized;
    }

    public CustomVariable Clone()
    {
        var clone = new CustomVariable { IsSystem = IsSystem, Name = Name, Value = Value };
        clone._invariantNumber = _invariantNumber;
        return clone;
    }
}