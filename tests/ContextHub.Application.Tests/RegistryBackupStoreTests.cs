using System.Text;
using ContextHub.Application;
using ContextHub.Application.Tests.Fakes;
using ContextHub.Domain;
using Xunit;

namespace ContextHub.Application.Tests;

public class RegistryBackupStoreTests
{
    private static SourceLocation Loc => new()
    {
        Hive = RegistryHive.CurrentUser,
        View = RegistryViewKind.Default,
        KeyPath = @"Software\Classes\Directory\shell\Cursor"
    };

    private static RegistryValueChange DisableChange => new()
    {
        Location = Loc,
        ValueName = "LegacyDisable",
        BeforeValue = null,
        AfterValue = ""
    };

    private static (RegistryBackupStore store, InMemoryRegistryGateway reg, InMemoryBlobStore blobs) Build()
    {
        var reg = new InMemoryRegistryGateway();
        var blobs = new InMemoryBlobStore();
        var store = new RegistryBackupStore(reg, blobs, new FixedClock(DateTimeOffset.UnixEpoch));
        return (store, reg, blobs);
    }

    [Fact]
    public async Task Capture_ThenVerify_Succeeds()
    {
        var (store, _, _) = Build();
        var path = await store.CaptureAsync("op1", new[] { DisableChange });
        Assert.True(await store.VerifyAsync(path));
    }

    [Fact]
    public async Task Verify_MissingBackup_ReturnsFalse()
    {
        var (store, _, _) = Build();
        Assert.False(await store.VerifyAsync("mem://does-not-exist"));
    }

    [Fact]
    public async Task Verify_TamperedBackup_ReturnsFalse()
    {
        var (store, _, blobs) = Build();
        var path = await store.CaptureAsync("op1", new[] { DisableChange });
        blobs.Corrupt(path, Encoding.UTF8.GetBytes("{\"OperationId\":\"op1\",\"Entries\":[],\"ContentHash\":\"deadbeef\",\"CapturedAt\":\"2020-01-01T00:00:00+00:00\"}"));
        Assert.False(await store.VerifyAsync(path));
    }

    [Fact]
    public async Task Restore_ReappliesOriginalValue()
    {
        var (store, reg, _) = Build();
        // Original state: value present with a specific value.
        reg.SetValue(Loc.Hive, Loc.View, Loc.KeyPath, "LegacyDisable", "originalMarker");
        var change = DisableChange with { BeforeValue = "originalMarker" };

        var path = await store.CaptureAsync("op1", new[] { change });

        // Something changes the live value afterwards.
        reg.SetValue(Loc.Hive, Loc.View, Loc.KeyPath, "LegacyDisable", "tampered");

        await store.RestoreAsync(path);

        var (existed, value) = reg.Peek(Loc.Hive, Loc.View, Loc.KeyPath, "LegacyDisable");
        Assert.True(existed);
        Assert.Equal("originalMarker", value);
    }

    [Fact]
    public async Task Restore_RemovesValue_ThatDidNotExistAtCapture()
    {
        var (store, reg, _) = Build();
        // Value absent at capture time.
        var path = await store.CaptureAsync("op1", new[] { DisableChange });

        // A write introduces it afterwards.
        reg.SetValue(Loc.Hive, Loc.View, Loc.KeyPath, "LegacyDisable", "");

        await store.RestoreAsync(path);

        var (existed, _) = reg.Peek(Loc.Hive, Loc.View, Loc.KeyPath, "LegacyDisable");
        Assert.False(existed);
    }

    [Fact]
    public async Task Restore_TamperedBackup_Throws()
    {
        var (store, _, blobs) = Build();
        var path = await store.CaptureAsync("op1", new[] { DisableChange });
        blobs.Corrupt(path, Encoding.UTF8.GetBytes("not even json"));
        await Assert.ThrowsAnyAsync<Exception>(() => store.RestoreAsync(path));
    }
}
