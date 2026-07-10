using ContextHub.Domain;
using ContextHub.Infrastructure;
using Xunit;

namespace ContextHub.Infrastructure.Tests;

/// <summary>
/// Integration tests against the real registry. All writes go to a disposable key
/// under HKCU so no elevation is needed and the machine is never left dirty.
/// </summary>
public sealed class WindowsRegistryGatewayTests : IDisposable
{
    private readonly WindowsRegistryGateway _gateway = new();
    private readonly string _testRoot = $@"Software\ContextHubTests\{Guid.NewGuid():N}";

    private void Cleanup()
    {
        try
        {
            using var hkcu = Microsoft.Win32.Registry.CurrentUser;
            hkcu.DeleteSubKeyTree(@"Software\ContextHubTests", throwOnMissingSubKey: false);
        }
        catch { /* best effort */ }
    }

    public WindowsRegistryGatewayTests() => Cleanup();
    public void Dispose() => Cleanup();

    [Fact]
    public void Write_Read_RoundTrips()
    {
        _gateway.WriteValue(RegistryHive.CurrentUser, RegistryViewKind.Default, _testRoot, "Label", "Hello");
        var value = _gateway.ReadValue(RegistryHive.CurrentUser, RegistryViewKind.Default, _testRoot, "Label");
        Assert.Equal("Hello", value);
    }

    [Fact]
    public void KeyExists_ReflectsReality()
    {
        Assert.False(_gateway.KeyExists(RegistryHive.CurrentUser, RegistryViewKind.Default, _testRoot));
        _gateway.WriteValue(RegistryHive.CurrentUser, RegistryViewKind.Default, _testRoot, "X", "1");
        Assert.True(_gateway.KeyExists(RegistryHive.CurrentUser, RegistryViewKind.Default, _testRoot));
    }

    [Fact]
    public void DeleteValue_RemovesIt_AndIsIdempotent()
    {
        _gateway.WriteValue(RegistryHive.CurrentUser, RegistryViewKind.Default, _testRoot, "Temp", "v");
        _gateway.DeleteValue(RegistryHive.CurrentUser, RegistryViewKind.Default, _testRoot, "Temp");
        Assert.Null(_gateway.ReadValue(RegistryHive.CurrentUser, RegistryViewKind.Default, _testRoot, "Temp"));
        // Deleting again must not throw.
        _gateway.DeleteValue(RegistryHive.CurrentUser, RegistryViewKind.Default, _testRoot, "Temp");
    }

    [Fact]
    public void GetSubKeyNames_ListsChildren()
    {
        _gateway.WriteValue(RegistryHive.CurrentUser, RegistryViewKind.Default, _testRoot + @"\A", "", "1");
        _gateway.WriteValue(RegistryHive.CurrentUser, RegistryViewKind.Default, _testRoot + @"\B", "", "2");
        var names = _gateway.GetSubKeyNames(RegistryHive.CurrentUser, RegistryViewKind.Default, _testRoot);
        Assert.Contains("A", names);
        Assert.Contains("B", names);
    }

    [Fact]
    public void ReadValue_MissingKey_ReturnsNull()
    {
        var value = _gateway.ReadValue(RegistryHive.CurrentUser, RegistryViewKind.Default, _testRoot + @"\Nope", "X");
        Assert.Null(value);
    }
}
