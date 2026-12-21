using System.Drawing;
using System.Drawing.Drawing2D;
using StayOn.Native;

namespace StayOn.UI;

public static class TrayIconRenderer
{
    public static Icon CreateIcon(bool awakeEnabled, bool lidNoSleep, bool hasWarning)
    {
        const int size = 32;
        using var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.Clear(Color.Transparent);

        var lightTaskbar = ThemeManager.IsSystemLightTheme();
        var baseColor = lightTaskbar ? Color.FromArgb(24, 24, 24) : Color.FromArgb(245, 245, 245);
        var mutedColor = lightTaskbar ? Color.FromArgb(120, 120, 120) : Color.FromArgb(145, 145, 145);
        var accentColor = lightTaskbar ? Color.FromArgb(0, 103, 192) : Color.FromArgb(96, 205, 255);
        var warnColor = lightTaskbar ? Color.FromArgb(202, 118, 0) : Color.FromArgb(252, 225, 0);

        if (!awakeEnabled)
        {
            // Minimal hollow circle (resting / system default)
            using var pen = new Pen(mutedColor, 2.6f);
            g.DrawEllipse(pen, 6f, 6f, 20f, 20f);
        }
        else
        {
            // Crisp sun/awake ring with solid core
            using var ringPen = new Pen(baseColor, 2.6f);
            g.DrawEllipse(ringPen, 5.5f, 5.5f, 21f, 21f);

            using var coreBrush = new SolidBrush(lidNoSleep ? accentColor : baseColor);
            g.FillEllipse(coreBrush, 11f, 11f, 10f, 10f);
        }

        // Subtle status dot at bottom-right when lid-no-sleep is active or warning present
        if (hasWarning)
        {
            using var dotBrush = new SolidBrush(warnColor);
            g.FillEllipse(dotBrush, 21f, 21f, 9f, 9f);
        }
        else if (lidNoSleep)
        {
            using var dotBrush = new SolidBrush(accentColor);
            g.FillEllipse(dotBrush, 22f, 22f, 8f, 8f);
        }

        var hIcon = bmp.GetHicon();
        try
        {
            return (Icon)Icon.FromHandle(hIcon).Clone();
        }
        finally
        {
            Win32.DestroyIcon(hIcon);
        }
    }
}
