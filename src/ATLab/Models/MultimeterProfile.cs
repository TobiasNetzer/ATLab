using System.Collections.Generic;

namespace ATLab.Models;

/// <summary>
/// The commands of a multimeter family. Every function the meter offers has its own entry; the step editor only
/// shows the functions, ranges and options found here.
/// </summary>
public sealed class MultimeterProfile : InstrumentProfile
{
    /// <summary>Query that triggers and returns one reading, e.g. READ?.</summary>
    public string Read { get; set; } = "READ?";

    /// <summary>Base timeout of a reading in ms; the integration time of the step is added.</summary>
    public int ReadTimeoutMs { get; set; } = 5000;

    /// <summary>The functions by name (DC_VOLTAGE, AC_VOLTAGE, …).</summary>
    public Dictionary<string, MultimeterProfileFunction> Functions { get; set; } = new();
}

/// <summary>
/// One measurement function: the commands that select it, its ranges and options. Commands are sent in this order:
/// <see cref="Configure"/>, the range commands, the option commands.
/// </summary>
public sealed class MultimeterProfileFunction
{
    public List<string> Configure { get; set; } = [];

    /// <summary>Selects auto range; empty if the function has no auto range.</summary>
    public List<string> AutoRange { get; set; } = [];

    /// <summary>Selects a fixed range, with the placeholder {range}.</summary>
    public List<string> Range { get; set; } = [];

    /// <summary>The fixed ranges in the base unit of the function (V, A, Ω, F).</summary>
    public List<double> Ranges { get; set; } = [];

    /// <summary>Replaces the profile's read query for this function; empty to use it.</summary>
    public string Read { get; set; } = string.Empty;

    /// <summary>Settings such as nplc, inputImpedance or autoZero, by id.</summary>
    public Dictionary<string, MultimeterProfileOption> Options { get; set; } = new();
}

/// <summary>
/// A setting of a function with a fixed list of values, sent with the placeholder {value}. Known ids (nplc, rate,
/// inputImpedance, autoZero, acFilter, aperture, sensor) get a translated label; others show <see cref="Label"/>.
/// </summary>
public sealed class MultimeterProfileOption
{
    public string Label { get; set; } = string.Empty;

    /// <summary>Unit of numeric values for display, e.g. Hz or s; empty to show the values as they are.</summary>
    public string Unit { get; set; } = string.Empty;

    public List<string> Values { get; set; } = [];

    /// <summary>Display texts of values, e.g. HIGH → "> 10 GΩ".</summary>
    public Dictionary<string, string> Labels { get; set; } = new();

    /// <summary>Value used when the step has none; the first value if empty.</summary>
    public string Default { get; set; } = string.Empty;

    public List<string> Commands { get; set; } = [];
}
