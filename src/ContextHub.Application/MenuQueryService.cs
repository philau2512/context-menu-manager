using ContextHub.Domain;

namespace ContextHub.Application;

/// <summary>Filter criteria for querying discovered menu entries.</summary>
public sealed record MenuFilter
{
    public string? SearchText { get; init; }
    public MenuTarget? Target { get; init; }
    public SourceKind? SourceKind { get; init; }
    public MenuState? State { get; init; }
    public TrustLevel? Trust { get; init; }
    public bool IncludeSeparators { get; init; }

    public static MenuFilter Empty => new();
}

/// <summary>
/// Pure, deterministic search and filter over a snapshot. No I/O. Search matches
/// the canonical name and display name case-insensitively as a substring.
/// </summary>
public sealed class MenuQueryService
{
    public IReadOnlyList<ContextMenuItem> Query(
        IReadOnlyList<ContextMenuItem> items,
        MenuFilter filter)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(filter);

        IEnumerable<ContextMenuItem> result = items;

        if (!filter.IncludeSeparators)
            result = result.Where(i => !i.IsSeparator);

        if (filter.Target is { } target && target != MenuTarget.None)
            result = result.Where(i => (i.Targets & target) == target);

        if (filter.SourceKind is { } kind)
            result = result.Where(i => i.SourceKind == kind);

        if (filter.State is { } state)
            result = result.Where(i => i.State == state);

        if (filter.Trust is { } trust)
            result = result.Where(i => i.Trust == trust);

        if (!string.IsNullOrWhiteSpace(filter.SearchText))
        {
            var needle = filter.SearchText.Trim().ToLowerInvariant();
            result = result.Where(i =>
                i.CanonicalName.Contains(needle, StringComparison.Ordinal) ||
                i.DisplayName.Contains(needle, StringComparison.OrdinalIgnoreCase));
        }

        return result
            .OrderBy(i => i.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(i => i.Id, StringComparer.Ordinal)
            .ToList();
    }
}
