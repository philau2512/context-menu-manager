using ContextHub.Domain;

namespace ContextHub.Application;

/// <summary>
/// Guards which registry locations a privileged operation may touch. The elevated
/// helper trusts nothing from the caller except a typed operation, and even then
/// only applies it when every change targets an allowlisted shell container and the
/// only value being written is the reversible disable marker.
///
/// This is the last line of defense against a compromised or buggy caller trying to
/// use elevation to write arbitrary registry keys.
/// </summary>
public static class RegistryKeyAllowlist
{
    // Static shell verb containers we manage. A key is allowed if it sits under one
    // of these paths (case-insensitive), regardless of hive.
    private static readonly string[] AllowedContainerFragments =
    {
        @"\shell\",
        @"\directory\background\shell\",
        @"\desktopbackground\shell\"
    };

    /// <summary>True when the key path is a static shell verb location we may modify.</summary>
    public static bool IsAllowedKey(string keyPath)
    {
        if (string.IsNullOrWhiteSpace(keyPath))
            return false;

        // Normalize separators and casing; wrap with separators so fragment match is anchored.
        var normalized = "\\" + keyPath.Trim().Replace('/', '\\').Trim('\\').ToLowerInvariant() + "\\";

        // Reject traversal and shellex (COM) handlers outright.
        if (normalized.Contains("..") || normalized.Contains(@"\shellex\"))
            return false;

        return AllowedContainerFragments.Any(f => normalized.Contains(f));
    }

    /// <summary>
    /// Validates an entire change set for a privileged apply. Every change must target
    /// an allowlisted key and only write/remove the reversible disable marker.
    /// </summary>
    public static bool IsAllowedChangeSet(IReadOnlyList<RegistryValueChange> changes)
    {
        if (changes is null || changes.Count == 0)
            return false;

        foreach (var change in changes)
        {
            if (!IsAllowedKey(change.Location.KeyPath))
                return false;

            if (!string.Equals(change.ValueName, MutationPlanner.DisableMarkerValue, StringComparison.Ordinal))
                return false;
        }
        return true;
    }
}
