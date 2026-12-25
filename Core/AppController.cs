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
    private readonly StatusPopupWindow _statusPopup;
    private Icon? _currentTrayIcon;
    private bool _showingNoticeDialog;
    private bool _isLidClosed;
    private bool _lidClosedSinceEnabled;
    private bool _disposed;

    public AppConfig Config { get; }
    public KeepAwakeService KeepAwake { get; }
    public LidActionService LidAction { get; }
    public ScreenOffService ScreenOff { get; }
    public string? AwakeHotkeyError { get; private set; }
    public string? LidHotkeyError { get; private set; }
    public string? ScreenOffHotkeyError { get; private set; }
    public bool HasCustomHotkeys =>
        Config.AwakeToggleHotkey != HotkeyBinding.DefaultAwakeToggle ||
        Config.LidToggleHotkey != HotkeyBinding.DefaultLidToggle ||
        Config.ScreenOffHotkey != HotkeyBinding.DefaultScreenOff;

    public AppController()
    {
        Config = AppConfig.Load();
        _msgWindow = new SystemMessageWindow();
        KeepAwake = new KeepAwakeService();
        LidAction = new LidActionService();
        ScreenOff = new ScreenOffService(_msgWindow.Handle, Application.Current.Dispatcher);
        _flyout = new FlyoutWindow(this);
        _statusPopup = new StatusPopupWindow();

        _notifyIcon = new NotifyIcon
        {
            Visible = true
        };
        _notifyIcon.MouseUp += OnTrayMouseUp;

        _msgWindow.AwakeToggleHotkeyPressed += () => SetKeepAwake(!KeepAwake.IsEnabled, showPopup: true);
        _msgWindow.LidToggleHotkeyPressed += () => SetLidNoSleep(!LidAction.IsNoSleepApplied, showPopup: true);
        _msgWindow.ScreenOffHotkeyPressed += TriggerScreenOff;
        _msgWindow.LidOrSchemeChanged += () =>
        {
            LidAction.HandleExternalPowerNotification(Config);
            if (!LidAction.IsNoSleepApplied)
                _lidClosedSinceEnabled = false;
        };
        _msgWindow.LidSwitchStateChanged += OnLidSwitchStateChanged;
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
            KeepAwake.Configure(true, Config.Duration, Config.KeepScreenOn, resetTimer: true);

        if (Config.LidNoSleepEnabled)
        {
            var ok = LidAction.EnableNoSleep(Config);
            Config.LidNoSleepEnabled = ok;
            _lidClosedSinceEnabled = ok && _isLidClosed;
        }
        else if (Config.LidOriginalSnapshot is not null)
        {
            // Recover from a prior abnormal exit where snapshot was left behind
            LidAction.RestoreOriginal(Config);
        }
    }

    public void SetKeepAwake(bool enabled, bool showPopup = true)
    {
        Config.KeepAwakeEnabled = enabled;
        KeepAwake.Configure(enabled, Config.Duration, Config.KeepScreenOn, resetTimer: true);
        Config.Save();
        RefreshUI();

        if (showPopup)
        {
            if (enabled)
            {
                var detail = DurationLabel(Config.Duration);
                if (Config.KeepScreenOn)
                    detail += " · 保持亮屏";
                ShowStatusPopup("保持唤醒已开启", detail, isActive: true);
            }
            else
            {
                ShowStatusPopup("保持唤醒已关闭", null, isActive: false);
            }
        }
    }

    public void SetDuration(AwakeDuration duration)
    {
        var wasEnabled = KeepAwake.IsEnabled;
        Config.Duration = duration;
        Config.KeepAwakeEnabled = true;
        KeepAwake.Configure(true, duration, Config.KeepScreenOn, resetTimer: true);
        Config.Save();
        RefreshUI();

        if (!wasEnabled)
        {
            var detail = DurationLabel(duration);
            if (Config.KeepScreenOn)
                detail += " · 保持亮屏";
            ShowStatusPopup("保持唤醒已开启", detail, isActive: true);
        }
    }

    public void SetLidNoSleep(bool enabled, bool showPopup = true, string? customPopupTitle = null, string? customPopupDetail = null)
    {
        if (enabled)
        {
            var ok = LidAction.EnableNoSleep(Config);
            Config.LidNoSleepEnabled = ok;
            _lidClosedSinceEnabled = ok && _isLidClosed;
        }
        else
        {
            Config.LidNoSleepEnabled = false;
            _lidClosedSinceEnabled = false;
            LidAction.RestoreOriginal(Config);
        }

        Config.Save();
        RefreshUI();

        if (showPopup)
        {
            if (enabled)
            {
                if (LidAction.IsNoSleepApplied)
                {
                    var detail = Config.RestoreLidOnOpen ? "开盖后自动还原" : "全部电源方案已生效";
                    ShowStatusPopup(customPopupTitle ?? "合盖不睡眠已开启", customPopupDetail ?? detail, isActive: true);
                }
                else
                {
                    ShowStatusPopup("合盖不睡眠开启失败", "无法写入系统电源方案", isActive: false);
                }
            }
            else
            {
                ShowStatusPopup(customPopupTitle ?? "合盖不睡眠已关闭", customPopupDetail ?? "已还原系统合盖设置", isActive: false);
            }
        }
    }

    public void SetRestoreLidOnOpen(bool restoreOnOpen)
    {
        Config.RestoreLidOnOpen = restoreOnOpen;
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

    public void SetAwakeToggleHotkey(HotkeyBinding binding)
    {
        if (!binding.IsEmpty && (binding == Config.LidToggleHotkey || binding == Config.ScreenOffHotkey))
        {
            ApplyConfiguredHotkeys();
            AwakeHotkeyError = "与其他快捷键重复，未修改。";
            RefreshUI();
            return;
        }

        Config.AwakeToggleHotkey = binding;
        Config.Save();
        ApplyConfiguredHotkeys();
        RefreshUI();
    }

    public void SetLidToggleHotkey(HotkeyBinding binding)
    {
        if (!binding.IsEmpty && (binding == Config.AwakeToggleHotkey || binding == Config.ScreenOffHotkey))
        {
            ApplyConfiguredHotkeys();
            LidHotkeyError = "与其他快捷键重复，未修改。";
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
        if (!binding.IsEmpty && (binding == Config.AwakeToggleHotkey || binding == Config.LidToggleHotkey))
        {
            ApplyConfiguredHotkeys();
            ScreenOffHotkeyError = "与其他快捷键重复，未修改。";
            RefreshUI();
            return;
        }

        Config.ScreenOffHotkey = binding;
        Config.Save();
        ApplyConfiguredHotkeys();
        RefreshUI();
    }

    public void ResetHotkeysToDefault()
    {
        Config.AwakeToggleHotkey = HotkeyBinding.DefaultAwakeToggle;
        Config.LidToggleHotkey = HotkeyBinding.DefaultLidToggle;
        Config.ScreenOffHotkey = HotkeyBinding.DefaultScreenOff;
        Config.Save();
        ApplyConfiguredHotkeys();
        RefreshUI();
    }

    private void ApplyConfiguredHotkeys()
    {
        var (awakeOk, lidOk, screenOffOk) = _msgWindow.ApplyHotkeys(
            Config.AwakeToggleHotkey,
            Config.LidToggleHotkey,
            Config.ScreenOffHotkey);
        AwakeHotkeyError = awakeOk ? null : "快捷键注册失败，可能已被其他程序占用。";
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
        Config.Save();
        RefreshUI();
        ShowStatusPopup("保持唤醒已关闭", "定时已结束", isActive: false);
    }

    private void OnLidSwitchStateChanged(bool isOpen)
    {
        _isLidClosed = !isOpen;
        if (!isOpen)
        {
            if (LidAction.IsNoSleepApplied)
                _lidClosedSinceEnabled = true;
            return;
        }

        if (LidAction.IsNoSleepApplied && Config.RestoreLidOnOpen && _lidClosedSinceEnabled)
        {
            _lidClosedSinceEnabled = false;
            SetLidNoSleep(
                false,
                showPopup: true,
                customPopupTitle: "已开盖，合盖设置已还原",
                customPopupDetail: "合盖不睡眠已自动关闭");
        }
    }

    private void ShowStatusPopup(string title, string? detail, bool isActive)
    {
        if (_disposed || ScreenOff.IsLocked)
            return;

        double? anchorAboveFlyoutTop = _flyout.IsVisible ? _flyout.Top : null;
        _statusPopup.ShowStatus(title, detail, isActive, anchorAboveFlyoutTop);
    }

    private static string DurationLabel(AwakeDuration duration) => duration switch
    {
        AwakeDuration.Hours1 => "1 小时",
        AwakeDuration.Hours6 => "6 小时",
        AwakeDuration.Hours12 => "12 小时",
        _ => "无限期"
    };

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
        var parts = new List<string>(3);
        if (KeepAwake.IsEnabled)
        {
            if (KeepAwake.Remaining is { } rem && rem > TimeSpan.Zero)
            {
                var remStr = rem.TotalHours >= 1
                    ? $"{(int)rem.TotalHours}:{rem.Minutes:D2}"
                    : $"{rem.Minutes:D2}:{rem.Seconds:D2}";
                parts.Add($"保持唤醒 ({remStr})");
            }
            else
            {
                parts.Add("保持唤醒");
            }
        }

        if (LidAction.IsNoSleepApplied)
            parts.Add("合盖不睡眠");

        var text = parts.Count == 0
            ? "StayOn - 已关闭"
            : "StayOn - " + string.Join(" · ", parts);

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

        _statusPopup.Close();
        _flyout.Close();
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _currentTrayIcon?.Dispose();
        _msgWindow.Dispose();
    }
}
