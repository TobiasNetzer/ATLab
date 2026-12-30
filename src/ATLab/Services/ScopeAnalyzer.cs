using System;
using System.Collections.Generic;
using System.Linq;
using ATLab.Enums;
using ATLab.Models;

namespace ATLab.Services;

/// <summary>A horizontal line drawn on the waveform to show a level a measurement used.</summary>
public sealed record ScopeLevel(string Label, double Value);

/// <summary>
/// Result of a scope measurement: the value and what the scope view draws with it (levels, the tolerance band of an
/// envelope and its samples outside the band).
/// </summary>
public sealed class ScopeEvaluation
{
    public double Value { get; init; }
    public IReadOnlyList<ScopeLevel> Levels { get; init; } = [];

    /// <summary>Envelope: lower and upper limit for every sample, NaN where the reference waveform does not reach.</summary>
    public float[]? BandLower { get; init; }
    public float[]? BandUpper { get; init; }

    /// <summary>Envelope: samples outside the band.</summary>
    public bool[]? Outside { get; init; }
}

/// <summary>
/// Calculates the measurements of a scope step from the waveform. Levels follow IEEE 181: top and base are the most
/// frequent values of the upper and lower half (max and min for signals without flat levels), edges cross the 50 %
/// level with a hysteresis of ±10 % of the amplitude, rise and fall time run from 10 % to 90 %.
/// </summary>
public static class ScopeAnalyzer
{
    /// <summary>Peak-to-peak value in divisions below which a waveform is noise on a flat signal.</summary>
    private const double MinimumSignalDivisions = 0.2;

    /// <summary>Share of the samples of a half that have to lie close to its most frequent value to make a flat level.</summary>
    private const double FlatLevelShare = 0.4;

    public static string UnitOf(ScopeMeasurement measurement) => measurement switch
    {
        ScopeMeasurement.FREQUENCY => "Hz",
        ScopeMeasurement.PERIOD or ScopeMeasurement.RISE_TIME or ScopeMeasurement.FALL_TIME
            or ScopeMeasurement.POSITIVE_PULSE_WIDTH or ScopeMeasurement.NEGATIVE_PULSE_WIDTH => "s",
        ScopeMeasurement.DUTY_CYCLE or ScopeMeasurement.POSITIVE_OVERSHOOT or ScopeMeasurement.NEGATIVE_OVERSHOOT => "%",
        ScopeMeasurement.ENVELOPE => string.Empty,
        _ => "V"
    };

