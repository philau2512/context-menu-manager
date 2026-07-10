using ContextHub.Domain;

namespace ContextHub.Application;

/// <summary>Raised when the live registry no longer matches a plan's precondition.</summary>
public sealed class PreconditionFailedException : Exception
{
    public PreconditionFailedException(string message) : base(message) { }
}

/// <summary>
/// Applies typed registry value changes through <see cref="IRegistryGateway"/> with
/// an optimistic precondition check: the live value must equal the change's declared
/// <see cref="RegistryValueChange.BeforeValue"/> before the write is performed. This
/// prevents clobbering concurrent modifications made by an installer or the user.
/// </summary>
public sealed class GatewayMutationExecutor : IRegistryMutationExecutor
{
    private readonly IRegistryGateway _registry;

    public GatewayMutationExecutor(IRegistryGateway registry) => _registry = registry;

    public Task ApplyAsync(
        IReadOnlyList<RegistryValueChange> changes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(changes);

        foreach (var change in changes)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var current = _registry.ReadValue(
                change.Location.Hive, change.Location.View, change.Location.KeyPath, change.ValueName);

            if (!string.Equals(current, change.BeforeValue, StringComparison.Ordinal))
            {
                throw new PreconditionFailedException(
                    $"Precondition failed at {change.Location}\\{change.ValueName}: " +
                    $"expected '{change.BeforeValue ?? "<absent>"}', found '{current ?? "<absent>"}'.");
            }
        }

        // Preconditions all held: apply.
        foreach (var change in changes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (change.AfterValue is null)
                _registry.DeleteValue(change.Location.Hive, change.Location.View, change.Location.KeyPath, change.ValueName);
            else
                _registry.WriteValue(change.Location.Hive, change.Location.View, change.Location.KeyPath, change.ValueName, change.AfterValue);
        }

        return Task.CompletedTask;
    }

    public Task<string?> ReadValueAsync(
        SourceLocation location,
        string valueName,
        CancellationToken cancellationToken = default)
    {
        var value = _registry.ReadValue(location.Hive, location.View, location.KeyPath, valueName);
        return Task.FromResult(value);
    }
}
