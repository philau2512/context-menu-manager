using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Principal;
using ContextHub.Application;

namespace ContextHub.Infrastructure;

/// <summary>System clock.</summary>
public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}

/// <summary>Reports OS build, architecture, and elevation state.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsSystemInfoProvider : ISystemInfoProvider
{
    public string OsBuild => Environment.OSVersion.Version.ToString();

    public string Architecture => RuntimeInformation.OSArchitecture.ToString();

    public bool IsElevated
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
    }
}

/// <summary>
/// Notifies the Windows shell of association changes and can restart Explorer.
/// SHChangeNotify with SHCNE_ASSOCCHANGED is the supported, non-destructive way to
/// ask Explorer to refresh; restarting Explorer is only offered as a user-initiated
/// fallback.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsShellRefreshService : IShellRefreshService
{
    private const int SHCNE_ASSOCCHANGED = 0x08000000;
    private const uint SHCNF_IDLIST = 0x0000;

    [DllImport("shell32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern void SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

    public Task NotifyChangeAsync(CancellationToken cancellationToken = default)
    {
        SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, IntPtr.Zero, IntPtr.Zero);
        return Task.CompletedTask;
    }

    public Task RestartExplorerAsync(CancellationToken cancellationToken = default)
    {
        foreach (var process in Process.GetProcessesByName("explorer"))
        {
            try { process.Kill(); }
            catch { /* best-effort */ }
            finally { process.Dispose(); }
        }
        // Explorer relaunches itself via the shell; start it explicitly to be safe.
        try { Process.Start("explorer.exe"); }
        catch { /* if the shell already respawned it, ignore */ }
        return Task.CompletedTask;
    }
}
