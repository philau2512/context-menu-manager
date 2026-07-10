using ContextHub.Application;
using ContextHub.Domain;

namespace ContextHub.Application.Tests.Fakes;

/// <summary>
/// A fully in-memory registry that mirrors Windows semantics closely enough for
/// testing: case-insensitive key/value names, independent 32/64-bit views, and
/// hierarchical subkeys. Optional fault hooks let tests inject failures.
/// </summary>
public sealed class InMemoryRegistryGateway : IRegistryGateway
{
    private sealed class Node
    {
        public Dictionary<string, Node> Children { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, string> Values { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private readonly Dictionary<(RegistryHive, RegistryViewKind), Node> _roots = new();

    /// <summary>Optional hook invoked before every write. Throw to simulate failures.</summary>
    public Action<string>? BeforeWrite { get; set; }

    /// <summary>Optional hook invoked before every read. Throw to simulate access denied.</summary>
    public Action<string>? BeforeRead { get; set; }

    private Node Root(RegistryHive hive, RegistryViewKind view)
    {
        if (!_roots.TryGetValue((hive, view), out var node))
        {
            node = new Node();
            _roots[(hive, view)] = node;
        }
        return node;
    }

    private static string[] Segments(string keyPath) =>
        keyPath.Split('\\', StringSplitOptions.RemoveEmptyEntries);

    private Node? Find(RegistryHive hive, RegistryViewKind view, string keyPath)
    {
        var node = Root(hive, view);
        foreach (var seg in Segments(keyPath))
        {
            if (!node.Children.TryGetValue(seg, out var child))
                return null;
            node = child;
        }
        return node;
    }

    private Node GetOrCreate(RegistryHive hive, RegistryViewKind view, string keyPath)
    {
        var node = Root(hive, view);
        foreach (var seg in Segments(keyPath))
        {
            if (!node.Children.TryGetValue(seg, out var child))
            {
                child = new Node();
                node.Children[seg] = child;
            }
            node = child;
        }
        return node;
    }

    // ---- Test authoring helpers ----
    public InMemoryRegistryGateway CreateKey(RegistryHive hive, RegistryViewKind view, string keyPath)
    {
        GetOrCreate(hive, view, keyPath);
        return this;
    }

    public InMemoryRegistryGateway SetValue(RegistryHive hive, RegistryViewKind view, string keyPath, string valueName, string value)
    {
        GetOrCreate(hive, view, keyPath).Values[valueName] = value;
        return this;
    }

    // ---- IRegistryGateway ----
    public bool KeyExists(RegistryHive hive, RegistryViewKind view, string keyPath) =>
        Find(hive, view, keyPath) is not null;

    public IReadOnlyList<string> GetSubKeyNames(RegistryHive hive, RegistryViewKind view, string keyPath) =>
        Find(hive, view, keyPath)?.Children.Keys.ToList() ?? new List<string>();

    public IReadOnlyList<string> GetValueNames(RegistryHive hive, RegistryViewKind view, string keyPath) =>
        Find(hive, view, keyPath)?.Values.Keys.ToList() ?? new List<string>();

    public string? ReadValue(RegistryHive hive, RegistryViewKind view, string keyPath, string valueName)
    {
        BeforeRead?.Invoke($"{hive}\\{keyPath}\\{valueName}");
        var node = Find(hive, view, keyPath);
        if (node is null)
            return null;
        return node.Values.TryGetValue(valueName, out var v) ? v : null;
    }

    public void WriteValue(RegistryHive hive, RegistryViewKind view, string keyPath, string valueName, string value)
    {
        BeforeWrite?.Invoke($"{hive}\\{keyPath}\\{valueName}");
        GetOrCreate(hive, view, keyPath).Values[valueName] = value;
    }

    public void DeleteValue(RegistryHive hive, RegistryViewKind view, string keyPath, string valueName)
    {
        BeforeWrite?.Invoke($"{hive}\\{keyPath}\\{valueName}");
        Find(hive, view, keyPath)?.Values.Remove(valueName);
    }

    /// <summary>Snapshot of a single value used by recovery tests to assert exact restoration.</summary>
    public (bool Existed, string? Value) Peek(RegistryHive hive, RegistryViewKind view, string keyPath, string valueName)
    {
        var node = Find(hive, view, keyPath);
        if (node is null || !node.Values.TryGetValue(valueName, out var v))
            return (false, null);
        return (true, v);
    }
}
