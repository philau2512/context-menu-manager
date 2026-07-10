using ContextHub.Domain;

namespace ContextHub.Application;

/// <summary>Scans registry roots and returns a unified snapshot of menu entries.</summary>
public interface IMenuSourceScanner
{
    Task<RegistrySnapshot> ScanAsync(CancellationToken cancellationToken = default);
}

/// <summary>Persists and retrieves verified backup artifacts before mutations.</summary>
public interface IBackupStore
{
    /// <summary>
    /// Persist the before-state for a set of changes and return the backup path.
    /// Implementations MUST verify the artifact (e.g. re-read + hash) before returning.
    /// </summary>
    Task<string> CaptureAsync(
        string operationId,
        IReadOnlyList<RegistryValueChange> changes,
        CancellationToken cancellationToken = default);

    /// <summary>Restore a previously captured backup by path.</summary>
    Task RestoreAsync(string backupPath, CancellationToken cancellationToken = default);

    /// <summary>Verify that a backup artifact exists and its content hash matches its manifest.</summary>
    Task<bool> VerifyAsync(string backupPath, CancellationToken cancellationToken = default);
}

/// <summary>Applies typed, validated registry changes. May route to an elevated helper.</summary>
public interface IRegistryMutationExecutor
{
    /// <summary>Apply the changes atomically where possible. Throws on failure.</summary>
    Task ApplyAsync(
        IReadOnlyList<RegistryValueChange> changes,
        CancellationToken cancellationToken = default);

    /// <summary>Read the current value at a location, or null if absent.</summary>
    Task<string?> ReadValueAsync(
        SourceLocation location,
        string valueName,
        CancellationToken cancellationToken = default);
}

/// <summary>Notifies the shell of changes and can restart Explorer on request.</summary>
public interface IShellRefreshService
{
    Task NotifyChangeAsync(CancellationToken cancellationToken = default);
    Task RestartExplorerAsync(CancellationToken cancellationToken = default);
}

/// <summary>Abstracts environment details for testability.</summary>
public interface ISystemInfoProvider
{
    string OsBuild { get; }
    string Architecture { get; }
    bool IsElevated { get; }
}

/// <summary>Abstracts time for deterministic tests.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
