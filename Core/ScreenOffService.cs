using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Awake.Native;
using Microsoft.Win32;

namespace Awake.Core;

public sealed class ScreenOffService : IDisposable
{
    private readonly IntPtr _messageHwnd;
    private readonly Dispatcher _dispatcher;
    private readonly List<Window> _blackoutWindows = new();
    private readonly DispatcherTimer _reOffTimer;
    private readonly DispatcherTimer _initialOffTimer;

    private Win32.HookProc? _keyboardHookProc;
    private Win32.HookProc? _mouseHookProc;
    private IntPtr _keyboardHook = IntPtr.Zero;
    private IntPtr _mouseHook = IntPtr.Zero;

    private bool _isLocked;
    private bool _isExitingLock;
    private bool _unlockArmed;
    private bool _winDown;
    private bool _altDown;
    private bool _ctrlDown;
    private long _lockStartedTickMs;
    private long _lastMonitorOffTickMs;
    private bool _disposed;

    public bool IsLocked => _isLocked;

    public ScreenOffService(IntPtr messageHwnd, Dispatcher dispatcher)
    {
        _messageHwnd = messageHwnd;
        _dispatcher = dispatcher;

        _initialOffTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(380) };
        _initialOffTimer.Tick += (_, _) =>
        {
            _initialOffTimer.Stop();
            SendMonitorOff();
        };

