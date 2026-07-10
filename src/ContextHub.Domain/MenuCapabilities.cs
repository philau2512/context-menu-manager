namespace ContextHub.Domain;

/// <summary>
/// What operations ContextHub can safely perform on a given entry. Unsupported
/// sources (e.g. dynamic COM handlers) must never advertise mutation capability.
/// </summary>
public sealed record MenuCapabilities
{
    public bool CanPreview { get; init; }
    public bool CanDisable { get; init; }
    public bool CanRestore { get; init; }
    public bool CanRename { get; init; }
    public bool CanReorder { get; init; }
    public bool CanGroup { get; init; }

    /// <summary>Human-readable reason describing why mutation is or isn't allowed.</summary>
    public required string Reason { get; init; }

    public static MenuCapabilities None(string reason) => new()
    {
        CanPreview = false,
        CanDisable = false,
        CanRestore = false,
        CanRename = false,
        CanReorder = false,
        CanGroup = false,
        Reason = reason
    };
}

/// <summary>Scan-time diagnostics attached to a discovered entry.</summary>
public sealed record MenuDiagnostics
{
    public ParseConfidence Confidence { get; init; } = ParseConfidence.High;
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();

    public static MenuDiagnostics Clean => new();
}
