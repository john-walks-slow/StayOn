using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using StayOn.Core;
using StayOn.Native;

namespace StayOn.UI;

public partial class ScreenOffNoticeDialog : Window
{
    public ScreenOffNoticeDialog(HotkeyBinding screenOffHotkey)
    {
        InitializeComponent();
        UnlockHotkeyLine.Text = screenOffHotkey.IsEmpty
            ? "按 Esc 唤醒屏幕（当前未设置熄屏快捷键）"
            : $"再次按下 {screenOffHotkey.DisplayText} 唤醒屏幕";

        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            ThemeManager.ApplyWindowChrome(hwnd);
        };
        Loaded += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
                Win32.SetForegroundWindow(hwnd);
            Activate();
        };
    }

    private void OnConfirmClick(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            Close();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            DialogResult = true;
            Close();
            e.Handled = true;
        }
    }
}
