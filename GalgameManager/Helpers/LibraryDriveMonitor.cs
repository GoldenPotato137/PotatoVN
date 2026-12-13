using WinUIEx.Messaging;

namespace GalgameManager.Helpers;

/// Windows can announce one volume several times, before the filesystem is ready.
internal sealed class LibraryDriveMonitor : IDisposable
{
    private const uint DeviceChange = 0x0219;
    private const int Arrival = 0x8000;
    private const int Removal = 0x8004;
    private const int NodesChanged = 7;
    private readonly WindowMessageMonitor _monitor;
    private readonly Func<Task> _refresh;
    private readonly Action<Exception> _report;
    private CancellationTokenSource? _pending;

    public LibraryDriveMonitor(IntPtr window, Func<Task> refresh, Action<Exception> report)
    {
        _refresh = refresh;
        _report = report;
        _monitor = new WindowMessageMonitor(window);
        _monitor.WindowMessageReceived += OnMessage;
    }

    private async void OnMessage(object? sender, WindowMessageEventArgs args)
    {
        if (args.Message.MessageId != DeviceChange) return;
        int change = (int)args.Message.WParam;
        if (change is not (Arrival or Removal or NodesChanged)) return;

        _pending?.Cancel();
        using CancellationTokenSource pending = new();
        _pending = pending;
        try
        {
            // Leave the window procedure before doing any filesystem work.
            if (change == Removal) await Task.Yield();
            else await Task.Delay(250, pending.Token);
            await _refresh();
            await Task.Delay(1500, pending.Token);
            await _refresh();
        }
        catch (OperationCanceledException) when (pending.IsCancellationRequested) { }
        catch (Exception e) { _report(e); }
        finally
        {
            if (_pending == pending) _pending = null;
        }
    }

    public void Dispose()
    {
        _pending?.Cancel();
        _monitor.WindowMessageReceived -= OnMessage;
        _monitor.Dispose();
    }
}
