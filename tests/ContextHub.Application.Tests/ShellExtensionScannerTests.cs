using ContextHub.Application;
using ContextHub.Application.Tests.Fakes;
using ContextHub.Domain;
using Xunit;

namespace ContextHub.Application.Tests;

public class ShellExtensionScannerTests
{
    [Fact]
    public void Discover_ReadsHandlerMetadata_WithoutMutationCapability()
    {
        var reg = new InMemoryRegistryGateway();
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"*\shellex\ContextMenuHandlers\7-Zip", "", "{23170F69-40C1-278A-1000-000100020000}");
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"CLSID\{23170F69-40C1-278A-1000-000100020000}", "", "7-Zip Shell Extension");

        var scanner = new ShellExtensionScanner(reg);
        var items = scanner.Discover();

        var item = Assert.Single(items);
        Assert.Equal("7-Zip Shell Extension", item.DisplayName);
        Assert.Equal(SourceKind.ComShellExtension, item.SourceKind);
        Assert.False(item.Capabilities.CanDisable);
        Assert.NotNull(item.Location.Clsid);
    }

    [Fact]
    public void Discover_FallsBackToHandlerName_WhenNoFriendlyName()
    {
        var reg = new InMemoryRegistryGateway();
        reg.CreateKey(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"Directory\shellex\ContextMenuHandlers\SomeHandler");

        var scanner = new ShellExtensionScanner(reg);
        var item = Assert.Single(scanner.Discover());
        Assert.Equal("SomeHandler", item.DisplayName);
    }

    [Fact]
    public void Discover_NeverProducesMutableItems()
    {
        var reg = new InMemoryRegistryGateway();
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"Drive\shellex\ContextMenuHandlers\X", "", "{abc}");
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"*\shellex\ContextMenuHandlers\Y", "", "{def}");

        var scanner = new ShellExtensionScanner(reg);
        var items = scanner.Discover();

        Assert.NotEmpty(items);
        Assert.All(items, i =>
        {
            Assert.False(i.Capabilities.CanDisable);
            Assert.False(i.Capabilities.CanRestore);
        });
    }
}
