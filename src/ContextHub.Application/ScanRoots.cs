using ContextHub.Domain;

namespace ContextHub.Application;

/// <summary>A registry location to scan for static shell verbs, and what it targets.</summary>
public sealed record ScanRoot
{
    public required RegistryHive Hive { get; init; }
    public required RegistryViewKind View { get; init; }
    public required string ShellKeyPath { get; init; }
    public required MenuTarget Target { get; init; }
}

/// <summary>
/// The canonical set of classic (static) shell verb containers ContextHub scans.
/// These cover the SRS scope: file, folder, directory background, drive, desktop.
/// </summary>
public static class ScanRoots
{
    public static IReadOnlyList<ScanRoot> Default(RegistryViewKind view = RegistryViewKind.Default) => new[]
    {
        // Files: right-clicking any file merges verbs from these three containers.
        new ScanRoot { Hive = RegistryHive.ClassesRoot, View = view, ShellKeyPath = @"*\shell", Target = MenuTarget.AllFiles },
        new ScanRoot { Hive = RegistryHive.ClassesRoot, View = view, ShellKeyPath = @"AllFilesystemObjects\shell", Target = MenuTarget.AllFiles },
        new ScanRoot { Hive = RegistryHive.ClassesRoot, View = view, ShellKeyPath = @"SystemFileAssociations\*\shell", Target = MenuTarget.AllFiles },

        // Folders.
        new ScanRoot { Hive = RegistryHive.ClassesRoot, View = view, ShellKeyPath = @"Directory\shell", Target = MenuTarget.Folder },
        new ScanRoot { Hive = RegistryHive.ClassesRoot, View = view, ShellKeyPath = @"Folder\shell", Target = MenuTarget.Folder },

        // Folder background (right-click empty space inside a folder).
        new ScanRoot { Hive = RegistryHive.ClassesRoot, View = view, ShellKeyPath = @"Directory\Background\shell", Target = MenuTarget.DirectoryBackground },

        // Drives.
        new ScanRoot { Hive = RegistryHive.ClassesRoot, View = view, ShellKeyPath = @"Drive\shell", Target = MenuTarget.Drive },

        // Desktop background.
        new ScanRoot { Hive = RegistryHive.ClassesRoot, View = view, ShellKeyPath = @"DesktopBackground\shell", Target = MenuTarget.Desktop }
    };
}
