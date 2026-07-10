using ContextHub.Application;
using ContextHub.Application.Tests.Fakes;
using ContextHub.Domain;
using Xunit;

namespace ContextHub.Application.Tests;

public class ToggleMenuItemUseCaseTests
{
    private sealed class Stack
    {
        public required InMemoryRegistryGateway Registry { get; init; }
        public required InMemoryBlobStore Blobs { get; init; }
        public required SpyShellRefreshService Shell { get; init; }
        public required ToggleMenuItemUseCase UseCase { get; init; }
    }

    private static readonly SourceLocation CursorLoc = new()
    {
        Hive = RegistryHive.CurrentUser,
        View = RegistryViewKind.Default,
        KeyPath = @"Software\Classes\Directory\shell\Cursor"
    };

    private static Stack BuildStack()
    {
        var reg = new InMemoryRegistryGateway();
        // Seed an enabled static command in HKCU (no elevation needed).
        reg.SetValue(CursorLoc.Hive, CursorLoc.View, CursorLoc.KeyPath, "", "Open with Cursor");
        reg.SetValue(CursorLoc.Hive, CursorLoc.View, CursorLoc.KeyPath + @"\command", "", "cursor.exe %1");

        var blobs = new InMemoryBlobStore();
        var clock = new FixedClock(DateTimeOffset.UnixEpoch);
        var shell = new SpyShellRefreshService();
        var planner = new MutationPlanner(clock);
        var backup = new RegistryBackupStore(reg, blobs, clock);
        var executor = new GatewayMutationExecutor(reg);

        return new Stack
        {
            Registry = reg,
            Blobs = blobs,
            Shell = shell,
            UseCase = new ToggleMenuItemUseCase(planner, backup, executor, shell, clock)
        };
    }

    private static ContextMenuItem CursorItem(MenuState state = MenuState.Enabled) =>
        MenuItemNormalizer.Normalize(new DiscoveredSource
        {
            DisplayName = "Open with Cursor",
            Targets = MenuTarget.Folder,
            Kind = SourceKind.StaticRegistryCommand,
            Location = CursorLoc,
            State = state,
            Command = new MenuCommand { RawCommandLine = "cursor.exe %1" }
        });

    private static ContextMenuItem ComItem() =>
        MenuItemNormalizer.Normalize(new DiscoveredSource
        {
            DisplayName = "7-Zip",
            Targets = MenuTarget.AllFiles,
            Kind = SourceKind.ComShellExtension,
            Location = new SourceLocation { Hive = RegistryHive.ClassesRoot, View = RegistryViewKind.Default, KeyPath = @"*\shellex\ContextMenuHandlers\7-Zip" },
            State = MenuState.Unknown
        });

    [Fact]
    public async Task Disable_HappyPath_AppliesVerifiesAndNotifies()
    {
        var s = BuildStack();
        var receipt = await s.UseCase.ExecuteAsync(CursorItem(), MutationKind.Disable);

        Assert.True(receipt.Applied);
        Assert.True(receipt.Verified);
        Assert.False(receipt.RolledBack);
        Assert.Equal(1, s.Shell.NotifyCount);

        var (existed, value) = s.Registry.Peek(CursorLoc.Hive, CursorLoc.View, CursorLoc.KeyPath, "LegacyDisable");
        Assert.True(existed);
        Assert.Equal("", value);
    }

    [Fact]
    public async Task Disable_ThenEnable_RoundTripsToOriginalState()
    {
        var s = BuildStack();
        await s.UseCase.ExecuteAsync(CursorItem(), MutationKind.Disable);
        var enable = await s.UseCase.ExecuteAsync(CursorItem(state: MenuState.Disabled), MutationKind.Enable);

        Assert.True(enable.Verified);
        var (existed, _) = s.Registry.Peek(CursorLoc.Hive, CursorLoc.View, CursorLoc.KeyPath, "LegacyDisable");
        Assert.False(existed); // marker removed -> enabled again
    }

