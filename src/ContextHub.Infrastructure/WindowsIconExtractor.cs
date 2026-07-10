using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using ContextHub.Application;

namespace ContextHub.Infrastructure;

/// <summary>
/// Extracts real icons from executables, DLLs, and .ico files using Windows shell
/// APIs, returning PNG bytes for the UI. Falls back through: explicit icon reference
/// -&gt; command executable -&gt; associated icon. Any failure returns null so the UI can
/// draw its letter-badge placeholder instead.
///
/// This never executes the target; it only reads icon resources from the file.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsIconExtractor : IIconImageProvider
{
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconEx(string lpszFile, int nIconIndex, IntPtr[]? phiconLarge, IntPtr[]? phiconSmall, uint nIcons);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public byte[]? GetIconPng(string? iconReference, string? executablePath)
    {
        // 1. Explicit icon reference from the registry (path,index).
        var parsed = IconReferenceParser.Parse(iconReference);
        if (parsed is not null)
        {
            var png = TryExtract(Expand(parsed.Path), parsed.Index);
            if (png is not null)
                return png;
        }

        // 2. Fall back to the command's executable, index 0.
        if (!string.IsNullOrWhiteSpace(executablePath))
        {
            var png = TryExtract(Expand(executablePath), 0)
                      ?? TryAssociated(Expand(executablePath));
            if (png is not null)
                return png;
        }

        return null;
    }

    private static string Expand(string path) =>
        Environment.ExpandEnvironmentVariables(path).Trim().Trim('"');

    private static byte[]? TryExtract(string path, int index)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return null;

        var large = new IntPtr[1];
        var small = new IntPtr[1];
        // Negative index means "by resource id"; ExtractIconEx handles it directly.
        var extracted = ExtractIconEx(path, index, large, small, 1);
        if (extracted == 0 || (large[0] == IntPtr.Zero && small[0] == IntPtr.Zero))
            return null;

        var handle = large[0] != IntPtr.Zero ? large[0] : small[0];
        try
        {
            return HIconToPng(handle);
        }
        finally
        {
            if (large[0] != IntPtr.Zero) DestroyIcon(large[0]);
            if (small[0] != IntPtr.Zero) DestroyIcon(small[0]);
        }
    }

    private static byte[]? TryAssociated(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return null;
        try
        {
            using var icon = Icon.ExtractAssociatedIcon(path);
            if (icon is null)
                return null;
            using var bmp = icon.ToBitmap();
            return BitmapToPng(bmp);
        }
        catch
        {
            return null;
        }
    }

    private static byte[]? HIconToPng(IntPtr hIcon)
    {
        try
        {
            using var icon = Icon.FromHandle(hIcon);
            using var bmp = icon.ToBitmap();
            return BitmapToPng(bmp);
        }
        catch
        {
            return null;
        }
    }

    private static byte[] BitmapToPng(Bitmap bmp)
    {
        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }
}