    public static OperationResult<ScopeEvaluation> Evaluate(ScopeWaveform waveform, ScopeStepConfig config)
    {
        if (waveform.Count < 2)
            return Fail("The waveform has no samples.");

        var values = waveform.Values;
        var min = double.MaxValue;
        var max = double.MinValue;
        double sum = 0, sumSquares = 0;
        foreach (var v in values)
        {
            min = Math.Min(min, v);
            max = Math.Max(max, v);
            sum += v;
            sumSquares += (double)v * v;
        }

        var measurement = config.Measurement;
        switch (measurement)
        {
            case ScopeMeasurement.MAXIMUM:
                return Ok(max, new ScopeLevel("Max", max));
            case ScopeMeasurement.MINIMUM:
                return Ok(min, new ScopeLevel("Min", min));
            case ScopeMeasurement.PEAK_TO_PEAK:
                return Ok(max - min, new ScopeLevel("Max", max), new ScopeLevel("Min", min));
            case ScopeMeasurement.MEAN:
                return Ok(sum / values.Length, new ScopeLevel("Mean", sum / values.Length));
            case ScopeMeasurement.RMS:
                return Ok(Math.Sqrt(sumSquares / values.Length), new ScopeLevel("Mean", sum / values.Length));
            case ScopeMeasurement.ENVELOPE:
                return Envelope(waveform, config);
        }

        var (top, bottom) = TopBase(values, min, max);
        var amplitude = top - bottom;
        var topLevel = new ScopeLevel("Top", top);
        var baseLevel = new ScopeLevel("Base", bottom);
        var isFlat = !(amplitude > 0) || max - min < MinimumSignalDivisions * waveform.VerticalScale;

        switch (measurement)
        {
            case ScopeMeasurement.TOP:
                return Ok(top, topLevel);
            case ScopeMeasurement.BASE:
                return Ok(bottom, baseLevel);
            case ScopeMeasurement.AMPLITUDE:
                return Ok(amplitude, topLevel, baseLevel);
            case ScopeMeasurement.POSITIVE_OVERSHOOT:
                return !isFlat
                    ? Ok((max - top) / amplitude * 100, new ScopeLevel("Max", max), topLevel, baseLevel)
                    : NoSignal("The signal has no amplitude.");
            case ScopeMeasurement.NEGATIVE_OVERSHOOT:
                return !isFlat
                    ? Ok((bottom - min) / amplitude * 100, topLevel, baseLevel, new ScopeLevel("Min", min))
                    : NoSignal("The signal has no amplitude.");
        }

        if (isFlat)
            return NoSignal("The signal is flat (less than 0.2 divisions peak-to-peak).");

        var mid = (top + bottom) / 2;
        var edges = FindEdges(waveform, mid, amplitude * 0.1);
        var rising = edges.Where(e => e.IsRising).ToList();
        var falling = edges.Where(e => !e.IsRising).ToList();
        var midLevel = new ScopeLevel("50 %", mid);

        switch (measurement)
        {
            case ScopeMeasurement.PERIOD:
            case ScopeMeasurement.FREQUENCY:
            {
                var period = Period(rising, falling);
                if (period is not > 0)
                    return NoSignal("Two edges of the same direction are needed for period and frequency.");
                return measurement == ScopeMeasurement.PERIOD
                    ? Ok(period.Value, midLevel)
                    : Ok(1 / period.Value, midLevel);
            }
            case ScopeMeasurement.POSITIVE_PULSE_WIDTH:
            {
                var width = PulseWidth(edges, startsRising: true);
                return width is { } w ? Ok(w, midLevel) : NoSignal("No complete positive pulse in the waveform.");
            }
            case ScopeMeasurement.NEGATIVE_PULSE_WIDTH:
            {
                var width = PulseWidth(edges, startsRising: false);
                return width is { } w ? Ok(w, midLevel) : NoSignal("No complete negative pulse in the waveform.");
            }
            case ScopeMeasurement.DUTY_CYCLE:
            {
                var period = Period(rising, falling);
                var width = PulseWidth(edges, startsRising: true);
                if (period is not > 0 || width is not { } w)
                    return NoSignal("A complete period with a positive pulse is needed for the duty cycle.");
                return Ok(w / period.Value * 100, midLevel);
            }
            case ScopeMeasurement.RISE_TIME:
            case ScopeMeasurement.FALL_TIME:
            {
                var isRise = measurement == ScopeMeasurement.RISE_TIME;
                var low = bottom + 0.1 * amplitude;
                var high = bottom + 0.9 * amplitude;
                var time = TransitionTime(waveform, edges, isRise, low, high);
                return time is { } t
                    ? Ok(t, new ScopeLevel("90 %", high), new ScopeLevel("10 %", low))
                    : NoSignal(isRise ? "No complete rising edge in the waveform." : "No complete falling edge in the waveform.");
            }
            default:
                return Fail($"Unknown measurement {measurement}.");
        }
    }

    private static OperationResult<ScopeEvaluation> Ok(double value, params ScopeLevel[] levels) =>
        OperationResult<ScopeEvaluation>.Success(new ScopeEvaluation { Value = value, Levels = levels });

    private static OperationResult<ScopeEvaluation> Fail(string message) =>
        OperationResult<ScopeEvaluation>.Failure(message);

    // The waveform lacks what the measurement needs: a result of the board under test, not an execution error
    private static OperationResult<ScopeEvaluation> NoSignal(string message) =>
        OperationResult<ScopeEvaluation>.NoSignal(message);

    // ----- Levels -----

    /// <summary>
    /// The most frequent value in the upper and in the lower half of the range (histogram of 256 bins, mean of the
    /// samples in the fullest bin). A half whose samples do not gather around that value, e.g. of a triangle, has no flat
    /// level: its level is the maximum or minimum.
    /// </summary>
    public static (double Top, double Base) TopBase(float[] values, double min, double max)
    {
        if (!(max > min))
            return (max, min);

        const int bins = 256;
        var counts = new int[bins];
        var sums = new double[bins];
        var scale = (bins - 1) / (max - min);
        foreach (var v in values)
        {
            var bin = Math.Clamp((int)Math.Round((v - min) * scale), 0, bins - 1);
            counts[bin]++;
            sums[bin] += v;
        }

        int Mode(int from, int to)
        {
            var best = from;
            for (var i = from; i < to; i++)
                if (counts[i] > counts[best])
                    best = i;
            return best;
        }

        // Close to the level: within ±5 % of the range
        bool IsFlatLevel(int level, int from, int to)
        {
            const int reach = bins / 20;
            int near = 0, all = 0;
            for (var i = from; i < to; i++)
            {
                all += counts[i];
                if (Math.Abs(i - level) <= reach)
                    near += counts[i];
            }
            return near >= FlatLevelShare * all;
        }

        var lower = Mode(0, bins / 2);
        var upper = Mode(bins / 2, bins);
        var bottom = IsFlatLevel(lower, 0, bins / 2) ? sums[lower] / counts[lower] : min;
        var top = IsFlatLevel(upper, bins / 2, bins) ? sums[upper] / counts[upper] : max;
        return (top, bottom);
    }

