using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using ContextHub.Application;

namespace ContextHub.Infrastructure;

/// <summary>
/// Resolves localized indirect display strings (e.g. <c>@%SystemRoot%\system32\shell32.dll,-8506</c>)
/// into human-readable text using SHLoadIndirectString. Returns null when the value
/// is not an indirect string or cannot be resolved, so the scanner falls back to the
/// raw value or the registry key name. Read-only: it loads string resources, never code.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsIndirectStringResolver : IIndirectStringResolver
{
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    private static extern int SHLoadIndirectString(string pszSource, StringBuilder pszOutBuf, int cchOutBuf, IntPtr ppvReserved);

    public string? Resolve(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || !value.TrimStart().StartsWith('@'))
            return null;

        try
        {
            var buffer = new StringBuilder(1024);
            var hr = SHLoadIndirectString(value.Trim(), buffer, buffer.Capacity, IntPtr.Zero);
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
