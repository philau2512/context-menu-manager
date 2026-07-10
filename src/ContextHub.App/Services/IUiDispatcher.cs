namespace ContextHub.App.Services;

/// <summary>Marshals work onto the UI thread. Abstracted so ViewModels are testable.</summary>
public interface IUiDispatcher
{
    void Post(Action action);
}

/// <summary>Runs the action synchronously in place. Used by unit tests.</summary>
public sealed class ImmediateDispatcher : IUiDispatcher
{
    public void Post(Action action) => action();
}
