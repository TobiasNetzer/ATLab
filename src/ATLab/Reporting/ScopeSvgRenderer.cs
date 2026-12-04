using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ATLab.Controls;
using ATLab.Helpers;
using ATLab.Models;
using ATLab.Services;

namespace ATLab.Reporting;

/// <summary>
/// Draws a scope step's waveform as SVG for the PDF report: grid with time and voltage labels, the trace, the
/// measurement's levels and, for an envelope, the band with the samples outside it. Print colors on white.
/// </summary>
public static class ScopeSvgRenderer
{
    private const double Width = 760;
    private const double Height = 250;
    private const double Left = 58;
    private const double Right = 10;
    private const double Top = 8;
    private const double Bottom = 22;

    private const string GridColor = "#D4D4D8";
    private const string LabelColor = "#52525B";
    private const string TraceColor = "#1D4ED8";
    private const string ReferenceColor = "#71717A";
    private const string BandColor = "#22C55E";
    private const string OutsideColor = "#DC2626";
    private const string LevelColor = "#7C3AED";

    public static string Render(ScopeWaveform waveform, ScopeEvaluation? evaluation, ScopeWaveform? reference)
    {
        var plotWidth = Width - Left - Right;
        var plotHeight = Height - Top - Bottom;

        var xMin = waveform.XStart;
        var xMax = waveform.XEnd;
        if (reference != null)
        {
            xMin = Math.Min(xMin, reference.XStart);
            xMax = Math.Max(xMax, reference.XEnd);
        }
        if (!(xMax > xMin))
            xMax = xMin + 1e-6;

        var (yMin, yMax) = RangeY(waveform, evaluation, reference);

        double X(double t) => Left + (t - xMin) / (xMax - xMin) * plotWidth;
        double Y(double v) => Top + plotHeight - (v - yMin) / (yMax - yMin) * plotHeight;

        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture,
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{Width}\" height=\"{Height}\" viewBox=\"0 0 {Width} {Height}\">");
        svg.Append($"<rect x=\"0\" y=\"0\" width=\"{F(Width)}\" height=\"{F(Height)}\" fill=\"#FFFFFF\"/>");

        // Grid and labels
        foreach (var t in ScopeView.Ticks(xMin, xMax, 8))
        {
            var x = X(t);
            svg.Append($"<line x1=\"{F(x)}\" y1=\"{F(Top)}\" x2=\"{F(x)}\" y2=\"{F(Top + plotHeight)}\" stroke=\"{GridColor}\" stroke-width=\"0.6\"/>");
            svg.Append($"<text x=\"{F(x)}\" y=\"{F(Height - 6)}\" font-size=\"9\" fill=\"{LabelColor}\" text-anchor=\"middle\" font-family=\"Arial\">{Escape(UnitParser.Format(t, "s", 3, true))}</text>");
        }
        foreach (var v in ScopeView.Ticks(yMin, yMax, 6))
        {
            var y = Y(v);
            svg.Append($"<line x1=\"{F(Left)}\" y1=\"{F(y)}\" x2=\"{F(Left + plotWidth)}\" y2=\"{F(y)}\" stroke=\"{GridColor}\" stroke-width=\"0.6\"/>");
            svg.Append($"<text x=\"{F(Left - 4)}\" y=\"{F(y + 3)}\" font-size=\"9\" fill=\"{LabelColor}\" text-anchor=\"end\" font-family=\"Arial\">{Escape(UnitParser.Format(v, "V", 3, true))}</text>");
        }

        svg.Append($"<clipPath id=\"plot\"><rect x=\"{F(Left)}\" y=\"{F(Top)}\" width=\"{F(plotWidth)}\" height=\"{F(plotHeight)}\"/></clipPath>");
        svg.Append("<g clip-path=\"url(#plot)\">");

        // Envelope band: one polygon per covered stretch
        if (evaluation?.BandLower is { } lower && evaluation.BandUpper is { } upper)
        {
            foreach (var stretch in Stretches(lower, upper))
            {
                var columns = Decimate(stretch.First, stretch.Last, (int)plotWidth);
                var top = columns.Select(c => $"{F(X(waveform.TimeAt(c.First)))},{F(Y(Max(upper, c)))}");
                var bottom = columns.AsEnumerable().Reverse().Select(c => $"{F(X(waveform.TimeAt(c.First)))},{F(Y(Min(lower, c)))}");
                svg.Append($"<polygon points=\"{string.Join(" ", top.Concat(bottom))}\" fill=\"{BandColor}\" fill-opacity=\"0.25\" stroke=\"none\"/>");
            }
        }

        if (reference != null)
            svg.Append(Trace(reference, X, Y, plotWidth, ReferenceColor, 0.8, "stroke-dasharray=\"3,2\""));

        svg.Append(Trace(waveform, X, Y, plotWidth, TraceColor, 1.1, string.Empty));

        if (evaluation?.Outside is { } outside)
        {
            foreach (var column in Decimate(0, waveform.Count - 1, (int)plotWidth))
            {
                var lo = float.MaxValue;
                var hi = float.MinValue;
                for (var i = column.First; i <= column.Last; i++)
                {
                    if (!outside[i])
                        continue;
                    lo = Math.Min(lo, waveform.Values[i]);
                    hi = Math.Max(hi, waveform.Values[i]);
                }
                if (lo > hi)
                    continue;
                var x = X(waveform.TimeAt(column.First));
                svg.Append($"<line x1=\"{F(x)}\" y1=\"{F(Y(hi) - 1.5)}\" x2=\"{F(x)}\" y2=\"{F(Y(lo) + 1.5)}\" stroke=\"{OutsideColor}\" stroke-width=\"1.6\"/>");
            }
        }

