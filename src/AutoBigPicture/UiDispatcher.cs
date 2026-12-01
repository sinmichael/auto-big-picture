using System.Windows.Forms;

namespace AutoBigPicture;

internal interface IUiDispatcher
{
    void Post(Action action);
}

internal sealed class UiDispatcher : IUiDispatcher
{
    private readonly Control _control;
    private readonly object _gate = new();
    private readonly Queue<Action> _pending = new();

    public UiDispatcher(Control control)
    {
        _control = control;
        _control.HandleCreated += (_, _) => FlushPending();
    }

    public void Post(Action action)
    {
        if (_control.IsDisposed)
        {
            return;
        }

        if (!_control.IsHandleCreated)
        {
            Enqueue(action);
            return;
        }

        if (_control.InvokeRequired)
        {
            Begin(action);
            return;
        }

        action();
    }

    private void Begin(Action action)
    {
        try
        {
            _control.BeginInvoke(() =>
            {
                if (!_control.IsDisposed)
                {
                    action();
                }
            });
        }
        catch (ObjectDisposedException)
        {
        }
        catch (InvalidOperationException)
        {
            Enqueue(action);
        }
    }

    private void Enqueue(Action action)
    {
        lock (_gate)
        {
            _pending.Enqueue(action);
        }
    }

    private void FlushPending()
    {
        if (_control.IsDisposed)
        {
            return;
        }

        if (_control.InvokeRequired)
        {
            Begin(FlushPending);
            return;
        }

        while (true)
        {
            Action action;
            lock (_gate)
            {
                if (_pending.Count == 0)
                {
                    return;
                }

                action = _pending.Dequeue();
            }

            action();
        }
    }
}
