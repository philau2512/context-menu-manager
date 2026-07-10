namespace ContextHub.Domain;

/// <summary>The kind of reversible change ContextHub can apply to an entry.</summary>
public enum MutationKind
{
    Disable,
    Enable
}

/// <summary>
/// A single registry value change described declaratively. The privileged helper
/// only ever accepts typed operations like this, never arbitrary command strings.
/// </summary>
public sealed record RegistryValueChange
{
    public required SourceLocation Location { get; init; }
    public required string ValueName { get; init; }

    /// <summary>Value before the change. Null means the value did not exist.</summary>
    public string? BeforeValue { get; init; }

    /// <summary>Value after the change. Null means the value should be removed.</summary>
    public string? AfterValue { get; init; }
}

/// <summary>
/// A validated, reversible plan for changing one menu entry. A plan is never
/// executed until a verified backup exists.
/// </summary>
public sealed record MutationPlan
{
    public required string OperationId { get; init; }
    public required string TargetItemId { get; init; }
    public required MutationKind Kind { get; init; }
    public required IReadOnlyList<RegistryValueChange> Changes { get; init; }

    /// <summary>True when applying the plan requires elevation (HKLM writes).</summary>
    public required bool RequiresElevation { get; init; }

    /// <summary>Path to the verified backup artifact captured before apply.</summary>
    public string? BackupPath { get; init; }

    public IReadOnlyList<string> Validations { get; init; } = Array.Empty<string>();
}

/// <summary>Outcome of applying a <see cref="MutationPlan"/>.</summary>
public sealed record MutationReceipt
{
    public required string OperationId { get; init; }
    public required bool Applied { get; init; }
    public required bool Verified { get; init; }
    public bool RolledBack { get; init; }
    public string? FailureReason { get; init; }
    public required DateTimeOffset CompletedAt { get; init; }
}
