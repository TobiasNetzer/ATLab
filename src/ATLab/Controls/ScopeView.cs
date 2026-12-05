using System;
using System.Collections.Generic;
using System.Globalization;
using ATLab.Helpers;
using ATLab.Models;
using ATLab.Services;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace ATLab.Controls;

/// <summary>
/// The waveform of a scope step: trace over time and volts with the levels of its measurement and, for an envelope,
/// the tolerance band with the samples outside it. Mouse wheel zooms the time axis around the pointer (Ctrl + wheel
/// the voltage axis), dragging pans, a double-click shows everything again.
/// </summary>
public sealed class ScopeView : Control
{
    public static readonly StyledProperty<ScopeWaveform?> WaveformProperty =
        AvaloniaProperty.Register<ScopeView, ScopeWaveform?>(nameof(Waveform));

    public static readonly StyledProperty<ScopeEvaluation?> EvaluationProperty =
        AvaloniaProperty.Register<ScopeView, ScopeEvaluation?>(nameof(Evaluation));

    /// <summary>Reference waveform of an envelope step, drawn as a thin line (also before the step ran).</summary>
    public static readonly StyledProperty<ScopeWaveform?> ReferenceProperty =
        AvaloniaProperty.Register<ScopeView, ScopeWaveform?>(nameof(Reference));

    /// <summary>The step's scope settings: before a waveform exists, the empty diagram spans the scope screen they set up.</summary>
    public static readonly StyledProperty<ScopeStepConfig?> SettingsProperty =
        AvaloniaProperty.Register<ScopeView, ScopeStepConfig?>(nameof(Settings));

    public static readonly StyledProperty<IBrush?> BackgroundProperty =
        AvaloniaProperty.Register<ScopeView, IBrush?>(nameof(Background));

    /// <summary>Rounded corners of the background, e.g. those of the panel around the view.</summary>
    public static readonly StyledProperty<CornerRadius> CornerRadiusProperty =
        AvaloniaProperty.Register<ScopeView, CornerRadius>(nameof(CornerRadius));

    public static readonly StyledProperty<IBrush> ForegroundProperty =
        AvaloniaProperty.Register<ScopeView, IBrush>(nameof(Foreground), Brushes.Gray);

    public static readonly StyledProperty<IBrush> MutedBrushProperty =
        AvaloniaProperty.Register<ScopeView, IBrush>(nameof(MutedBrush), Brushes.DimGray);

    public static readonly StyledProperty<IBrush> GridBrushProperty =
        AvaloniaProperty.Register<ScopeView, IBrush>(nameof(GridBrush), new SolidColorBrush(Color.FromArgb(40, 128, 128, 128)));

    public static readonly StyledProperty<IBrush> TraceBrushProperty =
        AvaloniaProperty.Register<ScopeView, IBrush>(nameof(TraceBrush), Brushes.Gold);

    public static readonly StyledProperty<IBrush> BandBrushProperty =
        AvaloniaProperty.Register<ScopeView, IBrush>(nameof(BandBrush), new SolidColorBrush(Color.FromArgb(60, 0, 200, 83)));

    public static readonly StyledProperty<IBrush> ErrorBrushProperty =
        AvaloniaProperty.Register<ScopeView, IBrush>(nameof(ErrorBrush), Brushes.Red);

    public static readonly StyledProperty<IBrush> LevelBrushProperty =
        AvaloniaProperty.Register<ScopeView, IBrush>(nameof(LevelBrush), Brushes.SteelBlue);

    static ScopeView()
    {
        AffectsRender<ScopeView>(WaveformProperty, EvaluationProperty, ReferenceProperty, SettingsProperty, BackgroundProperty,
            CornerRadiusProperty, ForegroundProperty, MutedBrushProperty, GridBrushProperty, TraceBrushProperty, BandBrushProperty,
            ErrorBrushProperty, LevelBrushProperty);
        ClipToBoundsProperty.OverrideDefaultValue<ScopeView>(true);
        FocusableProperty.OverrideDefaultValue<ScopeView>(true);
    }

