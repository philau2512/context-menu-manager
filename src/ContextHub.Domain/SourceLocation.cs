namespace ContextHub.Domain;

/// <summary>
/// Immutable provenance for a discovered menu source. Hive + view + key path
/// together uniquely locate an entry; 32/64-bit views are never merged.
/// </summary>
public sealed record SourceLocation
{
    public required RegistryHive Hive { get; init; }
    public required RegistryViewKind View { get; init; }

    /// <summary>Full registry key path relative to the hive, e.g. "Directory\\shell\\Cursor".</summary>
    public required string KeyPath { get; init; }

    /// <summary>COM CLSID for shell extensions / IExplorerCommand, if applicable.</summary>
    public string? Clsid { get; init; }

    public override string ToString()
    {
        var view = View == RegistryViewKind.Default ? string.Empty : $" [{View}]";
        var clsid = string.IsNullOrEmpty(Clsid) ? string.Empty : $" {{{Clsid}}}";
        return $"{Hive}\\{KeyPath}{view}{clsid}";
    }
}
