using System.Collections.Generic;
using ATLab.Enums;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ATLab.Models;

/// <summary>
/// Settings of a multimeter step: function, range (null = auto) and the options of the function (e.g. nplc). An option
/// that is not set uses the default of the device's profile.
/// </summary>
public partial class MultimeterStepConfig : ObservableObject
{
    [ObservableProperty]
    private MultimeterFunction _function = MultimeterFunction.DC_VOLTAGE;

    /// <summary>Fixed range in the base unit of the function; null for auto range.</summary>
    [ObservableProperty]
    private double? _range;

    [ObservableProperty]
    private Dictionary<string, string> _options = new();

    public MultimeterStepConfig()
    {
    }

    public MultimeterStepConfig(MultimeterStepConfig other)
    {
        Function = other.Function;
        Range = other.Range;
        Options = new Dictionary<string, string>(other.Options);
    }

    /// <summary>Sets an option; a new dictionary, so the change is noticed and the project marked as changed.</summary>
    public void SetOption(string id, string value)
    {
        if (Options.TryGetValue(id, out var current) && current == value)
            return;
        Options = new Dictionary<string, string>(Options) { [id] = value };
    }
}
