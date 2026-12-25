using System.Runtime.InteropServices;
using System.Windows.Interop;
using StayOn.Native;

namespace StayOn.Core;

/// <summary>
/// Hidden top-level Win32 window for receiving global hotkeys and power-setting broadcasts.
/// Must NOT be HWND_MESSAGE, because RegisterPowerSettingNotification requires a top-level HWND.
/// </summary>
public sealed class SystemMessageWindow : IDisposable
{
    public const int HotkeyIdAwakeToggle = 1000;
    public const int HotkeyIdLidToggle = 1001;
    public const int HotkeyIdScreenOff = 1002;

    private readonly HwndSource _hwndSource;
    private readonly List<IntPtr> _powerNotifyHandles = new();
    private bool _awakeHotkeyRegistered;
    private bool _lidHotkeyRegistered;
    private bool _screenOffHotkeyRegistered;
    private bool _disposed;

    public IntPtr Handle => _hwndSource.Handle;

    public event Action? AwakeToggleHotkeyPressed;
    public event Action? LidToggleHotkeyPressed;
    public event Action? ScreenOffHotkeyPressed;
    public event Action? LidOrSchemeChanged;
    public event Action<bool>? LidSwitchStateChanged;
    public event Action<int>? ConsoleDisplayStateChanged;

    public SystemMessageWindow()
    {
        var parameters = new HwndSourceParameters("StayOnSystemMessageWindow")
        {
            Width = 0,
            Height = 0,
            PositionX = 0,
            PositionY = 0,
            WindowStyle = 0
        };

        _hwndSource = new HwndSource(parameters);
        _hwndSource.AddHook(WndProc);

        RegisterPowerNotification(Win32.GuidLidCloseAction);
        RegisterPowerNotification(Win32.GuidLidSwitchStateChange);
        RegisterPowerNotification(Win32.GuidActivePowerScheme);
        RegisterPowerNotification(Win32.GuidConsoleDisplayState);
    }

    public (bool AwakeRegistered, bool LidRegistered, bool ScreenOffRegistered) ApplyHotkeys(
        HotkeyBinding awakeHotkey,
        HotkeyBinding lidHotkey,
        HotkeyBinding screenOffHotkey)
    {
        SuspendHotkeys();

        if (!awakeHotkey.IsEmpty)
        {
            _awakeHotkeyRegistered = Win32.RegisterHotKey(
                Handle,
                HotkeyIdAwakeToggle,
                awakeHotkey.Modifiers | Win32.ModNoRepeat,
                awakeHotkey.VirtualKey);
        }

        if (!lidHotkey.IsEmpty)
        {
            _lidHotkeyRegistered = Win32.RegisterHotKey(
                Handle,
                HotkeyIdLidToggle,
                lidHotkey.Modifiers | Win32.ModNoRepeat,
                lidHotkey.VirtualKey);
        }

        if (!screenOffHotkey.IsEmpty)
        {
            _screenOffHotkeyRegistered = Win32.RegisterHotKey(
                Handle,
                HotkeyIdScreenOff,
                screenOffHotkey.Modifiers | Win32.ModNoRepeat,
                screenOffHotkey.VirtualKey);
        }

        return (
            awakeHotkey.IsEmpty || _awakeHotkeyRegistered,
            lidHotkey.IsEmpty || _lidHotkeyRegistered,
            screenOffHotkey.IsEmpty || _screenOffHotkeyRegistered);
    }

    public void SuspendHotkeys()
    {
        if (_awakeHotkeyRegistered)
        {
            Win32.UnregisterHotKey(Handle, HotkeyIdAwakeToggle);
            _awakeHotkeyRegistered = false;
        }

        if (_lidHotkeyRegistered)
        {
            Win32.UnregisterHotKey(Handle, HotkeyIdLidToggle);
            _lidHotkeyRegistered = false;
        }

        if (_screenOffHotkeyRegistered)
        {
            Win32.UnregisterHotKey(Handle, HotkeyIdScreenOff);
            _screenOffHotkeyRegistered = false;
        }
    }

    private void RegisterPowerNotification(Guid guid)
    {
        var g = guid;
        var handle = Win32.RegisterPowerSettingNotification(Handle, ref g, Win32.DeviceNotifyWindowHandle);
        if (handle != IntPtr.Zero)
            _powerNotifyHandles.Add(handle);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32.WmHotKey)
        {
            var id = wParam.ToInt32();
            if (id == HotkeyIdAwakeToggle)
            {
                AwakeToggleHotkeyPressed?.Invoke();
                handled = true;
            }
            else if (id == HotkeyIdLidToggle)
            {
                LidToggleHotkeyPressed?.Invoke();
                handled = true;
            }
            else if (id == HotkeyIdScreenOff)
            {
                ScreenOffHotkeyPressed?.Invoke();
                handled = true;
            }
        }
        else if (msg == Win32.WmPowerBroadcast)
        {
            var eventType = wParam.ToInt32();
            if (eventType == Win32.PbtPowerSettingChange && lParam != IntPtr.Zero)
            {
                var settingGuid = Marshal.PtrToStructure<Guid>(lParam);
                var dataLength = Marshal.ReadInt32(lParam, 16);

                if (settingGuid == Win32.GuidLidCloseAction || settingGuid == Win32.GuidActivePowerScheme)
                {
                    LidOrSchemeChanged?.Invoke();
                }
                else if (settingGuid == Win32.GuidLidSwitchStateChange && dataLength >= 4)
                {
                    var isOpen = Marshal.ReadInt32(lParam, 20) != 0;
                    LidSwitchStateChanged?.Invoke(isOpen);
                }
                else if (settingGuid == Win32.GuidConsoleDisplayState && dataLength >= 4)
                {
                    var state = Marshal.ReadInt32(lParam, 20);
                    ConsoleDisplayStateChanged?.Invoke(state);
                }
            }
            else if (eventType is Win32.PbtApmPowerStatusChange or Win32.PbtApmResumeAutomatic)
            {
                LidOrSchemeChanged?.Invoke();
            }
        }

        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        SuspendHotkeys();

        foreach (var h in _powerNotifyHandles)
            Win32.UnregisterPowerSettingNotification(h);
        _powerNotifyHandles.Clear();

        _hwndSource.RemoveHook(WndProc);
        _hwndSource.Dispose();
    }
}