    // ----- Edges -----

    public readonly record struct Edge(double Time, bool IsRising, int Index);

    /// <summary>
    /// Crossings of the mid level. A crossing counts once the signal has passed mid ± hysteresis, so noise around the
    /// level does not make extra edges. Index is the sample before the crossing.
    /// </summary>
    public static List<Edge> FindEdges(ScopeWaveform waveform, double mid, double hysteresis)
    {
        var values = waveform.Values;
        var edges = new List<Edge>();
        var high = mid + hysteresis;
        var low = mid - hysteresis;
        int state = 0; // -1 low, 1 high, 0 not known yet
        var lastChange = 0;

        for (var i = 0; i < values.Length; i++)
        {
            var v = values[i];
            if (state <= 0 && v > high)
            {
                if (state < 0 && FindCrossing(values, lastChange, i, mid) is { } j)
                    edges.Add(new Edge(CrossTime(waveform, j, mid), true, j));
                state = 1;
                lastChange = i;
            }
            else if (state >= 0 && v < low)
            {
                if (state > 0 && FindCrossing(values, lastChange, i, mid) is { } j)
                    edges.Add(new Edge(CrossTime(waveform, j, mid), false, j));
                state = -1;
                lastChange = i;
            }
        }

        return edges;
    }

    /// <summary>The last sample j in [from, to) where the signal crosses the level between j and j + 1.</summary>
    private static int? FindCrossing(float[] values, int from, int to, double level)
    {
        for (var j = to - 1; j >= from; j--)
        {
            if ((values[j] <= level && values[j + 1] > level) || (values[j] >= level && values[j + 1] < level))
                return j;
        }

        return null;
    }

    private static double CrossTime(ScopeWaveform waveform, int j, double level)
    {
        var v0 = waveform.Values[j];
        var v1 = waveform.Values[j + 1];
        var fraction = v1 != v0 ? Math.Clamp((level - v0) / (v1 - v0), 0, 1) : 0.5;
        return waveform.TimeAt(j) + fraction * waveform.XIncrement;
    }

    /// <summary>Mean period over all edges of one direction, the direction with more edges.</summary>
    private static double? Period(List<Edge> rising, List<Edge> falling)
    {
        var edges = rising.Count >= falling.Count ? rising : falling;
        if (edges.Count < 2)
            edges = rising.Count < falling.Count ? rising : falling;
        if (edges.Count < 2)
            return null;
        return (edges[^1].Time - edges[0].Time) / (edges.Count - 1);
    }

    /// <summary>Mean width of the complete pulses: from an edge to the next edge of the other direction.</summary>
    private static double? PulseWidth(List<Edge> edges, bool startsRising)
    {
        var widths = new List<double>();
        for (var i = 0; i + 1 < edges.Count; i++)
        {
            if (edges[i].IsRising == startsRising && edges[i + 1].IsRising != startsRising)
                widths.Add(edges[i + 1].Time - edges[i].Time);
        }

        return widths.Count > 0 ? widths.Average() : null;
    }

    /// <summary>
    /// Mean 10 % to 90 % time of the edges of one direction. Each edge is searched between its neighbours, so an edge
    /// cut off by the end of the record is left out.
    /// </summary>
    private static double? TransitionTime(ScopeWaveform waveform, List<Edge> edges, bool rising, double low, double high)
    {
        var values = waveform.Values;
        var times = new List<double>();

        for (var e = 0; e < edges.Count; e++)
        {
            if (edges[e].IsRising != rising)
                continue;

            var from = e > 0 ? edges[e - 1].Index + 1 : 0;
            var to = e + 1 < edges.Count ? edges[e + 1].Index : values.Length - 1;
            var j = edges[e].Index;

            // Before the mid crossing the start level, after it the end level
            var startLevel = rising ? low : high;
            var endLevel = rising ? high : low;

            int? start = null;
            for (var k = j; k >= from; k--)
            {
                if (rising ? values[k] <= startLevel : values[k] >= startLevel)
                {
                    start = k;
                    break;
                }
            }

            int? end = null;
            for (var k = j + 1; k <= to; k++)
            {
                if (rising ? values[k] >= endLevel : values[k] <= endLevel)
                {
                    end = k;
                    break;
                }
            }

            if (start is not { } s || end is not { } m || s + 1 > values.Length - 1 || m < 1)
                continue;

            var tStart = CrossTime(waveform, s, startLevel);
            var tEnd = CrossTime(waveform, m - 1, endLevel);
            if (tEnd > tStart)
                times.Add(tEnd - tStart);
        }

        return times.Count > 0 ? times.Average() : null;
    }

