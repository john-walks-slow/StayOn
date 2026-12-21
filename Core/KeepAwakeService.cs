using System.Windows.Threading;
using StayOn.Native;

namespace StayOn.Core;

public sealed class KeepAwakeService : IDisposable
{
    private readonly DispatcherTimer _tickTimer;
    private readonly DispatcherTimer _keepAliveTimer;
    private DateTime? _expiresAtUtc;
    private bool _disposed;

    public bool IsEnabled { get; private set; }
    public bool KeepScreenOn { get; private set; }
    public AwakeDuration Duration { get; private set; } = AwakeDuration.Indefinite;

    public TimeSpan? Remaining =>
        IsEnabled && _expiresAtUtc.HasValue
            ? (_expiresAtUtc.Value > DateTime.UtcNow ? _expiresAtUtc.Value - DateTime.UtcNow : TimeSpan.Zero)
            : null;

    public event Action? StateChanged;
    public event Action? Expired;

    public KeepAwakeService()
    {
        _tickTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _tickTimer.Tick += OnTick;

        // Re-assert execution state periodically to guard against edge cases
        _keepAliveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _keepAliveTimer.Tick += (_, _) =>
        {
            if (IsEnabled)
                ApplyExecutionState();
        };
    }

    public void Configure(bool enabled, AwakeDuration duration, bool keepScreenOn, bool resetTimer = true)
    {
        var wasEnabled = IsEnabled;
        IsEnabled = enabled;
        Duration = duration;
        KeepScreenOn = keepScreenOn;

        if (!enabled)
        {
            _expiresAtUtc = null;
            _tickTimer.Stop();
            _keepAliveTimer.Stop();
            Win32.SetThreadExecutionState(Win32.ExecutionState.Continuous);
            StateChanged?.Invoke();
            return;
        }

        if (duration == AwakeDuration.Indefinite)
        {
            _expiresAtUtc = null;
            _tickTimer.Stop();
        }
        else if (resetTimer || !wasEnabled || !_expiresAtUtc.HasValue)
        {
            _expiresAtUtc = DateTime.UtcNow.AddMinutes((int)duration);
            _tickTimer.Start();
        }

        ApplyExecutionState();
        _keepAliveTimer.Start();
        StateChanged?.Invoke();
    }

    private void ApplyExecutionState()
    {
        var flags = Win32.ExecutionState.Continuous | Win32.ExecutionState.SystemRequired;
        if (KeepScreenOn)
            flags |= Win32.ExecutionState.DisplayRequired;

        Win32.SetThreadExecutionState(flags);
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (!IsEnabled || !_expiresAtUtc.HasValue)
        {
            _tickTimer.Stop();
            return;
        }

        if (DateTime.UtcNow >= _expiresAtUtc.Value)
        {
            Configure(false, Duration, KeepScreenOn, resetTimer: false);
            Expired?.Invoke();
            return;
        }

        StateChanged?.Invoke();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _tickTimer.Stop();
        _keepAliveTimer.Stop();
        Win32.SetThreadExecutionState(Win32.ExecutionState.Continuous);
    }
}
