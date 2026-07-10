using ContextHub.Domain;

namespace ContextHub.Application;

/// <summary>
/// Collapses entries that represent the SAME logical context-menu item seen through
/// more than one registry view. On 64-bit Windows the 32-bit registry view falls
/// back to the 64-bit definitions for keys that have no 32-bit-specific entry, so a
/// naive scan of both views double-counts almost everything. Explorer only ever
/// shows one, so ContextHub must too.
///
/// Two entries are considered the same logical item when they share hive, source
/// kind, CLSID, and the view-agnostic key path (case-insensitive, Windows registry
/// semantics). When a 32-bit entry has a genuinely different command, it is kept
/// because it is a real, distinct entry.
/// </summary>
public static class MenuDeduplicator
{
    public static IReadOnlyList<ContextMenuItem> Collapse(IReadOnlyList<ContextMenuItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);

        var seen = new Dictionary<string, ContextMenuItem>(StringComparer.Ordinal);
        var order = new List<string>();

        foreach (var item in items)
        {
            var key = LogicalKey(item);

            if (!seen.TryGetValue(key, out var existing))
            {
                seen[key] = item;
                order.Add(key);
                continue;
            }

            // Same logical location seen again. Prefer the default-view entry so its
            // provenance is the canonical one shown to the user.
            if (existing.Location.View != RegistryViewKind.Default &&
                item.Location.View == RegistryViewKind.Default)
            {
                seen[key] = item;
            }
        }

        return order.Select(k => seen[k]).ToList();
    }

    private static string LogicalKey(ContextMenuItem item)
    {
        var path = item.Location.KeyPath.Trim().TrimEnd('\\').ToUpperInvariant();
        var clsid = (item.Location.Clsid ?? string.Empty).ToUpperInvariant();
        var command = (item.Command?.RawCommandLine ?? string.Empty).Trim().ToUpperInvariant();

        // Include the command so a genuinely different 32-bit command is not lost.
        return string.Join('\u001f', item.SourceKind, item.Location.Hive, path, clsid, command);
    }
}
