using System.Drawing;
using System.Drawing.Drawing2D;
using StayOn.Native;

namespace StayOn.UI;

public static class TrayIconRenderer
{
    public static Icon CreateIcon(bool awakeEnabled, bool lidNoSleep, bool hasWarning)
    {
        var size = Math.Clamp(Win32.GetSystemMetrics(Win32.SmCxSmIcon), 16, 64);
        using var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);

        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.CompositingQuality = CompositingQuality.HighQuality;
        g.Clear(Color.Transparent);

        var s = size / 1024f;
        var anyOn = awakeEnabled || lidNoSleep;
        var lightTaskbar = ThemeManager.IsSystemLightTheme();

        Color bgColor;
        Color borderColor;
        Color ringColor;
        Color stemColor;

        if (anyOn)
        {
            bgColor = Color.FromArgb(0, 103, 192);
            borderColor = lightTaskbar ? Color.FromArgb(20, 0, 0, 0) : Color.FromArgb(36, 255, 255, 255);
            ringColor = awakeEnabled ? Color.White : Color.FromArgb(72, 255, 255, 255);
            stemColor = hasWarning
                ? Color.FromArgb(252, 225, 0)
                : lidNoSleep
                    ? Color.FromArgb(124, 224, 255)
                    : Color.FromArgb(72, 255, 255, 255);
        }
        else
        {
            bgColor = lightTaskbar ? Color.FromArgb(203, 209, 216) : Color.FromArgb(74, 81, 90);
            borderColor = lightTaskbar ? Color.FromArgb(20, 0, 0, 0) : Color.FromArgb(31, 255, 255, 255);
            ringColor = lightTaskbar ? Color.FromArgb(107, 30, 36, 44) : Color.FromArgb(112, 255, 255, 255);
            stemColor = hasWarning
                ? (lightTaskbar ? Color.FromArgb(180, 83, 9) : Color.FromArgb(252, 225, 0))
                : ringColor;
        }

        // Rounded-square badge matching assets/stayon.svg proportions
        var bgRect = new RectangleF(32f * s, 32f * s, 960f * s, 960f * s);
        using (var bgPath = CreateRoundedRect(bgRect, 224f * s))
        {
            using var bgBrush = new SolidBrush(bgColor);
            g.FillPath(bgBrush, bgPath);

            using var borderPen = new Pen(borderColor, Math.Max(0.75f, 24f * s));
            g.DrawPath(borderPen, bgPath);
        }

        var stroke = 116f * s;

        // Open ring = Keep Awake
        using (var ringPen = new Pen(ringColor, stroke)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        })
        {
            g.DrawArc(ringPen, 272f * s, 295f * s, 480f * s, 480f * s, -48.2f, 276.4f);
        }

        // Top stem = Lid No Sleep (amber when externally modified)
        using (var stemPen = new Pen(stemColor, stroke)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        })
        {
            g.DrawLine(stemPen, 512f * s, 226f * s, 512f * s, 514f * s);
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

    private static GraphicsPath CreateRoundedRect(RectangleF rect, float radius)
    {
        var diameter = radius * 2f;
        var path = new GraphicsPath();
        path.AddArc(rect.X, rect.Y, diameter, diameter, 180f, 90f);
        path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270f, 90f);
        path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0f, 90f);
        path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90f, 90f);
        path.CloseFigure();
        return path;
    }
}
