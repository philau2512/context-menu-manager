using ContextHub.App.Services;
using Microsoft.UI.Dispatching;

namespace ContextHub.App.Services;

/// <summary>Marshals actions onto the WinUI UI thread via a DispatcherQueue.</summary>
public sealed class WinUiDispatcher : IUiDispatcher
{
    private readonly DispatcherQueue _queue;

    public WinUiDispatcher(DispatcherQueue queue) => _queue = queue;

    public void Post(Action action)
    {
        if (_queue.HasThreadAccess)
            action();
        else
            _queue.TryEnqueue(() => action());
    }
}
