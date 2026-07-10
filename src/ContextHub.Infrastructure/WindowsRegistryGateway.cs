using System.Runtime.Versioning;
using ContextHub.Application;
using Microsoft.Win32;
using DomainHive = ContextHub.Domain.RegistryHive;
using DomainView = ContextHub.Domain.RegistryViewKind;

namespace ContextHub.Infrastructure;

/// <summary>
/// Real Windows registry implementation of <see cref="IRegistryGateway"/>. Honors
/// the requested 32/64-bit view and never merges them. Read paths do not require
/// elevation; HKLM writes will throw <see cref="UnauthorizedAccessException"/> when
/// the process is not elevated, which the use case surfaces as a failed mutation.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsRegistryGateway : IRegistryGateway
{
    public bool KeyExists(DomainHive hive, DomainView view, string keyPath)
    {
        using var baseKey = OpenBase(hive, view);
        using var key = baseKey.OpenSubKey(keyPath, writable: false);
        return key is not null;
    }

    public IReadOnlyList<string> GetSubKeyNames(DomainHive hive, DomainView view, string keyPath)
    {
        using var baseKey = OpenBase(hive, view);
        using var key = baseKey.OpenSubKey(keyPath, writable: false);
        return key?.GetSubKeyNames() ?? Array.Empty<string>();
    }

    public IReadOnlyList<string> GetValueNames(DomainHive hive, DomainView view, string keyPath)
    {
        using var baseKey = OpenBase(hive, view);
        using var key = baseKey.OpenSubKey(keyPath, writable: false);
        return key?.GetValueNames() ?? Array.Empty<string>();
    }

    public string? ReadValue(DomainHive hive, DomainView view, string keyPath, string valueName)
    {
        using var baseKey = OpenBase(hive, view);
        using var key = baseKey.OpenSubKey(keyPath, writable: false);
        if (key is null)
            return null;
        var value = key.GetValue(valueName, defaultValue: null);
        return value?.ToString();
    }

    public void WriteValue(DomainHive hive, DomainView view, string keyPath, string valueName, string value)
    {
        using var baseKey = OpenBase(hive, view);
        using var key = baseKey.CreateSubKey(keyPath, writable: true);
        if (key is null)
            throw new InvalidOperationException($"Unable to open or create key: {keyPath}");
        key.SetValue(valueName, value, RegistryValueKind.String);
    }

    public void DeleteValue(DomainHive hive, DomainView view, string keyPath, string valueName)
    {
        using var baseKey = OpenBase(hive, view);
        using var key = baseKey.OpenSubKey(keyPath, writable: true);
        if (key is null)
            return;
        var names = key.GetValueNames();
        if (names.Any(n => string.Equals(n, valueName, StringComparison.OrdinalIgnoreCase)))
            key.DeleteValue(valueName, throwOnMissingValue: false);
    }

    private static RegistryKey OpenBase(DomainHive hive, DomainView view)
    {
        var winHive = hive switch
        {
            DomainHive.ClassesRoot => Microsoft.Win32.RegistryHive.ClassesRoot,
            DomainHive.CurrentUser => Microsoft.Win32.RegistryHive.CurrentUser,
            DomainHive.LocalMachine => Microsoft.Win32.RegistryHive.LocalMachine,
            _ => throw new ArgumentOutOfRangeException(nameof(hive))
        };

        var winView = view switch
        {
            DomainView.Registry32 => RegistryView.Registry32,
            DomainView.Registry64 => RegistryView.Registry64,
            _ => RegistryView.Default
        };

        return RegistryKey.OpenBaseKey(winHive, winView);
    }
}