    public ScopeWaveform? Waveform { get => GetValue(WaveformProperty); set => SetValue(WaveformProperty, value); }
    public ScopeEvaluation? Evaluation { get => GetValue(EvaluationProperty); set => SetValue(EvaluationProperty, value); }
    public ScopeWaveform? Reference { get => GetValue(ReferenceProperty); set => SetValue(ReferenceProperty, value); }
    public ScopeStepConfig? Settings { get => GetValue(SettingsProperty); set => SetValue(SettingsProperty, value); }
    public IBrush? Background { get => GetValue(BackgroundProperty); set => SetValue(BackgroundProperty, value); }
    public CornerRadius CornerRadius { get => GetValue(CornerRadiusProperty); set => SetValue(CornerRadiusProperty, value); }
    public IBrush Foreground { get => GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }
    public IBrush MutedBrush { get => GetValue(MutedBrushProperty); set => SetValue(MutedBrushProperty, value); }
    public IBrush GridBrush { get => GetValue(GridBrushProperty); set => SetValue(GridBrushProperty, value); }
    public IBrush TraceBrush { get => GetValue(TraceBrushProperty); set => SetValue(TraceBrushProperty, value); }
    public IBrush BandBrush { get => GetValue(BandBrushProperty); set => SetValue(BandBrushProperty, value); }
    public IBrush ErrorBrush { get => GetValue(ErrorBrushProperty); set => SetValue(ErrorBrushProperty, value); }
    public IBrush LevelBrush { get => GetValue(LevelBrushProperty); set => SetValue(LevelBrushProperty, value); }

    private const double FontSize = 11;
    private const double LeftMargin = 62;
    private const double RightMargin = 14;
    private const double TopMargin = 10;
    private const double BottomMargin = 26;
    private static readonly Typeface Typeface = new(FontFamily.Default);

    // Zoomed ranges, null to show everything
    private (double Min, double Max)? _xView;
    private (double Min, double Max)? _yView;

    // Set by Render, to convert between pixels and values
    private Rect _plot;
    private (double Min, double Max) _x;
    private (double Min, double Max) _y;

    // Panning with the right or middle button
    private Point? _dragStart;
    // Rectangle zoom with the left button, the corner where it started
    private Point? _zoomStart;
    private (double Min, double Max) _dragX;
    private (double Min, double Max) _dragY;
    private Point? _pointer;

    /// <summary>Shows the whole waveform again.</summary>
    public void FitToView()
    {
        _xView = null;
        _yView = null;
        InvalidateVisual();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        // The settings are edited in place: the empty diagram follows them
        if (change.Property == SettingsProperty)
        {
            if (change.OldValue is ScopeStepConfig oldSettings)
                oldSettings.PropertyChanged -= OnSettingsChanged;
            if (change.NewValue is ScopeStepConfig newSettings)
                newSettings.PropertyChanged += OnSettingsChanged;
        }

        // Another waveform with another time base: a zoom of the last one does not fit
        if (change.Property == WaveformProperty &&
            (change.OldValue is not ScopeWaveform old || change.NewValue is not ScopeWaveform now ||
             Math.Abs(old.XStart - now.XStart) > 1e-15 || Math.Abs(old.XEnd - now.XEnd) > 1e-15))
            FitToView();
    }

    private void OnSettingsChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => InvalidateVisual();

    // ----- Rendering -----

