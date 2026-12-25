using System.IO;
using System.Text.Json;

namespace StayOn.Core;

public enum AwakeDuration
{
    Indefinite = 0,
    Hours1 = 60,
    Hours6 = 360,
    Hours12 = 720
}

public sealed record LidSchemeSnapshot(uint AcValue, uint DcValue);

public sealed class AppConfig
{
    public bool KeepAwakeEnabled { get; set; } = true;
    public AwakeDuration Duration { get; set; } = AwakeDuration.Indefinite;
    public bool LidNoSleepEnabled { get; set; } = false;
    public bool RestoreLidOnOpen { get; set; } = false;
    public bool KeepScreenOn { get; set; } = false;
    public bool PreventAutoWakeOnScreenOff { get; set; } = true;
    public bool ScreenOffLockTipShown { get; set; } = false;
    public HotkeyBinding AwakeToggleHotkey { get; set; } = HotkeyBinding.DefaultAwakeToggle;
    public HotkeyBinding LidToggleHotkey { get; set; } = HotkeyBinding.DefaultLidToggle;
    public HotkeyBinding ScreenOffHotkey { get; set; } = HotkeyBinding.DefaultScreenOff;

    /// <summary>
    /// Persisted snapshot of original AC/DC lid actions before StayOn changed them to 0.
    /// Null when StayOn is not currently holding a lid-action override.
    /// </summary>
    public Dictionary<string, LidSchemeSnapshot>? LidOriginalSnapshot { get; set; }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static string ConfigPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "StayOn",
            "config.json");

    public static AppConfig Load()
    {
        try
        {
            var path = ConfigPath;
            if (File.Exists(path))
            {
                var json = File.ReadAllText(path);
                var cfg = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
                if (cfg is not null)
                {
                    if (!Enum.IsDefined(cfg.Duration))
                        cfg.Duration = AwakeDuration.Indefinite;
                    cfg.AwakeToggleHotkey ??= HotkeyBinding.DefaultAwakeToggle;
                    cfg.LidToggleHotkey ??= HotkeyBinding.DefaultLidToggle;
                    cfg.ScreenOffHotkey ??= HotkeyBinding.DefaultScreenOff;
                    return cfg;
                }
            }
        }
        catch
        {
            // Fall back to defaults if config is corrupted
        }

        return new AppConfig();
    }

    public void Save()
    {
        try
        {
            var path = ConfigPath;
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, JsonOptions));
            File.Move(tmp, path, overwrite: true);
        }
        catch
        {
            // Ignore transient IO failures
        }
    }
}
