using ContextHub.Domain;

namespace ContextHub.Application;

/// <summary>
/// Raw, unnormalized data produced by a scanner adapter before capability rules,
/// identity, and canonicalization are applied. Adapters only fill in what they read.
/// </summary>
public sealed record DiscoveredSource
{
    public required string DisplayName { get; init; }
    public required MenuTarget Targets { get; init; }
    public required SourceKind Kind { get; init; }
    public required SourceLocation Location { get; init; }
    public MenuCommand? Command { get; init; }
    public MenuState State { get; init; } = MenuState.Enabled;
    public TrustLevel Trust { get; init; } = TrustLevel.Unknown;
    public string? IconReference { get; init; }
    public string? Vendor { get; init; }
    public bool IsSeparator { get; init; }
    public bool SeparatorBefore { get; init; }
    public bool SeparatorAfter { get; init; }
    public string? Position { get; init; }
    public ParseConfidence Confidence { get; init; } = ParseConfidence.High;
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
}

/// <summary>
/// Turns raw <see cref="DiscoveredSource"/> data into a fully-formed, immutable
/// <see cref="ContextMenuItem"/>. This is the ONLY place identity and capabilities
/// are assigned, so the mutation guardrails cannot be bypassed by adapters.
/// </summary>
public static class MenuItemNormalizer
{
    public static ContextMenuItem Normalize(DiscoveredSource source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var id = SourceIdentity.Compute(source.Location, source.Kind);
        var canonical = Canonicalize(source.DisplayName);
        var capabilities = CapabilityPolicy.Evaluate(source.Kind, source.State, source.Confidence);

        return new ContextMenuItem
        {
            Id = id,
            DisplayName = source.DisplayName,
            CanonicalName = canonical,
            IconReference = source.IconReference,
            Targets = source.Targets,
            SourceKind = source.Kind,
            Location = source.Location,
            Command = source.Command,
            State = source.State,
            Trust = source.Trust,
            Capabilities = capabilities,
            Vendor = source.Vendor,
            IsSeparator = source.IsSeparator,
            SeparatorBefore = source.SeparatorBefore,
            SeparatorAfter = source.SeparatorAfter,
            Position = source.Position,
            Diagnostics = new MenuDiagnostics
            {
                Confidence = source.Confidence,
                Warnings = source.Warnings
            }
        };
    }

    private static string Canonicalize(string displayName)
    {
        var trimmed = (displayName ?? string.Empty).Trim().ToLowerInvariant();
        // Strip access-key ampersands used by Windows menus (e.g. "&Open" -> "open").
        return trimmed.Replace("&", string.Empty);
    }
}
