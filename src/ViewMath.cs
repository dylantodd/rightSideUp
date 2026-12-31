using System;
using System.Collections.Generic;

namespace RightSideUp;

internal enum Fit { Page, Width, Custom }

internal static class ViewMath
{
    public const double MinZoom = 0.1;
    public const double MaxZoom = 6;

    public static void Turn(Dictionary<int, int> turns, int page, int delta)
    {
        turns.TryGetValue(page, out int current);
        int result = ((current + delta) % 4 + 4) % 4;
        if (result == 0) turns.Remove(page);
        else turns[page] = result;
    }

    public static double Scale(Fit fit, double custom, double pageWidth, double pageHeight,
        double viewportWidth, double viewportHeight, double barWidth)
    {
        if (fit == Fit.Custom) return Math.Min(MaxZoom, Math.Max(MinZoom, custom));
        var width = Math.Max(1, viewportWidth - 48);
        var height = Math.Max(1, viewportHeight - 48);
        var scale = width / pageWidth;
        if (fit == Fit.Page) scale = Math.Min(scale, height / pageHeight);
        else if (pageHeight * scale > height) scale = Math.Max(1, width - barWidth) / pageWidth;
        return Math.Min(MaxZoom, scale);
    }

    // Cap the decoded bitmap, even for oversized scans and high-DPI monitors.
    public static uint RasterWidth(double w, double h, double target)
    {
        double ceiling = Math.Min(8192 / Math.Max(w, h), Math.Sqrt(8000000 / (w * h)));
        return (uint)Math.Max(1, Math.Floor(w * Math.Min(target, ceiling)));
    }
}
