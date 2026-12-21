using System.Threading;
using System.Windows;
using StayOn.Core;
using StayOn.UI;
using Application = System.Windows.Application;

namespace StayOn;

public partial class App : Application
{
    private const string MutexName = "Local\\StayOn_SingleInstance_Mutex";
    private const string ShowEventName = "Local\\StayOn_ShowFlyout_Event";

    private Mutex? _singleInstanceMutex;
    private EventWaitHandle? _showEvent;
    private RegisteredWaitHandle? _registeredWait;
    private AppController? _controller;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(true, MutexName, out var createdNew);
        if (!createdNew)
        {
            try
            {
                using var existing = EventWaitHandle.OpenExisting(ShowEventName);
                existing.Set();
            }
            catch
            {
                // Ignore if existing instance is still initializing
            }

            Shutdown();
            return;
        }

        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        _registeredWait = ThreadPool.RegisterWaitForSingleObject(
            _showEvent,
            (_, _) => Dispatcher.BeginInvoke(() => _controller?.ShowFlyout()),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);

        ThemeManager.ApplyTheme(Resources);
        _controller = new AppController();
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        _controller?.Dispose();
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _registeredWait?.Unregister(null);
        _showEvent?.Dispose();
        _controller?.Dispose();
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }
}
