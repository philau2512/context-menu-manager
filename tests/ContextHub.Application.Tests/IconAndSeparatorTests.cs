using ContextHub.Application;
using ContextHub.Application.Tests.Fakes;
using ContextHub.Domain;
using Xunit;

namespace ContextHub.Application.Tests;

public class IconReferenceParserTests
{
    [Fact]
    public void UnquotedPath_WithIndex()
    {
        var loc = IconReferenceParser.Parse(@"C:\Windows\system32\shell32.dll,3");
        Assert.NotNull(loc);
        Assert.Equal(@"C:\Windows\system32\shell32.dll", loc!.Path);
        Assert.Equal(3, loc.Index);
    }

    [Fact]
    public void NegativeResourceId()
    {
        var loc = IconReferenceParser.Parse(@"C:\app.exe,-101");
        Assert.Equal(-101, loc!.Index);
    }

    [Fact]
    public void QuotedPath_WithIndex()
    {
        var loc = IconReferenceParser.Parse("\"C:\\Program Files\\Cursor\\cursor.exe\",0");
        Assert.Equal(@"C:\Program Files\Cursor\cursor.exe", loc!.Path);
        Assert.Equal(0, loc.Index);
    }

    [Fact]
    public void PlainIcoPath_NoIndex()
    {
        var loc = IconReferenceParser.Parse(@"C:\icons\thing.ico");
        Assert.Equal(@"C:\icons\thing.ico", loc!.Path);
        Assert.Equal(0, loc.Index);
    }

    [Fact]
    public void NonNumericTail_IsTreatedAsPath()
    {
        // A comma that is part of the path, not an index.
        var loc = IconReferenceParser.Parse(@"C:\weird,folder\app.exe");
        Assert.Equal(@"C:\weird,folder\app.exe", loc!.Path);
        Assert.Equal(0, loc.Index);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_ReturnsNull(string? input) =>
        Assert.Null(IconReferenceParser.Parse(input));

    [Fact]
    public void NeverThrows_OnArbitraryInput()
    {
        var rng = new Random(99);
        var chars = "\"',\\C:.exe0-9 abc".ToCharArray();
        for (var i = 0; i < 3000; i++)
        {
            var len = rng.Next(0, 30);
            var buf = new char[len];
            for (var j = 0; j < len; j++) buf[j] = chars[rng.Next(chars.Length)];
            var ex = Record.Exception(() => IconReferenceParser.Parse(new string(buf)));
            Assert.Null(ex);
        }
    }
}

public class SeparatorScanTests
{
    private static ScanRoot FolderRoot => new()
    {
        Hive = RegistryHive.ClassesRoot,
        View = RegistryViewKind.Default,
        ShellKeyPath = @"Directory\shell",
        Target = MenuTarget.Folder
    };

    private static RegistryMenuScanner Build(InMemoryRegistryGateway reg) =>
        new(reg, new FakeSystemInfo(), new FixedClock(DateTimeOffset.UnixEpoch), new[] { FolderRoot });

    [Fact]
    public async Task SeparatorBeforeValue_IsDetected()
    {
        var reg = new InMemoryRegistryGateway();
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"Directory\shell\Cursor", "SeparatorBefore", "");
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"Directory\shell\Cursor\command", "", "cursor.exe");

        var snap = await Build(reg).ScanAsync();
        Assert.True(Assert.Single(snap.Items).SeparatorBefore);
    }

    [Fact]
    public async Task CommandFlags_SeparatorBeforeBit_IsDetected()
    {
        var reg = new InMemoryRegistryGateway();
        // 0x20 = ECF_SEPARATORBEFORE, expressed as decimal 32.
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"Directory\shell\Tool", "CommandFlags", "32");
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"Directory\shell\Tool\command", "", "tool.exe");

        var snap = await Build(reg).ScanAsync();
        Assert.True(Assert.Single(snap.Items).SeparatorBefore);
    }

    [Fact]
    public async Task NoSeparator_ByDefault()
    {
        var reg = new InMemoryRegistryGateway();
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"Directory\shell\Plain\command", "", "plain.exe");

        var snap = await Build(reg).ScanAsync();
        var item = Assert.Single(snap.Items);
        Assert.False(item.SeparatorBefore);
        Assert.False(item.SeparatorAfter);
    }

    [Fact]
    public async Task Position_IsCaptured()
    {
        var reg = new InMemoryRegistryGateway();
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"Directory\shell\Top", "Position", "Top");
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"Directory\shell\Top\command", "", "top.exe");

        var snap = await Build(reg).ScanAsync();
        Assert.Equal("Top", Assert.Single(snap.Items).Position);
    }
}
