using System.Collections.Generic;

namespace ATLab.Models;

/// <summary>
/// The commands of an instrument family, read from a JSON file: an oscilloscope (<see cref="ScopeProfile"/>) or a
/// multimeter (<see cref="MultimeterProfile"/>). Commands contain placeholders such as <c>{channel}</c> or
/// <c>{range}</c>; <c>{name|map}</c> replaces the value through a table of <see cref="Maps"/>.
/// </summary>
public abstract class InstrumentProfile
{
    public const string OscilloscopeKind = "oscilloscope";
    public const string MultimeterKind = "multimeter";

    /// <summary>"oscilloscope" or "multimeter".</summary>
    public string Kind { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary>Tables that turn an ATLab value into the device's text, e.g. coupling DC → DCLimit.</summary>
    public Dictionary<string, Dictionary<string, string>> Maps { get; set; } = new();

    /// <summary>
    /// Sent once per test run before the first command, to start from a defined state; empty for none. A command that
    /// ends with <c>?</c> (e.g. <c>*OPC?</c>) is queried, so ATLab waits until the instrument has finished the reset.
    /// </summary>
    public List<string> Reset { get; set; } = [];

    /// <summary>How long a query among the reset commands may take in ms, e.g. <c>*OPC?</c> after <c>*RST</c>.</summary>
    public int ResetTimeoutMs { get; set; } = 10000;

    /// <summary>Queried after the setup until it reports no error; empty to skip the check.</summary>
    public string ErrorQuery { get; set; } = string.Empty;

    /// <summary>Timeout of the text queries in ms.</summary>
    public int QueryTimeoutMs { get; set; } = 2000;
}
