using ContextHub.Domain;

namespace ContextHub.Application;

/// <summary>
/// Orchestrates a safe, reversible enable/disable of a single menu entry:
/// backup -&gt; verify backup -&gt; apply -&gt; re-read verify -&gt; rollback on mismatch.
///
/// Invariants:
///  - No apply happens unless a backup has been captured AND verified.
///  - If post-apply verification fails, the backup is restored immediately.
///  - If rollback itself fails, the receipt reports an unrecoverable state so the
///    caller can surface a manual recovery path.
/// </summary>
public sealed class ToggleMenuItemUseCase
{
    private readonly MutationPlanner _planner;
    private readonly IBackupStore _backup;
    private readonly IRegistryMutationExecutor _executor;
    private readonly IShellRefreshService _shell;
    private readonly IClock _clock;

    public ToggleMenuItemUseCase(
        MutationPlanner planner,
        IBackupStore backup,
        IRegistryMutationExecutor executor,
        IShellRefreshService shell,
        IClock clock)
    {
        _planner = planner;
        _backup = backup;
        _executor = executor;
        _shell = shell;
        _clock = clock;
    }

    public async Task<MutationReceipt> ExecuteAsync(
        ContextMenuItem item,
        MutationKind kind,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        // 1. Plan (throws MutationNotAllowedException for unsupported sources).
        var plan = kind == MutationKind.Disable
            ? _planner.CreateDisablePlan(item)
            : _planner.CreateEnablePlan(item);

        // 2. Capture + verify backup BEFORE any write.
        string backupPath;
        try
        {
            backupPath = await _backup.CaptureAsync(plan.OperationId, plan.Changes, cancellationToken);
        }
        catch (Exception ex)
        {
            return Failure(plan, applied: false, rolledBack: false,
                $"Backup capture failed before any change was made: {ex.Message}");
        }

        if (!await _backup.VerifyAsync(backupPath, cancellationToken))
        {
            return Failure(plan, applied: false, rolledBack: false,
                "Backup verification failed; refusing to mutate the registry.");
        }

        // 3. Apply.
        try
        {
            await _executor.ApplyAsync(plan.Changes, cancellationToken);
        }
        catch (Exception ex)
        {
            // Apply failed. Attempt restore to be safe, since partial writes are possible.
            var restored = await TryRestoreAsync(backupPath, cancellationToken);
            return Failure(plan, applied: false, rolledBack: restored,
                $"Apply failed: {ex.Message}" + (restored ? " (backup restored)" : " (ROLLBACK FAILED)"));
        }

        // 4. Verify by re-reading the mutated value.
        var expected = plan.Changes[0].AfterValue;
        string? actual;
        try
        {
            actual = await _executor.ReadValueAsync(
                plan.Changes[0].Location, plan.Changes[0].ValueName, cancellationToken);
        }
        catch (Exception ex)
        {
            var restored = await TryRestoreAsync(backupPath, cancellationToken);
            return Failure(plan, applied: true, rolledBack: restored,
                $"Post-apply verification read failed: {ex.Message}");
        }

        if (!string.Equals(actual, expected, StringComparison.Ordinal))
        {
            var restored = await TryRestoreAsync(backupPath, cancellationToken);
            return Failure(plan, applied: true, rolledBack: restored,
                "Post-apply value did not match the plan; rolled back.");
        }

        // 5. Success: notify shell (best-effort, non-fatal).
        try { await _shell.NotifyChangeAsync(cancellationToken); }
        catch { /* refresh is best-effort; do not fail a verified mutation */ }

        return new MutationReceipt
        {
            OperationId = plan.OperationId,
            Applied = true,
            Verified = true,
            RolledBack = false,
            CompletedAt = _clock.UtcNow
        };
    }

    private async Task<bool> TryRestoreAsync(string backupPath, CancellationToken ct)
    {
        try
        {
            await _backup.RestoreAsync(backupPath, ct);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private MutationReceipt Failure(MutationPlan plan, bool applied, bool rolledBack, string reason) => new()
    {
        OperationId = plan.OperationId,
        Applied = applied,
        Verified = false,
        RolledBack = rolledBack,
        FailureReason = reason,
        CompletedAt = _clock.UtcNow
    };
}