    public override void Render(DrawingContext context)
    {
        var bounds = new Rect(Bounds.Size);
        // Background inside the rounded corners, like the board view; transparent keeps the whole view hit-testable
        context.DrawRectangle(Background ?? Brushes.Transparent, null, new RoundedRect(bounds, CornerRadius));

        var waveform = Waveform;
        var reference = Reference;
        var shown = waveform ?? reference;
        if (bounds.Width < LeftMargin + RightMargin + 20 || bounds.Height < TopMargin + BottomMargin + 20)
        {
            _plot = default;
            return;
        }

        var plot = new Rect(LeftMargin, TopMargin, bounds.Width - LeftMargin - RightMargin, bounds.Height - TopMargin - BottomMargin);
        if (shown == null)
        {
            // Nothing captured yet: the empty diagram; no plot area afterwards, so zoom and pan do nothing
            DrawEmptyDiagram(context, plot);
            _plot = default;
            return;
        }

        _plot = plot;
        var evaluation = waveform != null ? Evaluation : null;

        var fullX = (Min: shown.XStart, Max: shown.XEnd);
        if (waveform != null && reference != null)
            fullX = (Math.Min(fullX.Min, reference.XStart), Math.Max(fullX.Max, reference.XEnd));
        _x = _xView ?? fullX;
        if (!(_x.Max > _x.Min))
            _x = (_x.Min - 1e-6, _x.Max + 1e-6);

        _y = _yView ?? FitY(waveform, reference, evaluation);

        DrawGrid(context);

        using (context.PushClip(_plot))
        {
            if (evaluation?.BandLower is { } lower && evaluation.BandUpper is { } upper && waveform != null)
                DrawBand(context, waveform, lower, upper);

            if (reference != null)
                DrawTrace(context, reference, new Pen(MutedBrush, 1, new DashStyle([4, 3], 0)));

            if (waveform != null)
                DrawTrace(context, waveform, new Pen(TraceBrush, 1.4));

            if (evaluation?.Outside is { } outside && waveform != null)
                DrawOutside(context, waveform, outside);

            if (evaluation != null)
                DrawLevels(context, evaluation.Levels);

            // The trigger point, time zero
            if (0 >= _x.Min && 0 <= _x.Max)
            {
                var x0 = PixelX(0);
                context.DrawLine(new Pen(MutedBrush, 1, new DashStyle([2, 3], 0)), new Point(x0, _plot.Top), new Point(x0, _plot.Bottom));
            }
        }

        context.DrawRectangle(new Pen(GridBrush, 1), _plot);
        DrawZoomSelection(context);
        DrawPointerReadout(context, waveform ?? reference);
    }