    [Fact]
    public async Task ComExtension_ThrowsNotAllowed_AndNeverMutates()
    {
        var s = BuildStack();
        await Assert.ThrowsAsync<MutationNotAllowedException>(() =>
            s.UseCase.ExecuteAsync(ComItem(), MutationKind.Disable));
        Assert.Equal(0, s.Shell.NotifyCount);
    }

    [Fact]
    public async Task BackupCaptureFails_NoMutationHappens()
    {
        var s = BuildStack();
        s.Blobs.BeforeWrite = _ => throw new IOException("disk full");

        var receipt = await s.UseCase.ExecuteAsync(CursorItem(), MutationKind.Disable);

        Assert.False(receipt.Applied);
        Assert.False(receipt.Verified);
        var (existed, _) = s.Registry.Peek(CursorLoc.Hive, CursorLoc.View, CursorLoc.KeyPath, "LegacyDisable");
        Assert.False(existed); // registry untouched
    }

    [Fact]
    public async Task ApplyFails_RollsBackToOriginal()
    {
        var s = BuildStack();
        // Allow the backup capture read/write, but fail the actual mutation write.
        s.Registry.BeforeWrite = key =>
        {
            if (key.Contains("LegacyDisable", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("simulated write failure");
        };

        var receipt = await s.UseCase.ExecuteAsync(CursorItem(), MutationKind.Disable);

        Assert.False(receipt.Verified);
        var (existed, _) = s.Registry.Peek(CursorLoc.Hive, CursorLoc.View, CursorLoc.KeyPath, "LegacyDisable");
        Assert.False(existed); // restored / never persisted
    }

    [Fact]
    public async Task ConcurrentChange_FailsPrecondition_NoClobber()
    {
        var s = BuildStack();
        // Simulate an installer writing the marker with a DIFFERENT value before apply.
        s.Registry.SetValue(CursorLoc.Hive, CursorLoc.View, CursorLoc.KeyPath, "LegacyDisable", "installer-owned");

        var receipt = await s.UseCase.ExecuteAsync(CursorItem(), MutationKind.Disable);

        Assert.False(receipt.Verified);
        // The pre-existing installer value must be preserved (not clobbered).
        var (existed, value) = s.Registry.Peek(CursorLoc.Hive, CursorLoc.View, CursorLoc.KeyPath, "LegacyDisable");
        Assert.True(existed);
        Assert.Equal("installer-owned", value);
    }

    [Fact]
    public async Task RollbackAlsoFails_ReportsUnrecoverable()
    {
        var s = BuildStack();
        var writeCount = 0;
        s.Registry.BeforeWrite = key =>
        {
            if (key.Contains("LegacyDisable", StringComparison.OrdinalIgnoreCase))
            {
                writeCount++;
                // Fail both the apply AND the restore write.
                throw new InvalidOperationException($"write blocked #{writeCount}");
            }
        };

        var receipt = await s.UseCase.ExecuteAsync(CursorItem(), MutationKind.Disable);

        Assert.False(receipt.Verified);
        Assert.False(receipt.RolledBack); // rollback could not complete
        Assert.Contains("ROLLBACK FAILED", receipt.FailureReason);
    }

    [Fact]
    public async Task HundredCycles_ScanTogglePreserveIntegrity()
    {
        var s = BuildStack();
        for (var i = 0; i < 100; i++)
        {
            var disable = await s.UseCase.ExecuteAsync(CursorItem(), MutationKind.Disable);
            Assert.True(disable.Verified, $"disable cycle {i}");

            var enable = await s.UseCase.ExecuteAsync(CursorItem(state: MenuState.Disabled), MutationKind.Enable);
            Assert.True(enable.Verified, $"enable cycle {i}");
        }

        // After equal disable/enable cycles, the command definition is intact and marker gone.
        var (markerExists, _) = s.Registry.Peek(CursorLoc.Hive, CursorLoc.View, CursorLoc.KeyPath, "LegacyDisable");
        Assert.False(markerExists);
        var cmd = s.Registry.Peek(CursorLoc.Hive, CursorLoc.View, CursorLoc.KeyPath + @"\command", "");
        Assert.True(cmd.Existed);
        Assert.Equal("cursor.exe %1", cmd.Value);
    }
}
