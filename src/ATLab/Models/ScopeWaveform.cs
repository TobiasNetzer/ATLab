using System;
using System.Buffers.Binary;

namespace ATLab.Models;

/// <summary>
/// Samples of one oscilloscope channel in volts with an even time axis: sample i lies at
/// <c>XStart + i * XIncrement</c> seconds, relative to the trigger.
/// </summary>
public sealed class ScopeWaveform
{
    public ScopeWaveform(double xStart, double xIncrement, float[] values)
    {
        XStart = xStart;
        XIncrement = xIncrement;
        Values = values;
    }

    public double XStart { get; }
    public double XIncrement { get; }
    public float[] Values { get; }

    /// <summary>Volts per division of the capture, which tells noise from a signal; 0 if not known.</summary>
    public double VerticalScale { get; init; }

    public int Count => Values.Length;
    public double XEnd => XStart + (Count - 1) * XIncrement;

    public double TimeAt(int index) => XStart + index * XIncrement;

    /// <summary>Value at a time between the samples, linearly interpolated; NaN outside the record.</summary>
    public double ValueAt(double time)
    {
        if (Count == 0 || XIncrement <= 0)
            return double.NaN;

        var position = (time - XStart) / XIncrement;
        if (position < -1e-9 || position > Count - 1 + 1e-9)
            return double.NaN;

        position = Math.Clamp(position, 0, Count - 1);
        var index = (int)Math.Floor(position);
        if (index >= Count - 1)
            return Values[Count - 1];

        var fraction = position - index;
        return Values[index] + (Values[index + 1] - Values[index]) * fraction;
    }

    /// <summary>The samples as little endian float32, Base64 encoded, the form stored in the project.</summary>
    public string ToBase64()
    {
        var bytes = new byte[Values.Length * 4];
        for (var i = 0; i < Values.Length; i++)
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 4), Values[i]);
        return Convert.ToBase64String(bytes);
    }

    public static float[] ValuesFromBase64(string base64)
    {
        if (string.IsNullOrEmpty(base64))
            return [];

        var bytes = Convert.FromBase64String(base64);
        var values = new float[bytes.Length / 4];
        for (var i = 0; i < values.Length; i++)
            values[i] = BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(i * 4));
        return values;
    }
}
