using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using ContextHub.Application;

namespace ContextHub.Infrastructure;

/// <summary>
/// Resolves localized indirect display strings into human-readable text using
/// SHLoadIndirectString. Handles both fully-qualified forms
/// (<c>@%SystemRoot%\system32\shell32.dll,-8506</c>) and the common bare-module form
/// (<c>@shell32.dll,-51601</c>) that SHLoadIndirectString cannot resolve on its own
/// because it has no directory: for those we retry against System32. Returns null
/// when nothing resolves, so the scanner falls back to the registry key name.
/// Read-only: it loads string resources, never code.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsIndirectStringResolver : IIndirectStringResolver
{
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    private static extern int SHLoadIndirectString(string pszSource, StringBuilder pszOutBuf, int cchOutBuf, IntPtr ppvReserved);

    public string? Resolve(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        if (!trimmed.StartsWith('@'))
            return null;

        // Try the value exactly as stored first.
        var direct = Load(trimmed);
        if (direct is not null)
            return direct;

        // Retry bare module names against System32/SysWOW64, e.g. "@shell32.dll,-51601".
        foreach (var candidate in QualifyBareModule(trimmed))
        {
            var resolved = Load(candidate);
            if (resolved is not null)
                return resolved;
        }

        return null;
    }

    /// <summary>
    /// For "@module.dll,-id" where module has no directory, yields fully-qualified
    /// candidates under System32 and SysWOW64. Yields nothing for already-qualified
    /// or env-var forms (those were already tried directly).
    /// </summary>
    private static IEnumerable<string> QualifyBareModule(string indirect)
    {
        var body = indirect[1..]; // drop leading '@'
        var comma = body.LastIndexOf(',');
        if (comma <= 0)
            yield break;

        var module = body[..comma].Trim();
        var resourcePart = body[comma..]; // includes the comma and id

        // Only handle bare module names (no path, no environment variable).
        if (module.Contains('\\') || module.Contains('/') || module.Contains('%') || module.Contains(':'))
            yield break;

        var windir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (string.IsNullOrEmpty(windir))
            yield break;

        yield return $"@{Path.Combine(windir, "system32", module)}{resourcePart}";
        yield return $"@{Path.Combine(windir, "SysWOW64", module)}{resourcePart}";
    }

    private static string? Load(string source)
    {
        try
        {
            var buffer = new StringBuilder(1024);
            var hr = SHLoadIndirectString(source, buffer, buffer.Capacity, IntPtr.Zero);
            if (hr != 0)
                return null;
            var result = buffer.ToString();
            return string.IsNullOrWhiteSpace(result) ? null : result;
        }
        catch
        {
            return null;
        }
    }
}