        _reOffTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(260) };
        _reOffTimer.Tick += (_, _) =>
        {
            _reOffTimer.Stop();
            if (_isLocked && !_isExitingLock)
            {
                EnsureBlackoutTopmost();
                SendMonitorOff();
            }
        };

        SystemEvents.SessionSwitch += OnSessionSwitch;
    }

    public void TurnOffNormal()
    {
        if (_isLocked)
            return;

        _initialOffTimer.Stop();
        _initialOffTimer.Start();
    }

    public void EnterLockMode()
    {
        if (_isLocked)
            return;

        _isLocked = true;
        _isExitingLock = false;
        _lockStartedTickMs = Environment.TickCount64;
        _winDown = IsWinDown();
        _altDown = IsAltDown();
        _ctrlDown = IsCtrlDown();
        // If user entered via Win+Alt+S, wait until S is released (or cooldown) before arming unlock
        _unlockArmed = !IsKeyDown(Win32.VkS);

        CreateBlackoutWindows();
        InstallHooks();

        _initialOffTimer.Stop();
        _initialOffTimer.Start();
    }

    public void ExitLockMode()
    {
        if (!_isLocked)
            return;

        _isExitingLock = true;
        _initialOffTimer.Stop();
        _reOffTimer.Stop();

        UninstallHooks();
        CloseBlackoutWindows();

        _isLocked = false;
        _isExitingLock = false;

        // Wake the display cleanly
        Win32.PostMessage(_messageHwnd, Win32.WmSysCommand, new IntPtr(Win32.ScMonitorPower), new IntPtr(Win32.MonitorStateOn));
        Win32.SetThreadExecutionState(Win32.ExecutionState.DisplayRequired);
    }

    public void NotifyDisplayStateChanged(int displayState)
    {
        // displayState: 0 = Off, 1 = On, 2 = Dimmed
        if (!_isLocked || _isExitingLock)
            return;

        // Ignore initial notification right as we enter lock mode
        if (Environment.TickCount64 - _lockStartedTickMs < 700)
            return;

        if (displayState != 0)
        {
            EnsureBlackoutTopmost();

            // Prevent tight loop if a stubborn app constantly requests display on
            var elapsed = Environment.TickCount64 - _lastMonitorOffTickMs;
            if (elapsed >= 250)
            {
                _reOffTimer.Stop();
                _reOffTimer.Start();
            }
        }
    }

    private void SendMonitorOff()
    {
        _lastMonitorOffTickMs = Environment.TickCount64;
        Win32.PostMessage(_messageHwnd, Win32.WmSysCommand, new IntPtr(Win32.ScMonitorPower), new IntPtr(Win32.MonitorStateOff));
    }

    private void CreateBlackoutWindows()
    {
        CloseBlackoutWindows();

        foreach (var screen in Screen.AllScreens)
        {
            var win = new Window
            {
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                Topmost = true,
                Background = System.Windows.Media.Brushes.Black,
                Cursor = System.Windows.Input.Cursors.None,
                ShowActivated = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = -32000,
                Top = -32000,
                Width = 100,
                Height = 100
            };

            win.Show();
            var hwnd = new WindowInteropHelper(win).Handle;
            if (hwnd != IntPtr.Zero)
            {
                // Use raw physical pixel coordinates from Screen.Bounds so mixed-DPI monitors have zero gaps
                Win32.SetWindowPos(
                    hwnd,
                    Win32.HwndTopMost,
                    screen.Bounds.X,
                    screen.Bounds.Y,
                    screen.Bounds.Width,
                    screen.Bounds.Height,
                    Win32.SwpNoActivate | Win32.SwpShowWindow);
            }

            _blackoutWindows.Add(win);
        }
    }

    private void EnsureBlackoutTopmost()
    {
        var screens = Screen.AllScreens;
        for (int i = 0; i < _blackoutWindows.Count; i++)
        {
            var win = _blackoutWindows[i];
            var hwnd = new WindowInteropHelper(win).Handle;
            if (hwnd != IntPtr.Zero && i < screens.Length)
            {
                var b = screens[i].Bounds;
                Win32.SetWindowPos(
                    hwnd,
                    Win32.HwndTopMost,
                    b.X,
                    b.Y,
                    b.Width,
                    b.Height,
                    Win32.SwpNoActivate | Win32.SwpShowWindow);
            }
        }
    }

    private void CloseBlackoutWindows()
    {
        foreach (var win in _blackoutWindows)
        {
            try { win.Close(); } catch { }
        }
        _blackoutWindows.Clear();
    }

    private void InstallHooks()
    {
        using var curProcess = Process.GetCurrentProcess();
        using var curModule = curProcess.MainModule;
        var moduleHandle = Win32.GetModuleHandle(curModule?.ModuleName);

        _keyboardHookProc = KeyboardHookCallback;
        _mouseHookProc = MouseHookCallback;

        _keyboardHook = Win32.SetWindowsHookEx(Win32.WhKeyboardLl, _keyboardHookProc, moduleHandle, 0);
        _mouseHook = Win32.SetWindowsHookEx(Win32.WhMouseLl, _mouseHookProc, moduleHandle, 0);
    }

    private void UninstallHooks()
    {
        if (_keyboardHook != IntPtr.Zero)
        {
            Win32.UnhookWindowsHookEx(_keyboardHook);
            _keyboardHook = IntPtr.Zero;
        }

        if (_mouseHook != IntPtr.Zero)
        {
            Win32.UnhookWindowsHookEx(_mouseHook);
            _mouseHook = IntPtr.Zero;
        }
    }

    private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _isLocked && !_isExitingLock)
            return new IntPtr(1);

        return Win32.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _isLocked && !_isExitingLock)
        {
            var msg = wParam.ToInt32();
            var info = Marshal.PtrToStructure<Win32.KbdLlHookStruct>(lParam);
            var vk = (int)info.VkCode;

            var isKeyDown = msg is Win32.WmKeyDown or Win32.WmSysKeyDown;
            var isKeyUp = msg is Win32.WmKeyUp or Win32.WmSysKeyUp;

            // Track modifier states explicitly inside the hook (swallowing keys can prevent GetAsyncKeyState updates)
            if (vk is Win32.VkLWin or Win32.VkRWin)
            {
                _winDown = isKeyDown;
                return new IntPtr(1);
            }
            if (vk is Win32.VkLMenu or Win32.VkRMenu or Win32.VkMenu)
            {
                _altDown = isKeyDown;
                return new IntPtr(1);
            }
            if (vk is Win32.VkLControl or Win32.VkRControl or Win32.VkControl)
            {
                _ctrlDown = isKeyDown;
                return new IntPtr(1);
            }

            // Arm unlock once the initial trigger S key is released
            if (isKeyUp && vk == Win32.VkS)
            {
                _unlockArmed = true;
                return new IntPtr(1);
            }

            // Allow Ctrl+Alt+Del emergency escape to pass untouched
            if (vk == Win32.VkDelete && (_ctrlDown || IsCtrlDown()) && (_altDown || IsAltDown()))
                return Win32.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);

            // Unlock on Win+Alt+S once armed (or after 600ms safety cooldown)
            if (isKeyDown && vk == Win32.VkS && (_winDown || IsWinDown()) && (_altDown || IsAltDown()))
            {
                if (_unlockArmed || Environment.TickCount64 - _lockStartedTickMs > 600)
                {
                    _isExitingLock = true;
                    _dispatcher.BeginInvoke(ExitLockMode);
                }
                return new IntPtr(1);
            }

            return new IntPtr(1);
        }

        return Win32.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (!_isLocked)
            return;

        if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.ConsoleDisconnect)
            _dispatcher.BeginInvoke(ExitLockMode);
    }

    private static bool IsKeyDown(int vk) => (Win32.GetAsyncKeyState(vk) & 0x8000) != 0;
    private static bool IsWinDown() => IsKeyDown(Win32.VkLWin) || IsKeyDown(Win32.VkRWin);
    private static bool IsAltDown() => IsKeyDown(Win32.VkLMenu) || IsKeyDown(Win32.VkRMenu) || IsKeyDown(Win32.VkMenu);
    private static bool IsCtrlDown() => IsKeyDown(Win32.VkLControl) || IsKeyDown(Win32.VkRControl) || IsKeyDown(Win32.VkControl);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        ExitLockMode();
    }
}
