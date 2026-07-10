namespace ContextHub.Domain;

/// <summary>Immutable result of a discovery scan.</summary>
public sealed record RegistrySnapshot
{
    public required DateTimeOffset CapturedAt { get; init; }
    public required string OsBuild { get; init; }
    public required string Architecture { get; init; }
    public required IReadOnlyList<ContextMenuItem> Items { get; init; }

    /// <summary>True when the scan could not read every requested root.</summary>
    public bool IsPartial { get; init; }

    public IReadOnlyList<string> ScanWarnings { get; init; } = Array.Empty<string>();
}
