using System.Drawing;
using System.Windows;
using System.Windows.Forms;
using StayOn.UI;
using Microsoft.Win32;
using Application = System.Windows.Application;

namespace StayOn.Core;

public sealed class AppController : IDisposable
{
    private readonly SystemMessageWindow _msgWindow;
    private readonly NotifyIcon _notifyIcon;
    private readonly FlyoutWindow _flyout;
    private Icon? _currentTrayIcon;
    private bool _showingNoticeDialog;
    private bool _disposed;

    public AppConfig Config { get; }
    public KeepAwakeService KeepAwake { get; }
    public LidActionService LidAction { get; }
    public ScreenOffService ScreenOff { get; }
    public string? LidHotkeyError { get; private set; }
    public string? ScreenOffHotkeyError { get; private set; }

    public AppController()
    {
        Config = AppConfig.Load();
        _msgWindow = new SystemMessageWindow();
        KeepAwake = new KeepAwakeService();
        LidAction = new LidActionService();
        ScreenOff = new ScreenOffService(_msgWindow.Handle, Application.Current.Dispatcher);
        _flyout = new FlyoutWindow(this);

        _notifyIcon = new NotifyIcon
        {
            Visible = true
        };
        _notifyIcon.MouseUp += OnTrayMouseUp;

        _msgWindow.LidToggleHotkeyPressed += () => SetLidNoSleep(!LidAction.IsNoSleepApplied);
        _msgWindow.ScreenOffHotkeyPressed += TriggerScreenOff;
        _msgWindow.LidOrSchemeChanged += () => LidAction.HandleExternalPowerNotification(Config);
        _msgWindow.ConsoleDisplayStateChanged += state => ScreenOff.NotifyDisplayStateChanged(state);

        KeepAwake.StateChanged += RefreshUI;
        KeepAwake.Expired += OnKeepAwakeExpired;
        LidAction.StateChanged += RefreshUI;

        SystemEvents.UserPreferenceChanged += OnSystemThemeChanged;

        ApplyConfiguredHotkeys();
        ApplyInitialState();
        RefreshUI();
    }

    public void ShowFlyout()
    {
        _flyout.ShowFlyout();
    }

    private void ApplyInitialState()
    {
        if (Config.KeepAwakeEnabled)
        {
            KeepAwake.Configure(true, Config.Duration, Config.KeepScreenOn, resetTimer: true);
            if (Config.LidNoSleepEnabled)
            {
                LidAction.EnableNoSleep(Config);
            }
            else if (Config.LidOriginalSnapshot is not null)
            {
                LidAction.RestoreOriginal(Config);
            }
        }
        else if (Config.LidOriginalSnapshot is not null)
        {
            // Recover from a prior abnormal exit where snapshot was left behind
            LidAction.RestoreOriginal(Config);
        }
    }

    public void SetKeepAwake(bool enabled)
    {
        Config.KeepAwakeEnabled = enabled;
        KeepAwake.Configure(enabled, Config.Duration, Config.KeepScreenOn, resetTimer: true);

        if (!enabled && LidAction.IsNoSleepApplied)
        {
            LidAction.RestoreOriginal(Config);
            Config.LidNoSleepEnabled = false;
        }

        Config.Save();
        RefreshUI();
    }

    public void SetDuration(AwakeDuration duration)
    {
        Config.Duration = duration;
        Config.KeepAwakeEnabled = true;
        KeepAwake.Configure(true, duration, Config.KeepScreenOn, resetTimer: true);
        Config.Save();
        RefreshUI();
    }

    public void SetLidNoSleep(bool enabled)
    {
        if (enabled)
        {
            if (!KeepAwake.IsEnabled)
            {
                Config.KeepAwakeEnabled = true;
                KeepAwake.Configure(true, Config.Duration, Config.KeepScreenOn, resetTimer: true);
            }

            var ok = LidAction.EnableNoSleep(Config);
            Config.LidNoSleepEnabled = ok;
        }
        else
        {
            Config.LidNoSleepEnabled = false;
            LidAction.RestoreOriginal(Config);
        }

        Config.Save();
        RefreshUI();
    }

    public void SetKeepScreenOn(bool keepScreenOn)
    {
        Config.KeepScreenOn = keepScreenOn;
        if (KeepAwake.IsEnabled)
            KeepAwake.Configure(true, Config.Duration, keepScreenOn, resetTimer: false);

        Config.Save();
        RefreshUI();
    }

    public void SetPreventAutoWake(bool preventAutoWake)
    {
        Config.PreventAutoWakeOnScreenOff = preventAutoWake;
        Config.Save();
        RefreshUI();
    }

    public void SuspendHotkeysForRecording()
    {
        _msgWindow.SuspendHotkeys();
    }

    public void ResumeHotkeysAfterRecording()
    {
        ApplyConfiguredHotkeys();
        RefreshUI();
    }