    private (double Min, double Max) FitY(ScopeWaveform? waveform, ScopeWaveform? reference, ScopeEvaluation? evaluation)
    {
        var min = double.MaxValue;
        var max = double.MinValue;

        void Include(float[]? values)
        {
            if (values == null)
                return;
            foreach (var v in values)
            {
                if (float.IsNaN(v))
                    continue;
                if (v < min) min = v;
                if (v > max) max = v;
            }
        }

        Include(waveform?.Values);
        Include(reference?.Values);
        Include(evaluation?.BandLower);
        Include(evaluation?.BandUpper);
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

    private double PixelX(double time) => _plot.Left + (time - _x.Min) / (_x.Max - _x.Min) * _plot.Width;
    private double PixelY(double volts) => _plot.Bottom - (volts - _y.Min) / (_y.Max - _y.Min) * _plot.Height;
    private double TimeAt(double px) => _x.Min + (px - _plot.Left) / _plot.Width * (_x.Max - _x.Min);
    private double VoltsAt(double py) => _y.Min + (_plot.Bottom - py) / _plot.Height * (_y.Max - _y.Min);

    private void DrawGrid(DrawingContext context)
    {
        var gridPen = new Pen(GridBrush, 1);

        foreach (var t in Ticks(_x.Min, _x.Max, Math.Max(2, (int)(_plot.Width / 90))))
        {
            var x = PixelX(t);
            context.DrawLine(gridPen, new Point(x, _plot.Top), new Point(x, _plot.Bottom));
            var label = Text(UnitParser.Format(t, "s", 3), MutedBrush);
            context.DrawText(label, new Point(x - label.Width / 2, _plot.Bottom + 5));
        }

        foreach (var v in Ticks(_y.Min, _y.Max, Math.Max(2, (int)(_plot.Height / 40))))
        {
            var y = PixelY(v);
            context.DrawLine(gridPen, new Point(_plot.Left, y), new Point(_plot.Right, y));
            var label = Text(UnitParser.Format(v, "V", 3), MutedBrush);
            context.DrawText(label, new Point(_plot.Left - label.Width - 6, y - label.Height / 2));
        }
    }

    /// <summary>
    /// The diagram before a waveform exists: the screen the step's settings set up, 10 divisions of time around the
    /// horizontal position and 8 divisions of volts around the offset, with the axes of a captured waveform. Without
    /// usable settings a 10 × 8 division grid without labels.
    /// </summary>
    private void DrawEmptyDiagram(DrawingContext context, Rect plot)
    {
        _plot = plot;
        if (Settings is { TimeScale: > 0, VerticalScale: > 0 } settings &&
            double.IsFinite(settings.TimePosition) && double.IsFinite(settings.VerticalOffset))
        {
            _x = (settings.TimePosition - 5 * settings.TimeScale, settings.TimePosition + 5 * settings.TimeScale);
            _y = (settings.VerticalOffset - 4 * settings.VerticalScale, settings.VerticalOffset + 4 * settings.VerticalScale);
            DrawGrid(context);

            // The trigger point, time zero
            if (0 >= _x.Min && 0 <= _x.Max)
            {
                var x0 = PixelX(0);
                context.DrawLine(new Pen(MutedBrush, 1, new DashStyle([2, 3], 0)), new Point(x0, plot.Top), new Point(x0, plot.Bottom));
            }

            context.DrawRectangle(new Pen(GridBrush, 1), plot);
            return;
        }

        var gridPen = new Pen(GridBrush, 1);
        for (var i = 1; i < 10; i++)
        {
            var x = plot.Left + plot.Width * i / 10;
            context.DrawLine(gridPen, new Point(x, plot.Top), new Point(x, plot.Bottom));
        }
        for (var i = 1; i < 8; i++)
        {
            var y = plot.Top + plot.Height * i / 8;
            context.DrawLine(gridPen, new Point(plot.Left, y), new Point(plot.Right, y));
        }
        context.DrawRectangle(gridPen, plot);
    }

    /// <summary>
    /// Draws the samples in the visible range. With more than two samples per pixel each pixel column shows the
    /// range of its samples, so short spikes stay visible.
    /// </summary>
    private void DrawTrace(DrawingContext context, ScopeWaveform waveform, Pen pen)
    {
        var (first, last) = VisibleRange(waveform);
        if (last <= first)
            return;

        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            var samplesPerPixel = (last - first) / Math.Max(1, _plot.Width);
            if (samplesPerPixel <= 2)
            {
                g.BeginFigure(new Point(PixelX(waveform.TimeAt(first)), PixelY(waveform.Values[first])), false);
                for (var i = first + 1; i <= last; i++)
                    g.LineTo(new Point(PixelX(waveform.TimeAt(i)), PixelY(waveform.Values[i])));
                g.EndFigure(false);
            }
            else
            {
                var started = false;
                foreach (var (x, lo, hi) in Columns(waveform.Values, waveform, first, last))
                {
                    var top = new Point(x, PixelY(hi));
                    var bottom = new Point(x, PixelY(lo));
                    if (!started)
                    {
                        g.BeginFigure(bottom, false);
                        started = true;
                    }
                    else
                    {
                        g.LineTo(bottom);
                    }
                    g.LineTo(top);
                }
                if (started)
                    g.EndFigure(false);
            }
        }

        context.DrawGeometry(null, pen, geometry);
    }

    private void DrawBand(DrawingContext context, ScopeWaveform waveform, float[] lower, float[] upper)
    {
        var (first, last) = VisibleRange(waveform);
        var step = Math.Max(1, (int)((last - first) / Math.Max(1, _plot.Width * 2)));

        // One polygon per stretch the reference waveform covers
        var top = new List<Point>();
        var bottom = new List<Point>();

        void Flush()
        {
            if (top.Count >= 2)
            {
                var geometry = new StreamGeometry();
                using (var g = geometry.Open())
                {
                    g.BeginFigure(top[0], true);
                    for (var k = 1; k < top.Count; k++) g.LineTo(top[k]);
                    for (var k = bottom.Count - 1; k >= 0; k--) g.LineTo(bottom[k]);
                    g.EndFigure(true);
                }
                context.DrawGeometry(BandBrush, null, geometry);
            }
            top.Clear();
            bottom.Clear();
        }

        for (var i = first; i <= last; i += step)
        {
            // The widest band within the step, so the band is not drawn narrower than it is
            var hi = float.MinValue;
            var lo = float.MaxValue;
            var gap = false;
            for (var k = i; k < Math.Min(i + step, last + 1); k++)
            {
                if (float.IsNaN(upper[k]) || float.IsNaN(lower[k]))
                {
                    gap = true;
                    break;
                }
                hi = Math.Max(hi, upper[k]);
                lo = Math.Min(lo, lower[k]);
            }

            if (gap)
            {
                Flush();
                continue;
            }

            var x = PixelX(waveform.TimeAt(i));
            top.Add(new Point(x, PixelY(hi)));
            bottom.Add(new Point(x, PixelY(lo)));
        }

        Flush();
    }

