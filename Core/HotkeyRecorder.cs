using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using StayOn.Native;

namespace StayOn.Core;

/// <summary>
/// Captures a single global hotkey combination using a temporary low-level keyboard hook,
/// preventing Win/Alt combos from triggering Windows shell shortcuts while recording.
/// </summary>
public sealed class HotkeyRecorder : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private Win32.HookProc? _hookProc;
    private IntPtr _hook = IntPtr.Zero;

    private bool _winDown;
    private bool _altDown;
    private bool _ctrlDown;
    private bool _shiftDown;

    private Action<HotkeyBinding>? _onCaptured;
    private Action? _onCancelled;

    public bool IsRecording => _hook != IntPtr.Zero;

    public HotkeyRecorder(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
    }

    public void Start(Action<HotkeyBinding> onCaptured, Action onCancelled)
    {
        Stop();

        _onCaptured = onCaptured;
        _onCancelled = onCancelled;
        _winDown = false;
        _altDown = false;
        _ctrlDown = false;
        _shiftDown = false;

        using var proc = Process.GetCurrentProcess();
        using var mod = proc.MainModule;
        var hMod = Win32.GetModuleHandle(mod?.ModuleName);

        _hookProc = HookCallback;
        _hook = Win32.SetWindowsHookEx(Win32.WhKeyboardLl, _hookProc, hMod, 0);
    }

    public void Stop()
    {
        if (_hook != IntPtr.Zero)
        {
            Win32.UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }

        _onCaptured = null;
        _onCancelled = null;
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && _hook != IntPtr.Zero)
        {
            var msg = wParam.ToInt32();
            var info = Marshal.PtrToStructure<Win32.KbdLlHookStruct>(lParam);
            var vk = info.VkCode;

            var isKeyDown = msg is Win32.WmKeyDown or Win32.WmSysKeyDown;
            var isKeyUp = msg is Win32.WmKeyUp or Win32.WmSysKeyUp;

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
            if (vk is Win32.VkLShift or Win32.VkRShift or Win32.VkShift)
            {
                _shiftDown = isKeyDown;
                return new IntPtr(1);
            }

            // Always allow Ctrl+Alt+Del
            if (vk == Win32.VkDelete && _ctrlDown && _altDown)
                return Win32.CallNextHookEx(_hook, nCode, wParam, lParam);

            if (isKeyUp)
                return new IntPtr(1);

            if (isKeyDown)
            {
                uint mods = 0;
                if (_ctrlDown) mods |= Win32.ModControl;
                if (_altDown) mods |= Win32.ModAlt;
                if (_shiftDown) mods |= Win32.ModShift;
                if (_winDown) mods |= Win32.ModWin;

                // Esc without modifiers cancels recording
                if (vk == Win32.VkEscape && mods == 0)
                {
                    var cancel = _onCancelled;
                    Stop();
                    if (cancel is not null)
                        _dispatcher.BeginInvoke(cancel);
                    return new IntPtr(1);
                }

                // Backspace / Delete without modifiers clears the hotkey
                if ((vk == Win32.VkBack || vk == Win32.VkDelete) && mods == 0)
                {
                    var capture = _onCaptured;
                    Stop();
                    if (capture is not null)
                        _dispatcher.BeginInvoke(() => capture(HotkeyBinding.None));
                    return new IntPtr(1);
                }

                // Require at least one modifier key for normal global hotkeys
                if (mods != 0)
                {
                    var binding = new HotkeyBinding(mods, vk);
                    var capture = _onCaptured;
                    Stop();
                    if (capture is not null)
                        _dispatcher.BeginInvoke(() => capture(binding));
                }

                return new IntPtr(1);
            }
        }

        return Win32.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        Stop();
    }
}
