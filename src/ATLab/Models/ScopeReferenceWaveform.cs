using System.Text.Json.Serialization;

namespace ATLab.Models;

/// <summary>
/// Reference waveform of an Envelope measurement, taught from a good unit. Stored in the project: time axis and the
/// samples as Base64 encoded float32 values.
/// </summary>
public sealed class ScopeReferenceWaveform
{
    private ScopeWaveform? _waveform;

    public double XStart { get; init; }
    public double XIncrement { get; init; }
    public string Samples { get; init; } = string.Empty;

    public static ScopeReferenceWaveform From(ScopeWaveform waveform) => new()
    {
        XStart = waveform.XStart,
        XIncrement = waveform.XIncrement,
        Samples = waveform.ToBase64(),
        _waveform = waveform
    };

    /// <summary>The decoded samples, decoded once.</summary>
    [JsonIgnore]
    public ScopeWaveform Waveform => _waveform ??= new ScopeWaveform(XStart, XIncrement, ScopeWaveform.ValuesFromBase64(Samples));
}
