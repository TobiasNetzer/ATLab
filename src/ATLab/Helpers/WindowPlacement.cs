using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;

namespace ATLab.Helpers;

/// <summary>Finds the place for a window that is opened again: on its monitor if that is still there, otherwise on the main one.</summary>
public static class WindowPlacement
{
    /// <summary>Usable area of a monitor in pixels and its scaling.</summary>
    public readonly record struct Monitor(PixelRect Area, double Scaling, bool IsPrimary);

    /// <param name="position">Saved position in pixels.</param>
    /// <param name="size">Saved size in device-independent units.</param>
    /// <param name="monitors">The monitors connected now.</param>
    public static (PixelPoint Position, Size Size) Fit(PixelPoint position, Size size, IReadOnlyList<Monitor> monitors)
    {
        if (monitors.Count == 0)
            return (position, size);

        // The middle of the title bar decides, a window may reach a little into the next monitor
        var match = monitors.Where(m => m.Area.Contains(new PixelPoint(
            position.X + (int)(size.Width * m.Scaling / 2),
            position.Y + (int)(20 * m.Scaling)))).Take(1).ToList();
        var monitor = match.Count > 0 ? match[0] : monitors.OrderByDescending(m => m.IsPrimary).First();

        var area = monitor.Area;
        var fitted = new Size(
            Math.Min(size.Width, area.Width / monitor.Scaling),
            Math.Min(size.Height, area.Height / monitor.Scaling));

        return (new PixelPoint(
            Math.Clamp(position.X, area.X, Math.Max(area.X, area.Right - (int)Math.Ceiling(fitted.Width * monitor.Scaling))),
            Math.Clamp(position.Y, area.Y, Math.Max(area.Y, area.Bottom - (int)Math.Ceiling(fitted.Height * monitor.Scaling)))), fitted);
    }
}
