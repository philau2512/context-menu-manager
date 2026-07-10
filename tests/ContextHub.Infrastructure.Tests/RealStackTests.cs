using ContextHub.Application;
using ContextHub.Domain;
using ContextHub.Infrastructure;
using Xunit;

namespace ContextHub.Infrastructure.Tests;

/// <summary>
/// Wires the real Windows gateway, filesystem backup store, and the use case against
/// a disposable HKCU key, exercising the true production object graph end to end.
/// </summary>
public sealed class RealStackTests : IDisposable
{
    private readonly WindowsRegistryGateway _reg = new();
    private readonly string _backupDir = Path.Combine(Path.GetTempPath(), "ContextHubBackups", Guid.NewGuid().ToString("N"));
    private readonly string _root = $@"Software\ContextHubTests\{Guid.NewGuid():N}\Directory\shell\Cursor";

    private void Cleanup()
    {
        try
        {
            using var hkcu = Microsoft.Win32.Registry.CurrentUser;
            hkcu.DeleteSubKeyTree(@"Software\ContextHubTests", throwOnMissingSubKey: false);
        }
        catch { }
        try { if (Directory.Exists(_backupDir)) Directory.Delete(_backupDir, recursive: true); }
        catch { }
    }

    public RealStackTests() => Cleanup();
    public void Dispose() => Cleanup();

    [Fact]
    public async Task FileBlobStore_WriteReadRoundTrip()
    {
        var store = new FileBlobStore(_backupDir);
        var path = store.Combine("x.json");
        await store.WriteAsync(path, new byte[] { 1, 2, 3 });
        Assert.True(store.Exists(path));
        var read = await store.ReadAsync(path);
        Assert.Equal(new byte[] { 1, 2, 3 }, read);
    }

    [Fact]
    public async Task RealDisableEnable_RoundTripsOnHkcu()
    {
        // Seed an enabled static command.
        _reg.WriteValue(RegistryHive.CurrentUser, RegistryViewKind.Default, _root, "", "Open with Cursor");
        _reg.WriteValue(RegistryHive.CurrentUser, RegistryViewKind.Default, _root + @"\command", "", "cursor.exe %1");

        var clock = new SystemClock();
        var blobs = new FileBlobStore(_backupDir);
        var useCase = new ToggleMenuItemUseCase(
            new MutationPlanner(clock),
            new RegistryBackupStore(_reg, blobs, clock),
            new GatewayMutationExecutor(_reg),
            new NoopShell(),
            clock);

        var item = MenuItemNormalizer.Normalize(new DiscoveredSource
        {
            DisplayName = "Open with Cursor",
            Targets = MenuTarget.Folder,
            Kind = SourceKind.StaticRegistryCommand,
            Location = new SourceLocation { Hive = RegistryHive.CurrentUser, View = RegistryViewKind.Default, KeyPath = _root },
            State = MenuState.Enabled,
            Command = new MenuCommand { RawCommandLine = "cursor.exe %1" }
        });

        var disable = await useCase.ExecuteAsync(item, MutationKind.Disable);
        Assert.True(disable.Verified);
        Assert.Equal("", _reg.ReadValue(RegistryHive.CurrentUser, RegistryViewKind.Default, _root, "LegacyDisable"));

        var disabledItem = item with { State = MenuState.Disabled };
        var enable = await useCase.ExecuteAsync(disabledItem, MutationKind.Enable);
        Assert.True(enable.Verified);
        Assert.Null(_reg.ReadValue(RegistryHive.CurrentUser, RegistryViewKind.Default, _root, "LegacyDisable"));

        // Command definition preserved throughout.
        Assert.Equal("cursor.exe %1", _reg.ReadValue(RegistryHive.CurrentUser, RegistryViewKind.Default, _root + @"\command", ""));
    }

    private sealed class NoopShell : IShellRefreshService
    {
        public Task NotifyChangeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RestartExplorerAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
