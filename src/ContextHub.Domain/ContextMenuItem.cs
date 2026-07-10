namespace ContextHub.Domain;

/// <summary>
/// Unified, immutable representation of a single context menu entry regardless of
/// whether it originates from a static registry command, a COM shell extension,
/// or an IExplorerCommand handler.
/// </summary>
public sealed record ContextMenuItem
{
    /// <summary>Deterministic identity derived from source location and kind.</summary>
    public required string Id { get; init; }

    public required string DisplayName { get; init; }

    /// <summary>Normalized name used for search/matching (lowercased, trimmed).</summary>
    public required string CanonicalName { get; init; }

    /// <summary>Icon reference (registry icon string or extracted resource id). Optional.</summary>
    public string? IconReference { get; init; }

    public required MenuTarget Targets { get; init; }
    public required SourceKind SourceKind { get; init; }
    public required SourceLocation Location { get; init; }

    /// <summary>Command for static registry entries; null for dynamic handlers.</summary>
    public MenuCommand? Command { get; init; }

    public required MenuState State { get; init; }
    public required TrustLevel Trust { get; init; }
    public required MenuCapabilities Capabilities { get; init; }
    public MenuDiagnostics Diagnostics { get; init; } = MenuDiagnostics.Clean;

    /// <summary>Vendor/company name when resolvable.</summary>
    public string? Vendor { get; init; }

    /// <summary>True when the entry is a separator rather than an actionable item.</summary>
    public bool IsSeparator { get; init; }

    /// <summary>Explorer draws a divider line above this entry (SeparatorBefore / CommandFlags).</summary>
    public bool SeparatorBefore { get; init; }

    /// <summary>Explorer draws a divider line below this entry (SeparatorAfter / CommandFlags).</summary>
    public bool SeparatorAfter { get; init; }

    /// <summary>Explorer pinning: Top, Bottom, or unset (middle). Drives group ordering.</summary>
    public string? Position { get; init; }
}
