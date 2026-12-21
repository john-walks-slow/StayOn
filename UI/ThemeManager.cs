using System.Windows;
using System.Windows.Media;
using StayOn.Native;
using Microsoft.Win32;

namespace StayOn.UI;

public static class ThemeManager
{
    public static bool IsAppLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false);
            var val = key?.GetValue("AppsUseLightTheme");
            return val is int i && i == 1;
        }
        catch
        {
            return true;
        }
    }

    public static bool IsSystemLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false);
            var val = key?.GetValue("SystemUsesLightTheme");
            return val is int i && i == 1;
        }
        catch
        {
            return false;
        }
    }

    public static void ApplyTheme(ResourceDictionary resources)
    {
        var light = IsAppLightTheme();

        SetBrush(resources, "SurfaceBrush", light ? "#F9F9F9" : "#242424");
        SetBrush(resources, "SegmentTrackBrush", light ? "#EAEAEA" : "#1B1B1B");
        SetBrush(resources, "SegmentActiveBrush", light ? "#FFFFFF" : "#343434");
        SetBrush(resources, "ControlBrush", light ? "#FFFFFF" : "#2E2E2E");
        SetBrush(resources, "ControlHoverBrush", light ? "#F2F2F2" : "#383838");
        SetBrush(resources, "ControlPressedBrush", light ? "#E6E6E6" : "#404040");
        SetBrush(resources, "SubtleHoverBrush", light ? "#EDEDED" : "#323232");
        SetBrush(resources, "BorderBrushToken", light ? "#E0E0E0" : "#3A3A3A");
        SetBrush(resources, "DividerBrush", light ? "#E5E5E5" : "#343434");

        SetBrush(resources, "TextPrimaryBrush", light ? "#1A1A1A" : "#F3F3F3");
        SetBrush(resources, "TextSecondaryBrush", light ? "#666666" : "#A0A0A0");
        SetBrush(resources, "TextMutedBrush", light ? "#8A8A8A" : "#7C7C7C");

        SetBrush(resources, "AccentBrush", light ? "#0067C0" : "#60CDFF");
        SetBrush(resources, "AccentHoverBrush", light ? "#1975C5" : "#76D5FF");
        SetBrush(resources, "AccentPressedBrush", light ? "#005A9E" : "#4CC2FF");
        SetBrush(resources, "AccentForegroundBrush", light ? "#FFFFFF" : "#0B1924");

        SetBrush(resources, "ToggleOffTrackBrush", light ? "#FFFFFF" : "#242424");
        SetBrush(resources, "ToggleOffBorderBrush", light ? "#868686" : "#9E9E9E");
        SetBrush(resources, "ToggleOffKnobBrush", light ? "#5D5D5D" : "#D2D2D2");
        SetBrush(resources, "ToggleOnKnobBrush", light ? "#FFFFFF" : "#0B1924");

        SetBrush(resources, "CheckboxBorderBrush", light ? "#8A8A8A" : "#9A9A9A");
        SetBrush(resources, "WarningBrush", light ? "#9D5D00" : "#FCE100");
    }

    public static void ApplyWindowChrome(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;

        int dark = IsAppLightTheme() ? 0 : 1;
        Win32.DwmSetWindowAttribute(hwnd, Win32.DwmwaUseImmersiveDarkMode, ref dark, sizeof(int));

        int round = Win32.DwmwcpRound;
        Win32.DwmSetWindowAttribute(hwnd, Win32.DwmwaWindowCornerPreference, ref round, sizeof(int));
    }

    private static void SetBrush(ResourceDictionary resources, string key, string hex)
    {
        var color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        resources[key] = brush;
    }
}
