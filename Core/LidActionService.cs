using System.Runtime.InteropServices;
using StayOn.Native;

namespace StayOn.Core;

public sealed class LidActionService
{
    public const uint ActionDoNothing = 0;
    public const uint ActionSleep = 1;

    private long _suppressUntilTickMs;

    public bool IsNoSleepApplied { get; private set; }
    public bool WasExternallyModified { get; private set; }
    public string? ExternalChangeDescription { get; private set; }

    public event Action? StateChanged;

    public static bool TryGetActiveScheme(out Guid scheme)
    {
        scheme = Guid.Empty;
        if (Win32.PowerGetActiveScheme(IntPtr.Zero, out var ptr) != Win32.ErrorSuccess || ptr == IntPtr.Zero)
            return false;

        try
        {
            scheme = Marshal.PtrToStructure<Guid>(ptr);
            return true;
        }
        finally
        {
            Win32.LocalFree(ptr);
        }
    }

    public static List<Guid> EnumerateAllSchemes()
    {
        var result = new List<Guid>();
        uint index = 0;
        var guidSize = (uint)Marshal.SizeOf<Guid>();
        var buffer = Marshal.AllocHGlobal((int)guidSize);

        try
        {
            while (true)
            {
                var size = guidSize;
                var status = Win32.PowerEnumerate(
                    IntPtr.Zero,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    Win32.AccessScheme,
                    index,
                    buffer,
                    ref size);

                if (status == Win32.ErrorNoMoreItems)
                    break;

                if (status == Win32.ErrorSuccess && size >= guidSize)
                {
                    result.Add(Marshal.PtrToStructure<Guid>(buffer));
                }
                else if (status != Win32.ErrorMoreData)
                {
                    break;
                }

                index++;
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

        if (result.Count == 0 && TryGetActiveScheme(out var active))
            result.Add(active);

        return result;
    }

    public static bool TryReadLidAction(Guid scheme, out uint ac, out uint dc)
    {
        ac = 0;
        dc = 0;
        var sub = Win32.GuidSystemButtonSubgroup;
        var lid = Win32.GuidLidCloseAction;

        var r1 = Win32.PowerReadACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref lid, out ac);
        var r2 = Win32.PowerReadDCValueIndex(IntPtr.Zero, ref scheme, ref sub, ref lid, out dc);
        return r1 == Win32.ErrorSuccess && r2 == Win32.ErrorSuccess;
    }

    public static bool TryReadActiveLidAction(out uint ac, out uint dc)
    {
        ac = 0;
        dc = 0;
        return TryGetActiveScheme(out var active) && TryReadLidAction(active, out ac, out dc);
    }

    public bool EnableNoSleep(AppConfig config)
    {
        var schemes = EnumerateAllSchemes();
        if (schemes.Count == 0)
            return false;

        // Preserve any existing persisted snapshot (e.g. from a prior crash) so we never overwrite real originals with 0
        if (config.LidOriginalSnapshot is null)
        {
            var snapshot = new Dictionary<string, LidSchemeSnapshot>(StringComparer.OrdinalIgnoreCase);
            foreach (var scheme in schemes)
            {
                if (TryReadLidAction(scheme, out var ac, out var dc))
                    snapshot[scheme.ToString("D")] = new LidSchemeSnapshot(ac, dc);
            }

            config.LidOriginalSnapshot = snapshot;
            config.Save();
        }

        SuppressSelfNotifications();

        var sub = Win32.GuidSystemButtonSubgroup;
        var lid = Win32.GuidLidCloseAction;
        var anySuccess = false;

        foreach (var scheme in schemes)
        {
            var s = scheme;
            var rAc = Win32.PowerWriteACValueIndex(IntPtr.Zero, ref s, ref sub, ref lid, ActionDoNothing);
            var rDc = Win32.PowerWriteDCValueIndex(IntPtr.Zero, ref s, ref sub, ref lid, ActionDoNothing);
            if (rAc == Win32.ErrorSuccess && rDc == Win32.ErrorSuccess)
                anySuccess = true;
        }

        if (TryGetActiveScheme(out var active))
            Win32.PowerSetActiveScheme(IntPtr.Zero, ref active);

        SuppressSelfNotifications();

        IsNoSleepApplied = anySuccess;
        WasExternallyModified = false;
        ExternalChangeDescription = null;
        StateChanged?.Invoke();
        return anySuccess;
    }

    public void RestoreOriginal(AppConfig config)
    {
        var snapshot = config.LidOriginalSnapshot;
        if (snapshot is not null && snapshot.Count > 0)
        {
            SuppressSelfNotifications();

            var sub = Win32.GuidSystemButtonSubgroup;
            var lid = Win32.GuidLidCloseAction;

            foreach (var (key, vals) in snapshot)
            {
                if (!Guid.TryParse(key, out var scheme))
                    continue;

                Win32.PowerWriteACValueIndex(IntPtr.Zero, ref scheme, ref sub, ref lid, vals.AcValue);
                Win32.PowerWriteDCValueIndex(IntPtr.Zero, ref scheme, ref sub, ref lid, vals.DcValue);
            }

            if (TryGetActiveScheme(out var active))
                Win32.PowerSetActiveScheme(IntPtr.Zero, ref active);

            SuppressSelfNotifications();
        }

        config.LidOriginalSnapshot = null;
        config.Save();

        IsNoSleepApplied = false;
        WasExternallyModified = false;
        ExternalChangeDescription = null;
        StateChanged?.Invoke();
    }

    public void ClearExternalWarning()
    {
        if (!WasExternallyModified)
            return;

        WasExternallyModified = false;
        ExternalChangeDescription = null;
        StateChanged?.Invoke();
    }

    /// <summary>
    /// Syncs state passively when Windows notifies us of lid-action or power-scheme changes.
    /// Never fights external software: if modified externally, syncs to actual system state and flags tooltip warning.
    /// </summary>
    public void HandleExternalPowerNotification(AppConfig config)
    {
        if (Environment.TickCount64 < _suppressUntilTickMs)
            return;

        if (!IsNoSleepApplied)
            return;

        if (!TryReadActiveLidAction(out var ac, out var dc))
            return;

        if (ac == ActionDoNothing && dc == ActionDoNothing)
            return;

        // External program changed the active scheme's lid action away from "Do nothing".
        // Sync truthfully to real state and drop our override ownership so exit won't clobber the external change.
        IsNoSleepApplied = false;
        WasExternallyModified = true;
        ExternalChangeDescription =
            $"合盖设置已被外部程序修改（插电：{ActionName(ac)}，电池：{ActionName(dc)}），已同步为当前状态。";

        config.LidNoSleepEnabled = false;
        config.LidOriginalSnapshot = null;
        config.Save();

        StateChanged?.Invoke();
    }

    public static string ActionName(uint value) => value switch
    {
        0 => "不采取任何操作",
        1 => "睡眠",
        2 => "休眠",
        3 => "关机",
        _ => $"未知({value})"
    };

    private void SuppressSelfNotifications()
    {
        _suppressUntilTickMs = Environment.TickCount64 + 1000;
    }
}
