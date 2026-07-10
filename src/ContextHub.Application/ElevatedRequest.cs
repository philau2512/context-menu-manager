using ContextHub.Domain;

namespace ContextHub.Application;

/// <summary>
/// A privileged mutation request handed to the elevated helper. It is fully typed:
/// the helper never receives raw command lines or free-form registry paths beyond
/// the declared changes, which it re-validates against the allowlist.
/// </summary>
public sealed record ElevatedRequest
{
    public required string OperationId { get; init; }
    public required IReadOnlyList<RegistryValueChange> Changes { get; init; }
}

/// <summary>The helper's response after attempting a privileged apply.</summary>
public sealed record ElevatedResponse
{
    public required string OperationId { get; init; }
    public required bool Success { get; init; }
    public string? Error { get; init; }
}
