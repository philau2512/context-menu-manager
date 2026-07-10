using ContextHub.Application;
using ContextHub.Application.Tests.Fakes;
using ContextHub.Domain;
using Xunit;

namespace ContextHub.Application.Tests;

public class RegistryMenuScannerTests
{
    private static (RegistryMenuScanner scanner, InMemoryRegistryGateway reg) Build(
        Action<InMemoryRegistryGateway> setup,
        IReadOnlyList<ScanRoot>? roots = null)
    {
        var reg = new InMemoryRegistryGateway();
        setup(reg);
        var scanner = new RegistryMenuScanner(
            reg, new FakeSystemInfo(), new FixedClock(DateTimeOffset.UnixEpoch),
            roots ?? ScanRoots.Default());
        return (scanner, reg);
    }

    private static ScanRoot FolderRoot => new()
    {
        Hive = RegistryHive.ClassesRoot,
        View = RegistryViewKind.Default,
        ShellKeyPath = @"Directory\shell",
        Target = MenuTarget.Folder
    };

    [Fact]
    public async Task Scan_DiscoversStaticCommand_WithLabelAndCommand()
    {
        var (scanner, _) = Build(reg =>
        {
            reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"Directory\shell\Cursor", "", "Open with Cursor");
            reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"Directory\shell\Cursor\command", "", "\"C:\\cursor.exe\" \"%1\"");
        }, new[] { FolderRoot });

        var snapshot = await scanner.ScanAsync();

        var item = Assert.Single(snapshot.Items);
        Assert.Equal("Open with Cursor", item.DisplayName);
        Assert.Equal(SourceKind.StaticRegistryCommand, item.SourceKind);
        Assert.Equal(MenuState.Enabled, item.State);
        Assert.True(item.Capabilities.CanDisable);
        Assert.Equal("C:\\cursor.exe", item.Command!.Executable);
    }

    [Fact]
    public async Task Scan_DetectsDisabledMarker()
    {
        var (scanner, _) = Build(reg =>
        {
            reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"Directory\shell\WinRAR", "", "WinRAR");
            reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"Directory\shell\WinRAR", "LegacyDisable", "");
            reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"Directory\shell\WinRAR\command", "", "winrar.exe");
        }, new[] { FolderRoot });

        var snapshot = await scanner.ScanAsync();
        var item = Assert.Single(snapshot.Items);
        Assert.Equal(MenuState.Disabled, item.State);
    }

    [Fact]
    public async Task Scan_FallsBackToKeyName_WhenNoLabel()
    {
        var (scanner, _) = Build(reg =>
        {
            reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"Directory\shell\runas\command", "", "cmd.exe");
        }, new[] { FolderRoot });

        var snapshot = await scanner.ScanAsync();
        var item = Assert.Single(snapshot.Items);
        Assert.Equal("runas", item.DisplayName);
    }

    [Fact]
    public async Task Scan_MissingCommand_ProducesMediumConfidenceWarning()
    {
        var (scanner, _) = Build(reg =>
        {
            reg.CreateKey(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"Directory\shell\Submenu");
        }, new[] { FolderRoot });

        var snapshot = await scanner.ScanAsync();
        var item = Assert.Single(snapshot.Items);
        Assert.Equal(ParseConfidence.Medium, item.Diagnostics.Confidence);
        Assert.NotEmpty(item.Diagnostics.Warnings);
    }

    [Fact]
    public async Task Scan_AccessDenied_ReturnsPartialWithWarning()
    {
        var reg = new InMemoryRegistryGateway();
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"Directory\shell\Cursor\command", "", "cursor.exe");
        reg.BeforeRead = key =>
        {
            if (key.Contains("Cursor", StringComparison.OrdinalIgnoreCase))
                throw new UnauthorizedAccessException();
        };
        var scanner = new RegistryMenuScanner(reg, new FakeSystemInfo(), new FixedClock(DateTimeOffset.UnixEpoch), new[] { FolderRoot });

        var snapshot = await scanner.ScanAsync();
        Assert.True(snapshot.IsPartial);
        Assert.NotEmpty(snapshot.ScanWarnings);
    }

    [Fact]
    public async Task Scan_32And64Views_ProduceDistinctItems()
    {
        var reg = new InMemoryRegistryGateway();
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Registry32, @"Directory\shell\Tool\command", "", "tool32.exe");
        reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Registry64, @"Directory\shell\Tool\command", "", "tool64.exe");

        var roots = new[]
        {
            FolderRoot with { View = RegistryViewKind.Registry32 },
            FolderRoot with { View = RegistryViewKind.Registry64 }
        };
        var scanner = new RegistryMenuScanner(reg, new FakeSystemInfo(), new FixedClock(DateTimeOffset.UnixEpoch), roots);

        var snapshot = await scanner.ScanAsync();
        Assert.Equal(2, snapshot.Items.Count);
        Assert.Equal(2, snapshot.Items.Select(i => i.Id).Distinct().Count());
    }

    [Fact]
    public async Task Scan_Cancellation_Throws()
    {
        var (scanner, _) = Build(reg =>
            reg.SetValue(RegistryHive.ClassesRoot, RegistryViewKind.Default, @"Directory\shell\X\command", "", "x.exe"),
            new[] { FolderRoot });
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => scanner.ScanAsync(cts.Token));
    }

    [Fact]
    public async Task Scan_EmptyRegistry_ReturnsNoItems_NotPartial()
    {
        var (scanner, _) = Build(_ => { }, new[] { FolderRoot });
        var snapshot = await scanner.ScanAsync();
        Assert.Empty(snapshot.Items);
        Assert.False(snapshot.IsPartial);
    }
}