    private void DrawOutside(DrawingContext context, ScopeWaveform waveform, bool[] outside)
    {
        var (first, last) = VisibleRange(waveform);
        var pen = new Pen(ErrorBrush, 2);
        var samplesPerPixel = Math.Max(1, (int)Math.Ceiling((last - first + 1) / Math.Max(1, _plot.Width)));

        for (var i = first; i <= last; i += samplesPerPixel)
        {
            var lo = float.MaxValue;
            var hi = float.MinValue;
            for (var k = i; k < Math.Min(i + samplesPerPixel, last + 1); k++)
            {
                if (!outside[k])
                    continue;
                lo = Math.Min(lo, waveform.Values[k]);
                hi = Math.Max(hi, waveform.Values[k]);
            }

            if (lo > hi)
                continue;

            var x = PixelX(waveform.TimeAt(i));
            context.DrawLine(pen, new Point(x, PixelY(hi) - 1.5), new Point(x, PixelY(lo) + 1.5));
        }
    }

    private void DrawLevels(DrawingContext context, IReadOnlyList<ScopeLevel> levels)
    {
        var pen = new Pen(LevelBrush, 1, new DashStyle([6, 4], 0));
        foreach (var level in levels)
        {
            var y = PixelY(level.Value);
            context.DrawLine(pen, new Point(_plot.Left, y), new Point(_plot.Right, y));
            var label = Text($"{level.Label} {UnitParser.Format(level.Value, "V", 4)}", LevelBrush);
            context.DrawText(label, new Point(_plot.Right - label.Width - 4, y - label.Height - 1));
        }
    }

    private void DrawPointerReadout(DrawingContext context, ScopeWaveform? waveform)
    {
        if (_pointer is not { } p || !_plot.Contains(p) || waveform == null || _dragStart != null)
            return;

        var time = TimeAt(p.X);
        var value = waveform.ValueAt(time);
        context.DrawLine(new Pen(MutedBrush, 1), new Point(p.X, _plot.Top), new Point(p.X, _plot.Bottom));

        var text = double.IsNaN(value)
            ? UnitParser.Format(time, "s", 4)
            : $"{UnitParser.Format(time, "s", 4)}   {UnitParser.Format(value, "V", 4)}";
        var label = Text(text, Foreground);
        var x = Math.Min(p.X + 8, _plot.Right - label.Width - 4);
        context.DrawText(label, new Point(x, _plot.Top + 4));
    }

    private (int First, int Last) VisibleRange(ScopeWaveform waveform)
    {
        var first = (int)Math.Floor((_x.Min - waveform.XStart) / waveform.XIncrement) - 1;
        var last = (int)Math.Ceiling((_x.Max - waveform.XStart) / waveform.XIncrement) + 1;
        return (Math.Clamp(first, 0, waveform.Count - 1), Math.Clamp(last, 0, waveform.Count - 1));
    }

    /// <summary>Minimum and maximum of the samples of each pixel column.</summary>
    private IEnumerable<(double X, float Low, float High)> Columns(float[] values, ScopeWaveform waveform, int first, int last)
    {
        var column = -1;
        var lo = float.MaxValue;
        var hi = float.MinValue;
        var x = 0.0;

        for (var i = first; i <= last; i++)
        {
            var px = PixelX(waveform.TimeAt(i));
            var c = (int)Math.Floor(px);
            if (c != column && column >= 0)
            {
                yield return (x, lo, hi);
                lo = float.MaxValue;
                hi = float.MinValue;
            }

            column = c;
            x = c + 0.5;
            lo = Math.Min(lo, values[i]);
            hi = Math.Max(hi, values[i]);
        }

        if (column >= 0)
            yield return (x, lo, hi);
    }

