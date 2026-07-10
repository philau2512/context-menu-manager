using ContextHub.Domain;

namespace ContextHub.Application;

/// <summary>
/// Thin, testable abstraction over the Windows registry. Every registry touch in
/// the system goes through this port, so scanning, mutation, and backup can all be
/// exercised against an in-memory registry in tests without touching the machine.
///
/// All key paths are relative to the hive. Implementations must respect the
/// requested <see cref="RegistryViewKind"/> and never merge 32/64-bit views.
/// </summary>
public interface IRegistryGateway
{
    bool KeyExists(RegistryHive hive, RegistryViewKind view, string keyPath);

    /// <summary>Immediate subkey names of a key. Empty if the key has none.</summary>
    IReadOnlyList<string> GetSubKeyNames(RegistryHive hive, RegistryViewKind view, string keyPath);

    /// <summary>Value names present on a key (empty name = default value).</summary>
    IReadOnlyList<string> GetValueNames(RegistryHive hive, RegistryViewKind view, string keyPath);

    /// <summary>Read a string value, or null if the value is absent.</summary>
    string? ReadValue(RegistryHive hive, RegistryViewKind view, string keyPath, string valueName);

    /// <summary>Create the key if needed and set a string value.</summary>
    void WriteValue(RegistryHive hive, RegistryViewKind view, string keyPath, string valueName, string value);

    /// <summary>Delete a value if present. No-op if absent.</summary>
    void DeleteValue(RegistryHive hive, RegistryViewKind view, string keyPath, string valueName);
}
