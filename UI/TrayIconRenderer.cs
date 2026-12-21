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
        var mutedColor = lightTaskbar ? Color.FromArgb(128, 128, 128) : Color.FromArgb(142, 142, 142);
        var accentColor = lightTaskbar ? Color.FromArgb(0, 103, 192) : Color.FromArgb(96, 205, 255);
        var warnColor = lightTaskbar ? Color.FromArgb(202, 118, 0) : Color.FromArgb(252, 225, 0);

        var isActive = awakeEnabled || lidNoSleep;
        var ringColor = isActive ? baseColor : mutedColor;
        var stemColor = hasWarning
            ? warnColor
            : lidNoSleep
                ? accentColor
                : isActive
                    ? baseColor
                    : mutedColor;

        const float stroke = 3.2f;
        const float cx = size / 2f;

        // Open power ring (gap at top for the stem)
        using (var ringPen = new Pen(ringColor, stroke)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        })
        {
            g.DrawArc(ringPen, 5.5f, 7.0f, 21f, 21f, -48f, 276f);
        }

        // Center power stem (no bottom-right status dot)
        using (var stemPen = new Pen(stemColor, stroke)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        })
        {
            g.DrawLine(stemPen, cx, 4.5f, cx, 15.5f);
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