        if (evaluation != null)
        {
            foreach (var level in evaluation.Levels)
            {
                var y = Y(level.Value);
                svg.Append($"<line x1=\"{F(Left)}\" y1=\"{F(y)}\" x2=\"{F(Left + plotWidth)}\" y2=\"{F(y)}\" stroke=\"{LevelColor}\" stroke-width=\"0.8\" stroke-dasharray=\"5,3\"/>");
                svg.Append($"<text x=\"{F(Left + plotWidth - 3)}\" y=\"{F(y - 3)}\" font-size=\"8\" fill=\"{LevelColor}\" text-anchor=\"end\" font-family=\"Arial\">{Escape($"{level.Label} {UnitParser.Format(level.Value, "V", 4, true)}")}</text>");
            }
        }

        // Trigger point
        if (0 >= xMin && 0 <= xMax)
            svg.Append($"<line x1=\"{F(X(0))}\" y1=\"{F(Top)}\" x2=\"{F(X(0))}\" y2=\"{F(Top + plotHeight)}\" stroke=\"{ReferenceColor}\" stroke-width=\"0.6\" stroke-dasharray=\"2,3\"/>");

        svg.Append("</g>");
        svg.Append($"<rect x=\"{F(Left)}\" y=\"{F(Top)}\" width=\"{F(plotWidth)}\" height=\"{F(plotHeight)}\" fill=\"none\" stroke=\"{GridColor}\" stroke-width=\"0.8\"/>");
        svg.Append("</svg>");
        return svg.ToString();
    }

    private static (double Min, double Max) RangeY(ScopeWaveform waveform, ScopeEvaluation? evaluation, ScopeWaveform? reference)
    {
        var values = waveform.Values.AsEnumerable();
        if (reference != null) values = values.Concat(reference.Values);
        if (evaluation?.BandLower != null) values = values.Concat(evaluation.BandLower);
        if (evaluation?.BandUpper != null) values = values.Concat(evaluation.BandUpper);

        var min = double.MaxValue;
        var max = double.MinValue;
        foreach (var v in values)
        {
            if (float.IsNaN(v)) continue;
            min = Math.Min(min, v);
            max = Math.Max(max, v);
        }
        if (evaluation != null)
            foreach (var level in evaluation.Levels)
            {
                min = Math.Min(min, level.Value);
                max = Math.Max(max, level.Value);
            }

        if (min > max)
            return (-1, 1);
        var span = max - min;
        if (span <= 0)
            span = Math.Max(Math.Abs(max), 1e-3);
        return (min - span * 0.08, max + span * 0.08);
    }

    /// <summary>The trace as one path, with the range of the samples of each column when they are dense.</summary>
    private static string Trace(ScopeWaveform waveform, Func<double, double> x, Func<double, double> y, double width,
        string color, double strokeWidth, string extra)
    {
        var path = new StringBuilder();
        var first = true;
        foreach (var column in Decimate(0, waveform.Count - 1, (int)(width * 2)))
        {
            var lo = float.MaxValue;
            var hi = float.MinValue;
            for (var i = column.First; i <= column.Last; i++)
            {
                lo = Math.Min(lo, waveform.Values[i]);
                hi = Math.Max(hi, waveform.Values[i]);
            }

            var px = F(x(waveform.TimeAt(column.First)));
            path.Append(first ? 'M' : 'L').Append(px).Append(',').Append(F(y(lo)));
            if (hi > lo)
                path.Append('L').Append(px).Append(',').Append(F(y(hi)));
            first = false;
        }

        return $"<path d=\"{path}\" fill=\"none\" stroke=\"{color}\" stroke-width=\"{F(strokeWidth)}\" {extra}/>";
    }

    private static List<(int First, int Last)> Decimate(int first, int last, int columns)
    {
        var result = new List<(int, int)>();
        var count = last - first + 1;
        if (count <= 0)
            return result;
        var step = Math.Max(1, (int)Math.Ceiling(count / (double)Math.Max(1, columns)));
        for (var i = first; i <= last; i += step)
            result.Add((i, Math.Min(last, i + step - 1)));
        return result;
    }

    private static IEnumerable<(int First, int Last)> Stretches(float[] lower, float[] upper)
    {
        var start = -1;
        for (var i = 0; i <= lower.Length; i++)
        {
            var valid = i < lower.Length && !float.IsNaN(lower[i]) && !float.IsNaN(upper[i]);
            if (valid && start < 0)
                start = i;
            else if (!valid && start >= 0)
            {
                if (i - 1 > start)
                    yield return (start, i - 1);
                start = -1;
            }
        }
    }

    private static float Max(float[] values, (int First, int Last) column)
    {
        var max = float.MinValue;
        for (var i = column.First; i <= column.Last; i++) max = Math.Max(max, values[i]);
        return max;
    }

    private static float Min(float[] values, (int First, int Last) column)
    {
        var min = float.MaxValue;
        for (var i = column.First; i <= column.Last; i++) min = Math.Min(min, values[i]);
        return min;
    }

    private static string F(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Escape(string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