    // ----- Envelope -----

    /// <summary>
    /// Counts the samples outside the band around the reference waveform. The band at a sample spans the reference values
    /// within ± time tolerance, widened by the voltage tolerance. Samples the reference waveform does not reach count
    /// as outside, and so do reference samples the waveform does not reach. Both ends may differ by the time tolerance
    /// plus one sample, because the trigger point lies anywhere between two samples.
    /// </summary>
    private static OperationResult<ScopeEvaluation> Envelope(ScopeWaveform waveform, ScopeStepConfig config)
    {
        if (config.ReferenceWaveform?.Waveform is not { Count: >= 2 } reference)
            return Fail("No reference waveform taught yet.");

        var timeTolerance = Math.Max(0, config.EnvelopeTimeTolerance);
        var band = Band(waveform, reference, Math.Max(0, config.EnvelopeVoltageTolerance), timeTolerance);
        var outside = new bool[waveform.Count];
        var count = 0;
        for (var i = 0; i < waveform.Count; i++)
        {
            var v = waveform.Values[i];
            if (float.IsNaN(band.Lower[i]) || v < band.Lower[i] || v > band.Upper[i])
            {
                outside[i] = true;
                count++;
            }
        }

        var reach = timeTolerance + EndTolerance(waveform, reference);
        for (var i = 0; i < reference.Count; i++)
        {
            var t = reference.TimeAt(i);
            if (t < waveform.XStart - reach || t > waveform.XEnd + reach)
                count++;
        }

        return OperationResult<ScopeEvaluation>.Success(new ScopeEvaluation
        {
            Value = count,
            BandLower = band.Lower,
            BandUpper = band.Upper,
            Outside = outside
        });
    }

    /// <summary>One sample, by which the ends of waveform and reference waveform may always differ.</summary>
    private static double EndTolerance(ScopeWaveform waveform, ScopeWaveform reference) =>
        Math.Max(waveform.XIncrement, reference.XIncrement) * (1 + 1e-6);

    /// <summary>
    /// Lower and upper band limit at each sample time of the waveform. Sliding minimum and maximum over the reference
    /// samples (the windows only move forward, so monotonic queues keep it linear), plus the interpolated reference values
    /// at both window ends. Up to one sample past an end of the reference waveform the value of that end applies.
    /// </summary>
    public static (float[] Lower, float[] Upper) Band(ScopeWaveform waveform, ScopeWaveform reference, double voltageTolerance,
        double timeTolerance)
    {
        var lower = new float[waveform.Count];
        var upper = new float[waveform.Count];
        var g = reference.Values;
        var endTolerance = EndTolerance(waveform, reference);

        var maxQueue = new int[g.Length];
        var minQueue = new int[g.Length];
        int maxHead = 0, maxTail = 0, minHead = 0, minTail = 0;
        var next = 0;

        for (var i = 0; i < waveform.Count; i++)
        {
            var t = waveform.TimeAt(i);
            if (t + timeTolerance < reference.XStart - endTolerance || t - timeTolerance > reference.XEnd + endTolerance)
            {
                lower[i] = upper[i] = float.NaN;
                continue;
            }

            var t0 = Math.Clamp(t - timeTolerance, reference.XStart, reference.XEnd);
            var t1 = Math.Clamp(t + timeTolerance, reference.XStart, reference.XEnd);

            var first = (int)Math.Ceiling((t0 - reference.XStart) / reference.XIncrement - 1e-9);
            var last = (int)Math.Floor((t1 - reference.XStart) / reference.XIncrement + 1e-9);
            first = Math.Clamp(first, 0, g.Length - 1);
            last = Math.Clamp(last, -1, g.Length - 1);

            while (next <= last)
            {
                while (maxTail > maxHead && g[maxQueue[maxTail - 1]] <= g[next]) maxTail--;
                maxQueue[maxTail++] = next;
                while (minTail > minHead && g[minQueue[minTail - 1]] >= g[next]) minTail--;
                minQueue[minTail++] = next;
                next++;
            }

            while (maxTail > maxHead && maxQueue[maxHead] < first) maxHead++;
            while (minTail > minHead && minQueue[minHead] < first) minHead++;

            var a = reference.ValueAt(t0);
            var b = reference.ValueAt(t1);
            var high = Math.Max(a, b);
            var low = Math.Min(a, b);
            if (first <= last)
            {
                if (maxTail > maxHead) high = Math.Max(high, g[maxQueue[maxHead]]);
                if (minTail > minHead) low = Math.Min(low, g[minQueue[minHead]]);
            }

            lower[i] = (float)(low - voltageTolerance);
            upper[i] = (float)(high + voltageTolerance);
        }

        return (lower, upper);
    }
}
