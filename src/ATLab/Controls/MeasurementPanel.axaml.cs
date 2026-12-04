using System.Globalization;
using ATLab.Helpers;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace ATLab.Controls;

/// <summary>Bar showing the measured value relative to the lower and upper limit.</summary>
public partial class MeasurementPanel : UserControl
{
    public static readonly StyledProperty<double> LowerLimitProperty =
        AvaloniaProperty.Register<MeasurementPanel, double>(nameof(LowerLimit));

    public static readonly StyledProperty<double> UpperLimitProperty =
        AvaloniaProperty.Register<MeasurementPanel, double>(nameof(UpperLimit));

    public static readonly StyledProperty<string> MeasuredValueProperty =
        AvaloniaProperty.Register<MeasurementPanel, string>(nameof(MeasuredValue));
    
    public static readonly StyledProperty<string> UnitProperty =
        AvaloniaProperty.Register<MeasurementPanel, string>(nameof(Unit));
    
    public static readonly StyledProperty<bool> ValidProperty =
        AvaloniaProperty.Register<MeasurementPanel, bool>(nameof(Valid));
    
    public bool Valid
    {
        get => GetValue(ValidProperty);
        set => SetValue(ValidProperty, value);
    }
    
    public string Unit
    {
        get => GetValue(UnitProperty);
        set => SetValue(UnitProperty, value);
    }

    public double LowerLimit
    {
        get => GetValue(LowerLimitProperty);
        set => SetValue(LowerLimitProperty, value);
    }

    public double UpperLimit
    {
        get => GetValue(UpperLimitProperty);
        set => SetValue(UpperLimitProperty, value);
    }

    public string MeasuredValue
    {
        get => GetValue(MeasuredValueProperty);
        set => SetValue(MeasuredValueProperty, value);
    }

    public MeasurementPanel()
    {
        InitializeComponent();

        ValidProperty.Changed.AddClassHandler<MeasurementPanel>((panel, _) => panel.UpdateVisuals());
        UnitProperty.Changed.AddClassHandler<MeasurementPanel>((panel, _) => panel.UpdateVisuals());
        LowerLimitProperty.Changed.AddClassHandler<MeasurementPanel>((panel, _) => panel.UpdateVisuals());
        UpperLimitProperty.Changed.AddClassHandler<MeasurementPanel>((panel, _) => panel.UpdateVisuals());
        MeasuredValueProperty.Changed.AddClassHandler<MeasurementPanel>((panel, _) => panel.UpdateVisuals());
        
        Root.SizeChanged += (_, __) => UpdateVisuals();
    }

    private void UpdateVisuals()
    {
        if (Bar.Bounds.Width <= 0)
            return;

        var barLeft = Bar.Bounds.X;
        var barWidth = Bar.Bounds.Width;
        var barCenterY = Bar.Bounds.Y + Bar.Bounds.Height / 2;

        const int edgePadding = 180;

        var lowerX = barLeft + edgePadding;
        var upperX = barLeft + barWidth - edgePadding;

        if (!double.TryParse(MeasuredValue, NumberStyles.Any, CultureInfo.CurrentCulture, out var measured))
        {
            // Special results (Overflow, Timeout, NACK) are shown as text; an overflow lies above every limit
            MeasuredText.Text = MeasuredValue ?? string.Empty;
            var isOverflow = MeasuredValue == "Overflow";
            MeasuredMarker.IsVisible = isOverflow;
            if (isOverflow)
            {
                Canvas.SetTop(MeasuredMarker, barCenterY - MeasuredMarker.Height / 2);
                Canvas.SetLeft(MeasuredMarker, barLeft + barWidth - MeasuredMarker.Width / 2);
            }
        }
        else
        {
            MeasuredText.Text = !string.IsNullOrWhiteSpace(Unit)
                ? UnitParser.Format(measured, Unit)
                : measured.ToString("G15", CultureInfo.CurrentCulture);
            
            var measuredX = Scale(measured);
            MeasuredMarker.IsVisible = true;
            Canvas.SetTop(MeasuredMarker, barCenterY - MeasuredMarker.Height / 2);
            Canvas.SetLeft(MeasuredMarker, measuredX - MeasuredMarker.Width / 2);
        }
        
        Canvas.SetTop(LowerRect, barCenterY - LowerRect.Height / 2);
        Canvas.SetTop(UpperRect, barCenterY - UpperRect.Height / 2);
        
        Canvas.SetLeft(LowerRect, lowerX - LowerRect.Width / 2);
        Canvas.SetLeft(UpperRect, upperX - UpperRect.Width / 2);
        
        LowerText.Text = !string.IsNullOrWhiteSpace(Unit)
            ? UnitParser.Format(LowerLimit, Unit)
            : LowerLimit.ToString(CultureInfo.CurrentCulture);
        
        UpperText.Text = !string.IsNullOrWhiteSpace(Unit)
            ? UnitParser.Format(UpperLimit, Unit)
            : UpperLimit.ToString(CultureInfo.CurrentCulture);
        
        MeasuredMarker.Fill = Valid ? new SolidColorBrush(Color.Parse("#FF00C853")) : new SolidColorBrush(Color.Parse("#FFFF1744"));
        MeasuredText.Foreground = Valid ? new SolidColorBrush(Color.Parse("#FF00C853")) : new SolidColorBrush(Color.Parse("#FFFF1744"));
        return;

        double Scale(double v)
        {
            var barRight = barLeft + barWidth;

            var usableLeft  = barLeft + edgePadding;
            var usableRight = barRight - edgePadding;
            var usableWidth = usableRight - usableLeft;
            
            if (UpperLimit.Equals(LowerLimit))
                return barLeft + barWidth / 2;
            
            if (v <= LowerLimit)
                return barLeft;

            if (v >= UpperLimit)
                return barRight;
            
            var t = (v - LowerLimit) / (UpperLimit - LowerLimit);
            return usableLeft + t * usableWidth;
        }

    }

}