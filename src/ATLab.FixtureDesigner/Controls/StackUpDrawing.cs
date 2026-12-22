using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ATLab.FixtureDesigner.Fixture;
using ATLab.FixtureDesigner.Localization;
using ATLab.Pcb.Fixture;
using Avalonia;
using Avalonia.Media;

namespace ATLab.FixtureDesigner.Controls;

/// <summary>
/// Side view of the plates, the board and one probe of every type, open and closed. The heights are to scale, the widths
/// are not. The open view ends at the board, as the plates above it are lifted off; plates whose distance is not entered
/// are left out.
/// </summary>
public sealed class StackUpDrawing : DimensionSketch
{
    public static readonly StyledProperty<StackUp?> StackProperty =
        AvaloniaProperty.Register<StackUpDrawing, StackUp?>(nameof(Stack));

    public StackUp? Stack
    {
        get => GetValue(StackProperty);
        set => SetValue(StackProperty, value);
    }

    static StackUpDrawing() => AffectsRender<StackUpDrawing>(StackProperty);

    protected override double DesignWidth => 540;
    protected override double DesignHeight => 300;

    /// <summary>The sketch needs the lower half: the board's height and both distances of the bottom probe plate.</summary>
    public static bool CanDraw(StackUp? stack) => stack is { BelowOpen: not null, BelowClosed: not null };

    private const double PlateWidth = 140;
    private const int MaxProbes = 3;

    protected override void Draw(DrawingContext context)
    {
        if (Stack is not { BoardRest: { } rest, BelowOpen: { } belowOpen, BelowClosed: { } belowClosed } stack ||
            stack.Distances is not { BottomOpen: { } gapOpen, BottomClosed: { } gapClosed })
            return;

        const double top = 26, bottom = 292, openLeft = 48, closedLeft = 246, namesLeft = 398;
        var thickness = stack.Thickness;
        var moving = thickness[FixturePlate.MovingPlate];
        var bottomPlate = thickness[FixturePlate.BottomProbePlate];

        // The plates above the board, as far as their distances are known; from the bottom probe plate up
        var movingTop = gapClosed + moving;
        double? upperFace = stack.AboveClosed > 0 ? movingTop + stack.MovingToUpper : null;
        double? pressureFace = !stack.HasTopProbePlate ? upperFace
            : upperFace + thickness[FixturePlate.TopProbePlate] + stack.Distances.TopProbeToPressure;
        var highest = Math.Max(belowOpen + stack.BoardThickness, belowClosed + stack.BoardThickness);
        if (upperFace is { } face)
            highest = Math.Max(highest, face + thickness[stack.UpperPlate]);
        if (pressureFace is { } pressure)
            highest = Math.Max(highest, pressure + thickness[FixturePlate.PressurePlate]);
        var scale = (bottom - top) / (highest + bottomPlate);
        double Y(double z) => bottom - (z + bottomPlate) * scale;

        var linePen = new Pen(Ink, 1.2);
        var muted = Brush("ChartMuted", Brushes.Gray);
        var dimensionPen = new Pen(muted);
        var plateBrush = Brush("ChartMuted", Brushes.Gray, 0.25);
        var partBrush = Brush("ChartMuted", Brushes.Gray, 0.6);
        var probePen = new Pen(Brush("InfoColor", Brushes.SteelBlue), 4);

        void Text(string text, double x, double y, bool centered = false, bool bold = false)
        {
            var formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface(FontFamily.Default, FontStyle.Normal, bold ? FontWeight.SemiBold : FontWeight.Normal), 11, Ink);
            context.DrawText(formatted, new Point(centered ? x - formatted.Width / 2 : x, y - formatted.Height / 2));
        }

        // A plate from its lower face, with gaps for what passes through it
        void Plate(double left, double z, double height, IEnumerable<double>? openings = null)
        {
            var from = left;
            foreach (var x in (openings ?? []).Order().Append(left + PlateWidth + 6))
            {
                var to = Math.Min(x - 6, left + PlateWidth);
                context.DrawRectangle(plateBrush, linePen, new Rect(new Point(from, Y(z + height)), new Point(to, Y(z))));
                from = x + 6;
            }
        }

