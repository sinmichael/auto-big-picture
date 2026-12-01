namespace AutoBigPicture;

internal interface IUiActionScheduler : IDisposable
{
    void Schedule(WorkKey key, TimeSpan delay, Action action);

    void CancelAll();
}

internal sealed class UiActionScheduler : IUiActionScheduler
{
    private readonly IUiDispatcher _ui;
    private readonly IAppLogger _logger;
    private readonly HashSet<CancellationTokenSource> _scheduledActions = [];
    private readonly Dictionary<WorkKey, CancellationTokenSource> _keyedSchedules = [];
    private readonly object _gate = new();
    private bool _disposed;

    public UiActionScheduler(IAppLogger logger, IUiDispatcher ui)
    {
        _logger = logger;
        _ui = ui;
    }

    public void Schedule(WorkKey key, TimeSpan delay, Action action)
    {
        if (_disposed)
        {
            return;
        }

        CancelSchedule(key);
        if (delay <= TimeSpan.Zero)
        {
            Schedule(key, TimeSpan.FromMilliseconds(1), action);
            return;
        }

        CancellationTokenSource cts = new();
        lock (_gate)
        {
            if (_disposed)
            {
                cts.Dispose();
                return;
            }

            _scheduledActions.Add(cts);
            _keyedSchedules[key] = cts;
        }

        _ = RunScheduled(cts, key, delay, action);
    }

    private void CancelSchedule(WorkKey key)
    {
        CancellationTokenSource? cts;
        lock (_gate)
        {
            if (!_keyedSchedules.Remove(key, out cts))
            {
                return;
            }
        }

        TryCancel(cts);
    }

    public void CancelAll()
    {
        List<CancellationTokenSource> pending;
        lock (_gate)
        {
            pending = [.. _scheduledActions];
            _scheduledActions.Clear();
            _keyedSchedules.Clear();
        }

        foreach (CancellationTokenSource cts in pending)
        {
            TryCancel(cts);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CancelAll();
    }

    private async Task RunScheduled(
        CancellationTokenSource cts,
        WorkKey key,
        TimeSpan delay,
        Action action)
    {
        CancellationToken token = cts.Token;
        try
        {
            await Task.Delay(delay, token).ConfigureAwait(false);
            if (!_disposed && !token.IsCancellationRequested)
            {
                _ui.Post(() =>
                {
                    if (!_disposed && !token.IsCancellationRequested)
                    {
                        action();
                    }
                });
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception error)
        {
            _logger.LogFailure(error);
        }
        finally
        {
            lock (_gate)
            {
                _scheduledActions.Remove(cts);
                if (_keyedSchedules.TryGetValue(key, out CancellationTokenSource? current) &&
                    ReferenceEquals(current, cts))
                {
                    _keyedSchedules.Remove(key);
                }
            }

            cts.Dispose();
        }
    }

    private static void TryCancel(CancellationTokenSource cts)
    {
        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }
}
