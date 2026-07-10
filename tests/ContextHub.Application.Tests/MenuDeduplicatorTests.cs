using ContextHub.Application;
using ContextHub.Domain;
using Xunit;

namespace ContextHub.Application.Tests;

public class MenuDeduplicatorTests
{
    private static ContextMenuItem Item(
        string keyPath,
        RegistryViewKind view,
        string display = "Open with Cursor",
        string? command = "cursor.exe %1",
        SourceKind kind = SourceKind.StaticRegistryCommand,
        string? clsid = null)
    {
        return MenuItemNormalizer.Normalize(new DiscoveredSource
        {
            DisplayName = display,
            Targets = MenuTarget.Folder,
            Kind = kind,
            Location = new SourceLocation { Hive = RegistryHive.ClassesRoot, View = view, KeyPath = keyPath, Clsid = clsid },
            Command = command is null ? null : new MenuCommand { RawCommandLine = command }
        });
    }

    [Fact]
    public void SameKeyAcrossViews_CollapsesToOne()
    {
        var items = new[]
        {
            Item(@"Directory\shell\Cursor", RegistryViewKind.Default),
            Item(@"Directory\shell\Cursor", RegistryViewKind.Registry32)
        };

        var result = MenuDeduplicator.Collapse(items);
        Assert.Single(result);
    }

    [Fact]
    public void CollapsedEntry_KeepsDefaultViewProvenance()
    {
        var items = new[]
        {
            Item(@"Directory\shell\Cursor", RegistryViewKind.Registry32),
            Item(@"Directory\shell\Cursor", RegistryViewKind.Default)
        };

        var result = MenuDeduplicator.Collapse(items);
        Assert.Equal(RegistryViewKind.Default, Assert.Single(result).Location.View);
    }

    [Fact]
    public void DifferentKeyPaths_AreKept()
    {
        var items = new[]
        {
            Item(@"Directory\shell\Cursor", RegistryViewKind.Default),
            Item(@"Folder\shell\Cursor", RegistryViewKind.Default)
        };

        var result = MenuDeduplicator.Collapse(items);
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void SameKey_DifferentCommand_IsKept()
    {
        // A genuine 32-bit-specific command should not be lost.
        var items = new[]
        {
            Item(@"Directory\shell\Tool", RegistryViewKind.Default, command: "tool64.exe"),
            Item(@"Directory\shell\Tool", RegistryViewKind.Registry32, command: "tool32.exe")
        };

        var result = MenuDeduplicator.Collapse(items);
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public void KeyPath_CaseInsensitive_Collapses()
    {
        var items = new[]
        {
            Item(@"Directory\shell\Cursor", RegistryViewKind.Default),
            Item(@"DIRECTORY\SHELL\CURSOR", RegistryViewKind.Registry32)
        };

        var result = MenuDeduplicator.Collapse(items);
        Assert.Single(result);
    }

    [Fact]
    public void PreservesFirstSeenOrder()
    {
        var items = new[]
        {
            Item(@"Directory\shell\Bbb", RegistryViewKind.Default, display: "Bbb"),
            Item(@"Directory\shell\Aaa", RegistryViewKind.Default, display: "Aaa"),
            Item(@"Directory\shell\Bbb", RegistryViewKind.Registry32, display: "Bbb")
        };

        var result = MenuDeduplicator.Collapse(items);
        Assert.Equal(2, result.Count);
        Assert.Equal("Bbb", result[0].DisplayName);
        Assert.Equal("Aaa", result[1].DisplayName);
    }

    [Fact]
    public void EmptyInput_ReturnsEmpty() =>
        Assert.Empty(MenuDeduplicator.Collapse(Array.Empty<ContextMenuItem>()));
}
