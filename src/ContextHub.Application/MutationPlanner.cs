using ContextHub.Domain;

namespace ContextHub.Application;

/// <summary>Raised when a mutation is requested for an entry that cannot be mutated.</summary>
public sealed class MutationNotAllowedException : Exception
{
    public MutationNotAllowedException(string message) : base(message) { }
}

/// <summary>
/// Builds reversible <see cref="MutationPlan"/>s for static registry commands.
///
/// Disable strategy: set the well-known <c>LegacyDisable</c> value on the verb key,
/// which hides the verb from the classic context menu without deleting the command.
/// Enable removes that value. Both directions are fully reversible and never delete
/// the underlying command definition.
/// </summary>
public sealed class MutationPlanner
{
    public const string DisableMarkerValue = "LegacyDisable";

    private readonly IClock _clock;

    public MutationPlanner(IClock clock) => _clock = clock;

    public MutationPlan CreateDisablePlan(ContextMenuItem item) => Create(item, MutationKind.Disable);

    public MutationPlan CreateEnablePlan(ContextMenuItem item) => Create(item, MutationKind.Enable);

    private MutationPlan Create(ContextMenuItem item, MutationKind kind)
    {
        ArgumentNullException.ThrowIfNull(item);

        var wantDisable = kind == MutationKind.Disable;
        var capable = wantDisable ? item.Capabilities.CanDisable : item.Capabilities.CanRestore;
        if (!capable)
        {
            throw new MutationNotAllowedException(
                $"Entry '{item.DisplayName}' cannot be {(wantDisable ? "disabled" : "enabled")}: {item.Capabilities.Reason}");
        }

        var change = new RegistryValueChange
        {
            Location = item.Location,
            ValueName = DisableMarkerValue,
            // Before/After are resolved against the live registry at apply time by the
            // executor's precondition check; we express intent here.
            BeforeValue = wantDisable ? null : string.Empty,
            AfterValue = wantDisable ? string.Empty : null
        };

        var requiresElevation = item.Location.Hive is RegistryHive.LocalMachine or RegistryHive.ClassesRoot;

        var operationId = $"{kind}-{item.Id[..12]}-{_clock.UtcNow.ToUnixTimeMilliseconds()}";

        return new MutationPlan
        {
            OperationId = operationId,
            TargetItemId = item.Id,
            Kind = kind,
            Changes = new[] { change },
            RequiresElevation = requiresElevation,
            Validations = new[]
            {
                $"Source kind is {item.SourceKind} (mutation only allowed for static commands).",
                $"Reversible marker '{DisableMarkerValue}' strategy; command definition is never deleted."
            }
        };
    }
}
