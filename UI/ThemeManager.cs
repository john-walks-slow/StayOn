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

        SetBrush(resources, "SurfaceBrush", light ? "#F3F3F3" : "#1C1C1C");
        SetBrush(resources, "CardBrush", light ? "#FFFFFF" : "#272727");
        SetBrush(resources, "CardBorderBrush", light ? "#E5E5E5" : "#333333");
        SetBrush(resources, "SegmentTrackBrush", light ? "#EFEFEF" : "#1D1D1D");
        SetBrush(resources, "SegmentActiveBrush", light ? "#FFFFFF" : "#353535");
        SetBrush(resources, "KeycapBrush", light ? "#F3F3F3" : "#313131");
        SetBrush(resources, "KeycapHoverBrush", light ? "#EAEAEA" : "#3C3C3C");
        SetBrush(resources, "KeycapBorderBrush", light ? "#DFDFDF" : "#444444");
        SetBrush(resources, "ControlBrush", light ? "#F6F6F6" : "#323232");
        SetBrush(resources, "ControlHoverBrush", light ? "#ECECEC" : "#3C3C3C");
        SetBrush(resources, "ControlPressedBrush", light ? "#E2E2E2" : "#444444");
        SetBrush(resources, "SubtleHoverBrush", light ? "#F0F0F0" : "#323232");
        SetBrush(resources, "BorderBrushToken", light ? "#DCDCDC" : "#3B3B3B");
        SetBrush(resources, "DividerBrush", light ? "#ECECEC" : "#333333");

        SetBrush(resources, "TextPrimaryBrush", light ? "#1A1A1A" : "#F3F3F3");
        SetBrush(resources, "TextSecondaryBrush", light ? "#606060" : "#A6A6A6");
        SetBrush(resources, "TextMutedBrush", light ? "#767676" : "#8E8E8E");

        SetBrush(resources, "AccentBrush", light ? "#0067C0" : "#60CDFF");
        SetBrush(resources, "AccentHoverBrush", light ? "#1975C5" : "#76D5FF");
        SetBrush(resources, "AccentPressedBrush", light ? "#005A9E" : "#4CC2FF");
        SetBrush(resources, "AccentForegroundBrush", light ? "#FFFFFF" : "#0B1924");

        SetBrush(resources, "ToggleOffTrackBrush", light ? "#FFFFFF" : "#272727");
        SetBrush(resources, "ToggleOffBorderBrush", light ? "#868686" : "#9A9A9A");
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
