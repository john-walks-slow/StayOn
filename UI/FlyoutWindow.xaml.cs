using System.Windows;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Awake.Core;
using Awake.Native;
using RadioButton = System.Windows.Controls.RadioButton;

namespace Awake.UI;

public partial class FlyoutWindow : Window
{
    private readonly AppController _controller;
    private bool _isSyncing;
    private long _lastDeactivatedTickMs;

    public FlyoutWindow(AppController controller)
    {
        _controller = controller;
        InitializeComponent();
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
        UpdateLayout();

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
            AwakeToggle.IsChecked = _controller.KeepAwake.IsEnabled;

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
            Dur30m.IsChecked = cfg.Duration == AwakeDuration.Minutes30;
            Dur1h.IsChecked = cfg.Duration == AwakeDuration.Hours1;
            Dur2h.IsChecked = cfg.Duration == AwakeDuration.Hours2;

            LidNoSleepCheck.IsChecked = _controller.LidAction.IsNoSleepApplied;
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

            KeepScreenOnCheck.IsChecked = cfg.KeepScreenOn;
            PreventAutoWakeCheck.IsChecked = cfg.PreventAutoWakeOnScreenOff;
            AutoStartCheck.IsChecked = AutoStartService.IsEnabled();
        }
        finally
        {
            _isSyncing = false;
        }
    }

    private void PositionNearTaskbar()
    {
        // Measure height accurately before placing
        Measure(new System.Windows.Size(Width, double.PositiveInfinity));
        var height = ActualHeight > 0 ? ActualHeight : DesiredSize.Height;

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
        _controller.SetLidNoSleep(LidNoSleepCheck.IsChecked == true);
    }

    private void OnKeepScreenOnClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncing) return;
        _controller.SetKeepScreenOn(KeepScreenOnCheck.IsChecked == true);
    }

    private void OnPreventAutoWakeClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncing) return;
        _controller.SetPreventAutoWake(PreventAutoWakeCheck.IsChecked == true);
    }

    private void OnScreenOffClick(object sender, RoutedEventArgs e)
    {
        Hide();
        _controller.TriggerScreenOff();
    }

    private void OnAutoStartClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncing) return;
        AutoStartService.SetEnabled(AutoStartCheck.IsChecked == true);
    }

    private void OnExitClick(object sender, RoutedEventArgs e)
    {
        Hide();
        _controller.ShutdownApp();
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        _lastDeactivatedTickMs = Environment.TickCount64;
        if (IsVisible)
            Hide();
    }

    private void OnWindowPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Hide();
            e.Handled = true;
        }
    }
}
