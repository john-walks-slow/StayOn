using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using StayOn.Native;

namespace StayOn.UI;

/// <summary>
/// Non-activating, click-through Win11 HUD popup shown when toggling Keep Awake or Lid No-Sleep.
/// </summary>
public partial class StatusPopupWindow : Window
{
    private readonly DispatcherTimer _hideTimer;
    private double? _anchorAboveFlyoutTop;

    public StatusPopupWindow()
    {
        InitializeComponent();

        _hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1800) };
        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            Hide();
        };

        SizeChanged += (_, _) =>
        {
            if (IsVisible)
                PositionPopup();
        };

        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                var ex = Win32.GetWindowLong(hwnd, Win32.GwlExStyle);
                Win32.SetWindowLong(
                    hwnd,
                    Win32.GwlExStyle,
                    ex | Win32.WsExNoActivate | Win32.WsExToolWindow | Win32.WsExTransparent);
                ThemeManager.ApplyWindowChrome(hwnd);
            }
        };
    }

    public void ShowStatus(string title, string? detail, bool isActive, double? anchorAboveFlyoutTop = null)
    {
        _anchorAboveFlyoutTop = anchorAboveFlyoutTop;
        TitleText.Text = title;

        if (!string.IsNullOrWhiteSpace(detail))
        {
            DetailText.Text = detail;
            DetailText.Visibility = Visibility.Visible;
        }
        else
        {
            DetailText.Visibility = Visibility.Collapsed;
        }

        StatusDot.SetResourceReference(
            System.Windows.Shapes.Shape.FillProperty,
            isActive ? "AccentBrush" : "TextMutedBrush");

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
            ThemeManager.ApplyWindowChrome(hwnd);

        PositionPopup();
        if (!IsVisible)
            Show();
        PositionPopup();

        _hideTimer.Stop();
        _hideTimer.Start();
    }

    private void PositionPopup()
    {
        var screen = Screen.FromPoint(System.Windows.Forms.Control.MousePosition);
        var wa = screen.WorkingArea;

        var dpi = VisualTreeHelper.GetDpi(this);
        var scaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
        var scaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;

        var waLeft = wa.Left / scaleX;
        var waTop = wa.Top / scaleY;
        var waRight = wa.Right / scaleX;
        var waBottom = wa.Bottom / scaleY;

        var width = ActualWidth > 0 ? ActualWidth : 210;
        var height = ActualHeight > 0 ? ActualHeight : 54;

        const double margin = 12;
        Left = Math.Max(waLeft + margin, waRight - width - margin);

        var targetBottom = _anchorAboveFlyoutTop.HasValue
            ? _anchorAboveFlyoutTop.Value - 8
            : waBottom - margin;
        Top = Math.Max(waTop + margin, targetBottom - height);
    }
}
