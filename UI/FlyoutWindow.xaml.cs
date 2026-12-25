using System.Windows;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using StayOn.Core;
using StayOn.Native;
using RadioButton = System.Windows.Controls.RadioButton;

namespace StayOn.UI;

public partial class FlyoutWindow : Window
{
    private enum HotkeySlot
    {
        None,
        AwakeToggle,
        LidToggle,
        ScreenOff
    }

    private readonly AppController _controller;
    private readonly HotkeyRecorder _hotkeyRecorder;
    private HotkeySlot _recordingSlot = HotkeySlot.None;
    private bool _isSyncing;
    private long _lastDeactivatedTickMs;

    public FlyoutWindow(AppController controller)
    {
        _controller = controller;
        _hotkeyRecorder = new HotkeyRecorder(Dispatcher);
        InitializeComponent();
        Closed += (_, _) => _hotkeyRecorder.Dispose();
        SizeChanged += (_, _) =>
        {
            if (IsVisible)
                PositionNearTaskbar();
        };
        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            ThemeManager.ApplyWindowChrome(hwnd);
        };
    }

    public bool WasJustDeactivated => Environment.TickCount64 - _lastDeactivatedTickMs < 250;

    public void ShowFlyout()
    {
        SyncFromState();

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
            ThemeManager.ApplyWindowChrome(hwnd);

        PositionNearTaskbar();

        Show();
        PositionNearTaskbar();
        hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
        {
            ThemeManager.ApplyWindowChrome(hwnd);
            Win32.SetForegroundWindow(hwnd);
        }
        Activate();
    }

    public void SyncFromState()
    {
        _isSyncing = true;
        try
        {
            var cfg = _controller.Config;
            var awakeOn = _controller.KeepAwake.IsEnabled;
            AwakeToggle.IsChecked = awakeOn;
            DurationBar.Opacity = awakeOn ? 1.0 : 0.55;
            KeepScreenOnRow.Opacity = awakeOn ? 1.0 : 0.6;

            var remaining = _controller.KeepAwake.Remaining;
            if (remaining.HasValue && remaining.Value > TimeSpan.Zero)
            {
                CountdownText.Text = remaining.Value.TotalHours >= 1
                    ? $"{(int)remaining.Value.TotalHours}:{remaining.Value.Minutes:D2}:{remaining.Value.Seconds:D2}"
                    : $"{remaining.Value.Minutes:D2}:{remaining.Value.Seconds:D2}";
                CountdownText.Visibility = Visibility.Visible;
            }
            else
            {
                CountdownText.Visibility = Visibility.Collapsed;
            }

            DurIndefinite.IsChecked = cfg.Duration == AwakeDuration.Indefinite;
            Dur1h.IsChecked = cfg.Duration == AwakeDuration.Hours1;
            Dur6h.IsChecked = cfg.Duration == AwakeDuration.Hours6;
            Dur12h.IsChecked = cfg.Duration == AwakeDuration.Hours12;

            var lidOn = _controller.LidAction.IsNoSleepApplied;
            LidNoSleepToggle.IsChecked = lidOn;
            RestoreLidOnOpenToggle.IsChecked = cfg.RestoreLidOnOpen;
            RestoreLidOnOpenRow.Opacity = lidOn ? 1.0 : 0.6;
            if (_controller.LidAction.WasExternallyModified)
            {
                LidWarningBadge.Visibility = Visibility.Visible;
                LidWarningBadge.ToolTip = _controller.LidAction.ExternalChangeDescription
                    ?? "合盖设置已被外部程序修改，已同步为当前状态。";
            }
            else
            {
                LidWarningBadge.Visibility = Visibility.Collapsed;
            }

            KeepScreenOnToggle.IsChecked = cfg.KeepScreenOn;
            PreventAutoWakeToggle.IsChecked = cfg.PreventAutoWakeOnScreenOff;
            AutoStartToggle.IsChecked = AutoStartService.IsEnabled();

            SyncHotkeyButton(AwakeHotkeyButton, HotkeySlot.AwakeToggle, cfg.AwakeToggleHotkey, _controller.AwakeHotkeyError);
            SyncHotkeyButton(LidHotkeyButton, HotkeySlot.LidToggle, cfg.LidToggleHotkey, _controller.LidHotkeyError);
            SyncHotkeyButton(ScreenOffHotkeyButton, HotkeySlot.ScreenOff, cfg.ScreenOffHotkey, _controller.ScreenOffHotkeyError);
            ResetHotkeysButton.Visibility = _controller.HasCustomHotkeys
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
        finally
        {
            _isSyncing = false;
        }
    }

    private void SyncHotkeyButton(
        System.Windows.Controls.Button button,
        HotkeySlot slot,
        HotkeyBinding binding,
        string? error)
    {
        if (_recordingSlot == slot)
        {
            button.Content = "按下快捷键...";
            button.Tag = "Recording";
            button.ToolTip = "按下组合键保存，Backspace 清除，Esc 取消";
            return;
        }

        button.Content = binding.DisplayText;
        if (!string.IsNullOrEmpty(error))
        {
            button.Tag = "Error";
            button.ToolTip = $"{error} 点击重新设置";
        }
        else
        {
            button.Tag = null;
            button.ToolTip = "点击修改快捷键（录制时按 Backspace 清除）";
        }
    }

    private void ToggleHotkeyRecording(HotkeySlot slot)
    {
        if (_recordingSlot == slot)
        {
            CancelHotkeyRecording();
            return;
        }

        _recordingSlot = slot;
        _controller.SuspendHotkeysForRecording();
        SyncFromState();

        _hotkeyRecorder.Start(
            onCaptured: captured =>
            {
                var target = _recordingSlot;
                _recordingSlot = HotkeySlot.None;

                if (target == HotkeySlot.AwakeToggle)
                    _controller.SetAwakeToggleHotkey(captured);
                else if (target == HotkeySlot.LidToggle)
                    _controller.SetLidToggleHotkey(captured);
                else if (target == HotkeySlot.ScreenOff)
                    _controller.SetScreenOffHotkey(captured);
            },
            onCancelled: CancelHotkeyRecording);
    }

    private void CancelHotkeyRecording()
    {
        if (_recordingSlot == HotkeySlot.None && !_hotkeyRecorder.IsRecording)
            return;

        _recordingSlot = HotkeySlot.None;
        _hotkeyRecorder.Stop();
        _controller.ResumeHotkeysAfterRecording();
        SyncFromState();
    }

    private void PositionNearTaskbar()
    {
        // Never call Window.Measure() manually without Arrange() — read ActualHeight once laid out.
        var height = ActualHeight > 0 ? ActualHeight : 372;

        var screen = Screen.FromPoint(System.Windows.Forms.Control.MousePosition);
        var wa = screen.WorkingArea;

        var dpi = VisualTreeHelper.GetDpi(this);
        var scaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
        var scaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;

        var waLeft = wa.Left / scaleX;
        var waTop = wa.Top / scaleY;
        var waRight = wa.Right / scaleX;
        var waBottom = wa.Bottom / scaleY;

        const double margin = 12;
        Left = Math.Max(waLeft + margin, waRight - Width - margin);
        Top = Math.Max(waTop + margin, waBottom - height - margin);
    }

    private void OnAwakeToggleClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncing) return;
        _controller.SetKeepAwake(AwakeToggle.IsChecked == true);
    }

    private void OnDurationClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncing || sender is not RadioButton rb) return;
        if (int.TryParse(rb.Tag?.ToString(), out var minutes))
            _controller.SetDuration((AwakeDuration)minutes);
    }

    private void OnLidNoSleepClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncing) return;
        _controller.SetLidNoSleep(LidNoSleepToggle.IsChecked == true);
    }

    private void OnRestoreLidOnOpenClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncing) return;
        _controller.SetRestoreLidOnOpen(RestoreLidOnOpenToggle.IsChecked == true);
    }

    private void OnKeepScreenOnClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncing) return;
        _controller.SetKeepScreenOn(KeepScreenOnToggle.IsChecked == true);
    }

    private void OnPreventAutoWakeClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncing) return;
        _controller.SetPreventAutoWake(PreventAutoWakeToggle.IsChecked == true);
    }

    private void OnScreenOffClick(object sender, RoutedEventArgs e)
    {
        CancelHotkeyRecording();
        Hide();
        _controller.TriggerScreenOff();
    }

    private void OnAwakeHotkeyClick(object sender, RoutedEventArgs e)
    {
        ToggleHotkeyRecording(HotkeySlot.AwakeToggle);
    }

    private void OnLidHotkeyClick(object sender, RoutedEventArgs e)
    {
        ToggleHotkeyRecording(HotkeySlot.LidToggle);
    }

    private void OnScreenOffHotkeyClick(object sender, RoutedEventArgs e)
    {
        ToggleHotkeyRecording(HotkeySlot.ScreenOff);
    }

    private void OnResetHotkeysClick(object sender, RoutedEventArgs e)
    {
        _recordingSlot = HotkeySlot.None;
        _hotkeyRecorder.Stop();
        _controller.ResetHotkeysToDefault();
    }

    private void OnAutoStartClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncing) return;
        AutoStartService.SetEnabled(AutoStartToggle.IsChecked == true);
    }

    private void OnExitClick(object sender, RoutedEventArgs e)
    {
        CancelHotkeyRecording();
        Hide();
        _controller.ShutdownApp();
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        CancelHotkeyRecording();
        _lastDeactivatedTickMs = Environment.TickCount64;
        if (IsVisible)
            Hide();
    }

    private void OnWindowPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (_recordingSlot != HotkeySlot.None)
        {
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Escape)
        {
            Hide();
            e.Handled = true;
        }
    }
}