    /// <summary>Round tick values (1, 2, 5 steps) covering the range.</summary>
    public static IEnumerable<double> Ticks(double min, double max, int count)
    {
        var span = max - min;
        if (!(span > 0) || count < 1)
            yield break;

        var raw = span / count;
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        var normalized = raw / magnitude;
        var step = (normalized < 1.5 ? 1 : normalized < 3 ? 2 : normalized < 7 ? 5 : 10) * magnitude;

        for (var v = Math.Ceiling(min / step) * step; v <= max + step * 1e-9; v += step)
            yield return Math.Abs(v) < step * 1e-9 ? 0 : v;
    }

    private static FormattedText Text(string text, IBrush brush) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface, FontSize, brush);

    // ----- Zoom and pan -----
    // Left drag zooms to the rectangle (like the Analyzer charts), right or middle drag pans, the wheel zooms the time
    // axis around the pointer (Ctrl + wheel the voltage axis), a double-click shows everything again.

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var point = e.GetCurrentPoint(this);
        if (!_plot.Contains(point.Position))
            return;

        if (point.Properties.IsLeftButtonPressed)
        {
            if (e.ClickCount == 2)
            {
                FitToView();
                return;
            }

            _zoomStart = point.Position;
        }
        else if (point.Properties.IsRightButtonPressed || point.Properties.IsMiddleButtonPressed)
        {
            _dragStart = point.Position;
            _dragX = _x;
            _dragY = _y;
        }
        else
            return;

        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        _pointer = e.GetPosition(this);

        if (_dragStart is { } start)
        {
            var dx = (_pointer.Value.X - start.X) / _plot.Width * (_dragX.Max - _dragX.Min);
            var dy = (_pointer.Value.Y - start.Y) / _plot.Height * (_dragY.Max - _dragY.Min);
            _xView = (_dragX.Min - dx, _dragX.Max - dx);
            _yView = (_dragY.Min + dy, _dragY.Max + dy);
        }

        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_zoomStart is { } start)
        {
            var end = ClampToPlot(e.GetPosition(this));

            // A click without dragging does not zoom; a flat or narrow rectangle zooms only the axis it spans
            if (Math.Abs(end.X - start.X) >= 6)
                _xView = (TimeAt(Math.Min(start.X, end.X)), TimeAt(Math.Max(start.X, end.X)));
            if (Math.Abs(end.Y - start.Y) >= 6)
                _yView = (VoltsAt(Math.Max(start.Y, end.Y)), VoltsAt(Math.Min(start.Y, end.Y)));
        }

        _zoomStart = null;
        _dragStart = null;
        e.Pointer.Capture(null);
        InvalidateVisual();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _zoomStart = null;
        _dragStart = null;
        InvalidateVisual();
    }

    private Point ClampToPlot(Point p) =>
        new(Math.Clamp(p.X, _plot.Left, _plot.Right), Math.Clamp(p.Y, _plot.Top, _plot.Bottom));

    /// <summary>The rectangle being dragged for a zoom.</summary>
    private void DrawZoomSelection(DrawingContext context)
    {
        if (_zoomStart is not { } start || _pointer is not { } current)
            return;

        var rect = new Rect(start, ClampToPlot(current)).Normalize();
        var fill = LevelBrush is ISolidColorBrush solid
            ? new SolidColorBrush(solid.Color, 0.15)
            : (IBrush)new SolidColorBrush(Color.FromArgb(38, 70, 130, 180));
        context.DrawRectangle(fill, new Pen(LevelBrush, 1), rect);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _pointer = null;
        InvalidateVisual();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        var p = e.GetPosition(this);
        if (!_plot.Contains(p) || e.Delta.Y == 0)
            return;

        var factor = e.Delta.Y > 0 ? 0.8 : 1.25;
        if ((e.KeyModifiers & KeyModifiers.Control) != 0)
        {
            var v = VoltsAt(p.Y);
            _yView = (v - (v - _y.Min) * factor, v + (_y.Max - v) * factor);
        }
        else
        {
            var t = TimeAt(p.X);
            _xView = (t - (t - _x.Min) * factor, t + (_x.Max - t) * factor);
        }

        e.Handled = true;
        InvalidateVisual();
    }
}
