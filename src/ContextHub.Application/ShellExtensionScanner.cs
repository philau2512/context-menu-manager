using ContextHub.Domain;

namespace ContextHub.Application;

/// <summary>A shellex ContextMenuHandlers container to scan, and what it targets.</summary>
public sealed record ShellExtensionRoot
{
    public required RegistryHive Hive { get; init; }
    public required RegistryViewKind View { get; init; }
    public required string HandlersKeyPath { get; init; }
    public required MenuTarget Target { get; init; }
}

public static class ShellExtensionRoots
{
    public static IReadOnlyList<ShellExtensionRoot> Default(RegistryViewKind view = RegistryViewKind.Default) => new[]
    {
        new ShellExtensionRoot { Hive = RegistryHive.ClassesRoot, View = view, HandlersKeyPath = @"*\shellex\ContextMenuHandlers", Target = MenuTarget.AllFiles },
        new ShellExtensionRoot { Hive = RegistryHive.ClassesRoot, View = view, HandlersKeyPath = @"Directory\shellex\ContextMenuHandlers", Target = MenuTarget.Folder },
        new ShellExtensionRoot { Hive = RegistryHive.ClassesRoot, View = view, HandlersKeyPath = @"Directory\Background\shellex\ContextMenuHandlers", Target = MenuTarget.DirectoryBackground },
        new ShellExtensionRoot { Hive = RegistryHive.ClassesRoot, View = view, HandlersKeyPath = @"Drive\shellex\ContextMenuHandlers", Target = MenuTarget.Drive }
    };
}

/// <summary>
/// Discovers COM context menu handlers by reading registry metadata ONLY. It never
/// loads a shell extension DLL into the process. Discovered handlers are surfaced
/// as <see cref="SourceKind.ComShellExtension"/> entries with no mutation capability,
/// because their menu output is produced dynamically by third-party code.
/// </summary>
public sealed class ShellExtensionScanner
{
    private readonly IRegistryGateway _registry;
    private readonly IReadOnlyList<ShellExtensionRoot> _roots;

    public ShellExtensionScanner(IRegistryGateway registry, IReadOnlyList<ShellExtensionRoot>? roots = null)
    {
        _registry = registry;
        _roots = roots ?? ShellExtensionRoots.Default();
    }

    public IReadOnlyList<ContextMenuItem> Discover(CancellationToken cancellationToken = default)
    {
        var items = new List<ContextMenuItem>();

        foreach (var root in _roots)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!_registry.KeyExists(root.Hive, root.View, root.HandlersKeyPath))
                continue;

            foreach (var handler in _registry.GetSubKeyNames(root.Hive, root.View, root.HandlersKeyPath))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var handlerKey = $"{root.HandlersKeyPath}\\{handler}";

                // The default value is usually the CLSID (or the handler's ProgID/CLSID).
                var clsid = _registry.ReadValue(root.Hive, root.View, handlerKey, string.Empty) ?? handler;
                var friendly = ResolveFriendlyName(clsid) ?? handler;

                var discovered = new DiscoveredSource
                {
                    DisplayName = friendly,
                    Targets = root.Target,
                    Kind = SourceKind.ComShellExtension,
                    Location = new SourceLocation
                    {
                        Hive = root.Hive,
                        View = root.View,
                        KeyPath = handlerKey,
                        Clsid = clsid
                    },
                    State = MenuState.Unknown,
                    Trust = TrustLevel.Unknown,
                    Confidence = ParseConfidence.Medium,
                    Warnings = new[] { "COM handler output is dynamic; ContextHub shows metadata only." }
                };

                items.Add(MenuItemNormalizer.Normalize(discovered));
            }
        }

        return items;
    }

    private string? ResolveFriendlyName(string clsid)
    {
        if (string.IsNullOrWhiteSpace(clsid) || !clsid.StartsWith('{'))
            return null;
        var clsidKey = $@"CLSID\{clsid}";
        return _registry.ReadValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, clsidKey, string.Empty);
    }
}