    public void SetLidToggleHotkey(HotkeyBinding binding)
    {
        if (!binding.IsEmpty && binding == Config.ScreenOffHotkey)
        {
            ApplyConfiguredHotkeys();
            LidHotkeyError = "与熄屏快捷键重复，未修改。";
            RefreshUI();
            return;
        }

        Config.LidToggleHotkey = binding;
        Config.Save();
        ApplyConfiguredHotkeys();
        RefreshUI();
    }

    public void SetScreenOffHotkey(HotkeyBinding binding)
    {
        if (!binding.IsEmpty && binding == Config.LidToggleHotkey)
        {
            ApplyConfiguredHotkeys();
            ScreenOffHotkeyError = "与合盖不睡眠快捷键重复，未修改。";
            RefreshUI();
            return;
        }

        Config.ScreenOffHotkey = binding;
        Config.Save();
        ApplyConfiguredHotkeys();
        RefreshUI();
    }

    private void ApplyConfiguredHotkeys()
    {
        var (lidOk, screenOffOk) = _msgWindow.ApplyHotkeys(Config.LidToggleHotkey, Config.ScreenOffHotkey);
        LidHotkeyError = lidOk ? null : "快捷键注册失败，可能已被其他程序占用。";
        ScreenOffHotkeyError = screenOffOk ? null : "快捷键注册失败，可能已被其他程序占用。";
    }

    public void TriggerScreenOff()
    {
        if (ScreenOff.IsLocked)
        {
            ScreenOff.ExitLockMode();
            return;
        }

        if (_flyout.IsVisible)
            _flyout.Hide();

        if (!Config.PreventAutoWakeOnScreenOff)
        {
            ScreenOff.TurnOffNormal();
            return;
        }

        if (!Config.ScreenOffLockTipShown)
        {
            if (_showingNoticeDialog)
                return;

            _showingNoticeDialog = true;
            try
            {
                var dialog = new ScreenOffNoticeDialog(Config.ScreenOffHotkey);
                var confirmed = dialog.ShowDialog() == true;
                if (!confirmed)
                    return;

                Config.ScreenOffLockTipShown = true;
                Config.Save();
            }
            finally
            {
                _showingNoticeDialog = false;
            }
        }

        ScreenOff.EnterLockMode(Config.ScreenOffHotkey);
    }

    public void ShutdownApp()
    {
        Dispose();
        Application.Current.Shutdown();
    }

    private void OnKeepAwakeExpired()
    {
        Config.KeepAwakeEnabled = false;
        if (LidAction.IsNoSleepApplied)
        {
            LidAction.RestoreOriginal(Config);
            Config.LidNoSleepEnabled = false;
        }

        Config.Save();
        RefreshUI();
    }

    private void OnTrayMouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button is not (MouseButtons.Left or MouseButtons.Right))
            return;

        if (_flyout.IsVisible)
        {
            _flyout.Hide();
            return;
        }

        if (_flyout.WasJustDeactivated)
            return;

        _flyout.ShowFlyout();
    }

    private void OnSystemThemeChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is not (UserPreferenceCategory.General or UserPreferenceCategory.Color))
            return;

        Application.Current.Dispatcher.BeginInvoke(() =>
        {
            ThemeManager.ApplyTheme(Application.Current.Resources);
            RefreshTrayIcon();
        });
    }

    private void RefreshUI()
    {
        if (_disposed) return;

        RefreshTrayIcon();
        RefreshTrayTooltip();

        if (_flyout.IsVisible)
            _flyout.SyncFromState();
    }

    private void RefreshTrayIcon()
    {
        var nextIcon = TrayIconRenderer.CreateIcon(
            KeepAwake.IsEnabled,
            LidAction.IsNoSleepApplied,
            LidAction.WasExternallyModified);

        var prev = _currentTrayIcon;
        _currentTrayIcon = nextIcon;
        _notifyIcon.Icon = nextIcon;
        prev?.Dispose();
    }

    private void RefreshTrayTooltip()
    {
        string text;
        if (!KeepAwake.IsEnabled)
        {
            text = "StayOn - 已关闭";
        }
        else
        {
            var parts = new List<string> { "保持唤醒" };
            if (LidAction.IsNoSleepApplied)
                parts.Add("合盖不睡眠");
            if (KeepAwake.Remaining is { } rem && rem > TimeSpan.Zero)
            {
                var remStr = rem.TotalHours >= 1
                    ? $"{(int)rem.TotalHours}:{rem.Minutes:D2}"
                    : $"{rem.Minutes:D2}:{rem.Seconds:D2}";
                parts.Add($"剩余 {remStr}");
            }
            text = "StayOn - " + string.Join(" · ", parts);
        }

        // WinForms NotifyIcon.Text limit is 63 chars
        _notifyIcon.Text = text.Length <= 63 ? text : text[..63];
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        SystemEvents.UserPreferenceChanged -= OnSystemThemeChanged;

        ScreenOff.Dispose();
        KeepAwake.Dispose();

        // Restore original system lid settings cleanly on exit
        if (LidAction.IsNoSleepApplied || Config.LidOriginalSnapshot is not null)
        {
            LidAction.RestoreOriginal(Config);
        }

        _flyout.Close();
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _currentTrayIcon?.Dispose();
        _msgWindow.Dispose();
    }
}
