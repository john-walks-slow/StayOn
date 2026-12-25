using System.Text.Json.Serialization;
using StayOn.Native;

namespace StayOn.Core;

public sealed record HotkeyBinding(uint Modifiers, uint VirtualKey)
{
    public static readonly HotkeyBinding None = new(0, 0);
    public static readonly HotkeyBinding DefaultAwakeToggle = new(Win32.ModWin | Win32.ModAlt, Win32.VkA);
    public static readonly HotkeyBinding DefaultLidToggle = new(Win32.ModWin | Win32.ModAlt, Win32.VkL);
    public static readonly HotkeyBinding DefaultScreenOff = new(Win32.ModWin | Win32.ModAlt, Win32.VkS);

    [JsonIgnore]
    public bool IsEmpty => VirtualKey == 0;

    [JsonIgnore]
    public string DisplayText
    {
        get
        {
            if (IsEmpty)
                return "未设置";

            var parts = new List<string>(5);
            if ((Modifiers & Win32.ModControl) != 0) parts.Add("Ctrl");
            if ((Modifiers & Win32.ModWin) != 0) parts.Add("Win");
            if ((Modifiers & Win32.ModAlt) != 0) parts.Add("Alt");
            if ((Modifiers & Win32.ModShift) != 0) parts.Add("Shift");
            parts.Add(FormatVirtualKey(VirtualKey));
            return string.Join("+", parts);
        }
    }

    public static bool IsModifierKey(uint vk) => vk is
        Win32.VkLWin or Win32.VkRWin or
        Win32.VkLMenu or Win32.VkRMenu or Win32.VkMenu or
        Win32.VkLControl or Win32.VkRControl or Win32.VkControl or
        Win32.VkLShift or Win32.VkRShift or Win32.VkShift;

    public static string FormatVirtualKey(uint vk) => vk switch
    {
        >= 0x41 and <= 0x5A => ((char)vk).ToString(),
        >= 0x30 and <= 0x39 => ((char)vk).ToString(),
        >= 0x70 and <= 0x87 => $"F{vk - 0x6F}",
        >= 0x60 and <= 0x69 => $"Num{vk - 0x60}",
        0x20 => "Space",
        0x09 => "Tab",
        0x0D => "Enter",
        0x21 => "PgUp",
        0x22 => "PgDn",
        0x23 => "End",
        0x24 => "Home",
        0x25 => "Left",
        0x26 => "Up",
        0x27 => "Right",
        0x28 => "Down",
        0x2D => "Ins",
        0x2E => "Del",
        0xBA => ";",
        0xBB => "=",
        0xBC => ",",
        0xBD => "-",
        0xBE => ".",
        0xBF => "/",
        0xC0 => "`",
        0xDB => "[",
        0xDC => "\\",
        0xDD => "]",
        0xDE => "'",
        _ => $"0x{vk:X2}"
    };
}
