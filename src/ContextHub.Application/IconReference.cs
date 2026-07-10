namespace ContextHub.Application;

/// <summary>A parsed icon reference: a file path and an index/resource id within it.</summary>
public sealed record IconLocation
{
    public required string Path { get; init; }

    /// <summary>Positive index or negative resource id. 0 when unspecified.</summary>
    public int Index { get; init; }
}

/// <summary>
/// Parses registry icon reference strings into a file path + index. Handles the
/// common Windows forms: <c>"C:\app.exe,0"</c>, <c>"C:\app.exe,-101"</c>,
/// <c>"C:\thing.ico"</c>, and quoted paths. Pure and testable; environment-variable
/// expansion and the actual extraction happen in the infrastructure layer.
/// </summary>
public static class IconReferenceParser
{
    public static IconLocation? Parse(string? reference)
    {
        if (string.IsNullOrWhiteSpace(reference))
            return null;

        var text = reference.Trim();

        // Quoted path form: "C:\Program Files\app.exe",0
        if (text.StartsWith('"'))
        {
            var end = text.IndexOf('"', 1);
            if (end < 0)
                return null;
            var path = text.Substring(1, end - 1);
            var rest = text[(end + 1)..].TrimStart(',', ' ');
            return new IconLocation { Path = path, Index = ParseIndex(rest) };
        }

        // Unquoted: split on the LAST comma so paths with commas are unlikely to break.
        var comma = text.LastIndexOf(',');
        if (comma < 0)
            return new IconLocation { Path = text, Index = 0 };

        var candidatePath = text[..comma].Trim();
        var candidateIndex = text[(comma + 1)..].Trim();

        // Only treat the tail as an index if it is actually numeric; otherwise the
        // comma was part of the path.
        if (int.TryParse(candidateIndex, out var idx))
            return new IconLocation { Path = candidatePath, Index = idx };

        return new IconLocation { Path = text, Index = 0 };
    }

    private static int ParseIndex(string s) => int.TryParse(s.Trim(), out var i) ? i : 0;
}

/// <summary>
/// Resolves Windows indirect/localized display strings of the form
/// <c>@C:\path\file.dll,-1234</c> into their human-readable text (via
/// SHLoadIndirectString in the infrastructure layer). Returns null when the value
/// is not an indirect string or cannot be resolved, so callers fall back to the raw
/// value or the key name.
/// </summary>
public interface IIndirectStringResolver
{
    string? Resolve(string? value);
}

/// <summary>
/// Extracts a small icon image (as PNG bytes) for a given icon reference or
/// executable path. Implemented in the infrastructure layer using Windows APIs.
/// Returns null when no icon can be resolved.
/// </summary>
public interface IIconImageProvider
{
    /// <summary>
    /// Resolve an icon for the entry. <paramref name="iconReference"/> is the registry
    /// Icon value (may be null); <paramref name="executablePath"/> is the parsed command
    /// executable used as a fallback. Returns PNG bytes or null.
    /// </summary>
    byte[]? GetIconPng(string? iconReference, string? executablePath);
}
