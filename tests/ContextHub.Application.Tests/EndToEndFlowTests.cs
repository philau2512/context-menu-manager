using ContextHub.Application;
using ContextHub.Application.Tests.Fakes;
using ContextHub.Domain;
using Xunit;

namespace ContextHub.Application.Tests;

/// <summary>
/// Exercises the full pipeline against the in-memory registry: seed -&gt; scan -&gt;
/// query -&gt; disable -&gt; rescan (state flips) -&gt; restore-by-backup.
/// </summary>
public class EndToEndFlowTests
{
    private static readonly RegistryHive Hive = RegistryHive.CurrentUser;
    private const string Base = @"Software\Classes";

    private static InMemoryRegistryGateway SeedRegistry()
    {
        var reg = new InMemoryRegistryGateway();
        void Add(string container, string verb, string label, string cmd)
        {
            reg.SetValue(Hive, RegistryViewKind.Default, $@"{Base}\{container}\{verb}", "", label);
            reg.SetValue(Hive, RegistryViewKind.Default, $@"{Base}\{container}\{verb}\command", "", cmd);
        }
        Add(@"Directory\shell", "Cursor", "Open with Cursor", "cursor.exe %1");
        Add(@"Directory\shell", "Code", "Open with VS Code", "code.exe %1");
        Add(@"Drive\shell", "GitBash", "Git Bash Here", "git-bash.exe");
        return reg;
    }

    private static IReadOnlyList<ScanRoot> Roots => new[]
    {
        new ScanRoot { Hive = Hive, View = RegistryViewKind.Default, ShellKeyPath = $@"{Base}\Directory\shell", Target = MenuTarget.Folder },
        new ScanRoot { Hive = Hive, View = RegistryViewKind.Default, ShellKeyPath = $@"{Base}\Drive\shell", Target = MenuTarget.Drive }
    };

    [Fact]
    public async Task FullFlow_ScanDisableRescanRestore()
    {
        var reg = SeedRegistry();
        var clock = new FixedClock(DateTimeOffset.UnixEpoch);
        var sys = new FakeSystemInfo();
        var scanner = new RegistryMenuScanner(reg, sys, clock, Roots);
        var query = new MenuQueryService();
        var blobs = new InMemoryBlobStore();
        var useCase = new ToggleMenuItemUseCase(
            new MutationPlanner(clock),
            new RegistryBackupStore(reg, blobs, clock),
            new GatewayMutationExecutor(reg),
            new SpyShellRefreshService(),
            clock);

        // Scan.
        var snapshot = await scanner.ScanAsync();
        Assert.Equal(3, snapshot.Items.Count);

        // Query for Cursor.
        var cursor = Assert.Single(query.Query(snapshot.Items, new MenuFilter { SearchText = "cursor" }));
        Assert.Equal(MenuState.Enabled, cursor.State);

        // Disable it.
        var receipt = await useCase.ExecuteAsync(cursor, MutationKind.Disable);
        Assert.True(receipt.Verified);

        // Rescan: Cursor now reports Disabled, others unchanged.
        var after = await scanner.ScanAsync();
        var cursorAfter = Assert.Single(after.Items, i => i.DisplayName == "Open with Cursor");
        Assert.Equal(MenuState.Disabled, cursorAfter.State);
        Assert.All(after.Items.Where(i => i.DisplayName != "Open with Cursor"),
            i => Assert.Equal(MenuState.Enabled, i.State));

        // Re-enable and confirm full round trip.
        var enable = await useCase.ExecuteAsync(cursorAfter, MutationKind.Enable);
        Assert.True(enable.Verified);
        var final = await scanner.ScanAsync();
        Assert.All(final.Items, i => Assert.Equal(MenuState.Enabled, i.State));
    }

    [Fact]
    public async Task Command_Definitions_SurviveToggling()
    {
        var reg = SeedRegistry();
        var clock = new FixedClock(DateTimeOffset.UnixEpoch);
        var scanner = new RegistryMenuScanner(reg, new FakeSystemInfo(), clock, Roots);
        var blobs = new InMemoryBlobStore();
        var useCase = new ToggleMenuItemUseCase(
            new MutationPlanner(clock),
            new RegistryBackupStore(reg, blobs, clock),
            new GatewayMutationExecutor(reg),
            new SpyShellRefreshService(),
            clock);

        var snapshot = await scanner.ScanAsync();
        foreach (var item in snapshot.Items)
            await useCase.ExecuteAsync(item, MutationKind.Disable);

        // Every command subkey must still hold its original command line.
        var cmd = reg.Peek(Hive, RegistryViewKind.Default, $@"{Base}\Directory\shell\Cursor\command", "");
        Assert.True(cmd.Existed);
        Assert.Equal("cursor.exe %1", cmd.Value);
    }
}
