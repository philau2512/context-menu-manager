using ContextHub.Application;
using ContextHub.Application.Tests.Fakes;
using ContextHub.Domain;
using Xunit;

namespace ContextHub.Application.Tests;

public class IndirectStringScanTests
{
    private static ScanRoot FileRoot => new()
    {
        Hive = RegistryHive.ClassesRoot,
        View = RegistryViewKind.Default,
        ShellKeyPath = @"*\shell",
        Target = MenuTarget.AllFiles
    };

    [Fact]
    public async Task IndirectString_IsResolvedToRealName()
    {
        var reg = new InMemoryRegistryGateway();
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"*\shell\pintohome", "MUIVerb", "@shell32.dll,-51377");
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"*\shell\pintohome\command", "", "explorer.exe");

        var resolver = new FakeIndirectStringResolver(new Dictionary<string, string>
        {
            ["@shell32.dll,-51377"] = "Pin to Quick access"
        });
        var scanner = new RegistryMenuScanner(reg, new FakeSystemInfo(), new FixedClock(DateTimeOffset.UnixEpoch), new[] { FileRoot }, resolver);

        var snap = await scanner.ScanAsync();
        Assert.Equal("Pin to Quick access", Assert.Single(snap.Items).DisplayName);
    }

    [Fact]
    public async Task UnresolvedIndirectString_FallsBackToKeyName_NotRawAtString()
    {
        var reg = new InMemoryRegistryGateway();
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"*\shell\Something", "MUIVerb", "@missing.dll,-999");
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"*\shell\Something\command", "", "x.exe");

        var resolver = new FakeIndirectStringResolver(new Dictionary<string, string>()); // resolves nothing
        var scanner = new RegistryMenuScanner(reg, new FakeSystemInfo(), new FixedClock(DateTimeOffset.UnixEpoch), new[] { FileRoot }, resolver);

        var item = Assert.Single((await scanner.ScanAsync()).Items);
        Assert.Equal("Something", item.DisplayName);
        Assert.DoesNotContain("@", item.DisplayName);
    }

    [Fact]
    public async Task NoResolver_KeepsRawValue()
    {
        var reg = new InMemoryRegistryGateway();
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"*\shell\X", "MUIVerb", "@dll,-1");
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"*\shell\X\command", "", "x.exe");

        var scanner = new RegistryMenuScanner(reg, new FakeSystemInfo(), new FixedClock(DateTimeOffset.UnixEpoch), new[] { FileRoot });
        var item = Assert.Single((await scanner.ScanAsync()).Items);
        Assert.Equal("@dll,-1", item.DisplayName);
    }

    [Fact]
    public async Task PlainName_IsNotTouchedByResolver()
    {
        var reg = new InMemoryRegistryGateway();
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"*\shell\Cursor", "", "Open with Cursor");
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"*\shell\Cursor\command", "", "cursor.exe");

        var resolver = new FakeIndirectStringResolver(new Dictionary<string, string> { ["@x"] = "nope" });
        var scanner = new RegistryMenuScanner(reg, new FakeSystemInfo(), new FixedClock(DateTimeOffset.UnixEpoch), new[] { FileRoot }, resolver);

        Assert.Equal("Open with Cursor", Assert.Single((await scanner.ScanAsync()).Items).DisplayName);
    }
}

public class FileScanRootTests
{
    [Fact]
    public void Default_IncludesFileContainers()
    {
        var paths = ScanRoots.Default().Select(r => r.ShellKeyPath).ToList();
        Assert.Contains(@"*\shell", paths);
        Assert.Contains(@"AllFilesystemObjects\shell", paths);
        Assert.Contains(@"SystemFileAssociations\*\shell", paths);
    }

    [Fact]
    public void FileContainers_TargetAllFiles()
    {
        foreach (var root in ScanRoots.Default().Where(r =>
            r.ShellKeyPath is @"*\shell" or @"AllFilesystemObjects\shell" or @"SystemFileAssociations\*\shell"))
        {
            Assert.Equal(MenuTarget.AllFiles, root.Target);
        }
    }

    [Fact]
    public async Task AllFilesystemObjects_AreDiscoveredUnderFileTarget()
    {
        var reg = new InMemoryRegistryGateway();
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"AllFilesystemObjects\shell\Foo\command", "", "foo.exe");

        var scanner = new RegistryMenuScanner(reg, new FakeSystemInfo(), new FixedClock(DateTimeOffset.UnixEpoch));
        var snap = await scanner.ScanAsync();
        var item = Assert.Single(snap.Items, i => i.DisplayName == "Foo");
        Assert.Equal(MenuTarget.AllFiles, item.Targets);
    }
}
