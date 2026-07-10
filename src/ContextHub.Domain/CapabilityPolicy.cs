namespace ContextHub.Domain;

/// <summary>
/// Central authority for deciding what ContextHub may do with an entry. This is
/// the single guardrail that guarantees dynamic / unsupported sources can never
/// be mutated, no matter what the rest of the system requests.
/// </summary>
public static class CapabilityPolicy
{
    /// <summary>
    /// Determine capabilities for a source. MVP only supports safe, reversible
    /// disable/enable on static registry commands with high parse confidence.
    /// </summary>
    public static MenuCapabilities Evaluate(
        SourceKind kind,
        MenuState state,
        ParseConfidence confidence)
    {
        if (kind != SourceKind.StaticRegistryCommand)
        {
            return MenuCapabilities.None(
                $"{kind} entries are dynamic or externally owned; ContextHub only " +
                "displays them and cannot safely modify them in this version.");
        }

        if (confidence == ParseConfidence.Low)
        {
            return new MenuCapabilities
            {
                CanPreview = true,
                CanDisable = false,
                CanRestore = false,
                CanRename = false,
                CanReorder = false,
                CanGroup = false,
                Reason = "Entry parsed with low confidence; mutation disabled to avoid data loss."
            };
        }

        if (state == MenuState.Unknown || state == MenuState.Unsupported)
        {
            return new MenuCapabilities
            {
                CanPreview = true,
                CanDisable = false,
                CanRestore = false,
                CanRename = false,
                CanReorder = false,
                CanGroup = false,
                Reason = $"Entry state is {state}; mutation disabled until state is resolved."
            };
        }

        // Static command, high/medium confidence, known state: safe to toggle.
        // Rename/reorder/group are deferred to v2 even though technically feasible.
        return new MenuCapabilities
        {
            CanPreview = true,
            CanDisable = true,
            CanRestore = true,
            CanRename = false,
            CanReorder = false,
            CanGroup = false,
            Reason = "Static registry command with a reversible enable/disable strategy."
        };
    }
}