        void Distance(double x, double from, double to, double value)
        {
            context.DrawLine(dimensionPen, new Point(x, Y(from)), new Point(x, Y(to)));
            foreach (var z in new[] { from, to })
                context.DrawLine(dimensionPen, new Point(x - 4, Y(z)), new Point(x + 4, Y(z)));
            var text = new FormattedText(value.ToString("0.0#", CultureInfo.CurrentCulture), CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, new Typeface(FontFamily.Default), 11, Ink);
            context.DrawText(text, new Point(x - 7 - text.Width, (Y(from) + Y(to) - text.Height) / 2));
        }

        var below = stack.Probes.Where(p => p.IsBelow && p.Type.Height > 0).Take(MaxProbes).ToList();
        var above = stack.Probes.Where(p => !p.IsBelow && p.Type.Height > 0).Take(MaxProbes).ToList();
        static double ProbeX(double left, int index) => left + 40 + index * 18;

        void Lower(double left, double gap, double boardZ)
        {
            Plate(left, -bottomPlate, bottomPlate);
            Plate(left, gap, moving, below.Select((_, i) => ProbeX(left, i)));

            // The board on a support pin at each side
            foreach (var x in new[] { left + 14, left + PlateWidth - 14 })
                context.DrawRectangle(partBrush, null, new Rect(new Point(x - 5, Y(gap + moving + rest)), new Point(x + 5, Y(gap + moving))));
            var boardHeight = Math.Max(stack.BoardThickness * scale, 3);
            context.DrawRectangle(BoardBrush, null, new Rect(left + 4, Y(boardZ) - boardHeight, PlateWidth - 8, boardHeight));

            // A probe ends at the board, or at its own height if it does not reach it
            for (var i = 0; i < below.Count; i++)
                context.DrawLine(probePen, new Point(ProbeX(left, i), Y(0)), new Point(ProbeX(left, i), Y(Math.Min(below[i].Type.Height, boardZ))));
            Distance(left - 8, 0, gap, gap);
        }

        Text(Localizer.Get("Height_Open"), openLeft + PlateWidth / 2, 10, centered: true, bold: true);
        Text(Localizer.Get("Height_Closed"), closedLeft + PlateWidth / 2, 10, centered: true, bold: true);
        Lower(openLeft, gapOpen, belowOpen);
        Lower(closedLeft, gapClosed, belowClosed);

        void Name(FixturePlate plate, double z) => Text(Localizer.Get("Plate_" + plate), namesLeft, Y(z + thickness[plate] / 2));
        Name(FixturePlate.BottomProbePlate, -bottomPlate);
        Name(FixturePlate.MovingPlate, gapClosed);

        // ----- Above the board, closed only -----
        if (upperFace is not { } upper)
            return;

        const double rodX = closedLeft + PlateWidth - 32;
        var boardTop = belowClosed + stack.BoardThickness;
        var hasRod = pressureFace is not null && stack.Rods.Count > 0;
        Plate(closedLeft, upper, thickness[stack.UpperPlate], stack.HasTopProbePlate && hasRod ? [rodX] : null);
        Name(stack.UpperPlate, upper);
        Distance(closedLeft - 8, movingTop, upper, upper - movingTop);
        for (var i = 0; i < above.Count; i++)
        {
            var tip = Math.Max(upper - above[i].Type.Height, boardTop);
            context.DrawLine(probePen, new Point(ProbeX(closedLeft, i), Y(upper)), new Point(ProbeX(closedLeft, i), Y(tip)));
        }

        if (pressureFace is not { } pressurePlate)
            return;

        if (stack.HasTopProbePlate)
        {
            Plate(closedLeft, pressurePlate, thickness[FixturePlate.PressurePlate]);
            Name(FixturePlate.PressurePlate, pressurePlate);
            var probePlateTop = upper + thickness[FixturePlate.TopProbePlate];
            Distance(closedLeft - 8, probePlateTop, pressurePlate, pressurePlate - probePlateTop);
        }

        if (hasRod)
        {
            var rodTip = Math.Max(pressurePlate - stack.Rods.Max(r => r.Type.Height), boardTop);
            context.DrawRectangle(partBrush, null, new Rect(new Point(rodX - 4, Y(pressurePlate)), new Point(rodX + 4, Y(rodTip))));
        }
    }
}
