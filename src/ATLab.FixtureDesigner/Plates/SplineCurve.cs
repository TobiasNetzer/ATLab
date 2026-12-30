using System;
using System.Collections.Generic;
using System.Linq;

namespace ATLab.FixtureDesigner.Plates;

/// <summary>Points on a B-spline, also a rational one (NURBS), from its control points, knots and weights.</summary>
public static class SplineCurve
{
    /// <summary>Segments between two knots.</summary>
    private const int Steps = 24;

    public static List<(double X, double Y)> Points(IReadOnlyList<(double X, double Y)> control, int degree,
        IReadOnlyList<double> knots, IReadOnlyList<double> weights)
    {
        degree = Math.Clamp(degree, 1, control.Count - 1);

        // Without usable knots: evenly spaced ones, the curve starting and ending at the outer control points
        if (knots.Count != control.Count + degree + 1 || knots.Zip(knots.Skip(1)).Any(k => k.Second < k.First) ||
            knots[control.Count] <= knots[degree])
            knots = Enumerable.Range(0, control.Count + degree + 1)
                .Select(i => (double)Math.Clamp(i - degree, 0, control.Count - degree)).ToList();

        double WeightOf(int i) => weights.Count == control.Count && weights[i] > 0 ? weights[i] : 1;
        var points = new List<(double X, double Y)>();
        for (var span = degree; span < control.Count; span++)
        {
            var (from, to) = (knots[span], knots[span + 1]);
            if (to <= from)
                continue;

            for (var step = points.Count == 0 ? 0 : 1; step <= Steps; step++)
                points.Add(At(from + (to - from) * step / Steps, span));
        }

        return points;

        // De Boor's algorithm, on the control points multiplied by their weights
        (double X, double Y) At(double t, int span)
        {
            var d = Enumerable.Range(span - degree, degree + 1)
                .Select(i => (X: control[i].X * WeightOf(i), Y: control[i].Y * WeightOf(i), W: WeightOf(i))).ToArray();
            for (var r = 1; r <= degree; r++)
            for (var j = degree; j >= r; j--)
            {
                var i = span - degree + j;
                var width = knots[i + degree - r + 1] - knots[i];
                var a = width > 0 ? (t - knots[i]) / width : 0;
                d[j] = ((1 - a) * d[j - 1].X + a * d[j].X, (1 - a) * d[j - 1].Y + a * d[j].Y, (1 - a) * d[j - 1].W + a * d[j].W);
            }

            return (d[degree].X / d[degree].W, d[degree].Y / d[degree].W);
        }
    }
}
