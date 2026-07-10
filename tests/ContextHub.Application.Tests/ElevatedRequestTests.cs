using ContextHub.Application;
using ContextHub.Application.Tests.Fakes;
using ContextHub.Domain;
using Xunit;

namespace ContextHub.Application.Tests;

public class RegistryKeyAllowlistTests
{
    [Theory]
    [InlineData(@"Directory\shell\Cursor")]
    [InlineData(@"*\shell\Edit")]
    [InlineData(@"Directory\Background\shell\Terminal")]
    [InlineData(@"DesktopBackground\shell\Display")]
    [InlineData(@"Drive\shell\Format")]
    public void AllowedShellKeys_ArePermitted(string key) =>
        Assert.True(RegistryKeyAllowlist.IsAllowedKey(key));

    [Theory]
    [InlineData(@"*\shellex\ContextMenuHandlers\7-Zip")]
    [InlineData(@"Directory\shellex\ContextMenuHandlers\X")]
    [InlineData(@"Software\Microsoft\Windows\CurrentVersion\Run")]
    [InlineData(@"SYSTEM\CurrentControlSet\Services")]
    [InlineData(@"Directory\shell\..\..\..\evil")]
    [InlineData("")]
    [InlineData("   ")]
    public void DisallowedKeys_AreRejected(string key) =>
        Assert.False(RegistryKeyAllowlist.IsAllowedKey(key));

    [Fact]
    public void ChangeSet_WithNonMarkerValue_IsRejected()
    {
        var changes = new[]
        {
            new RegistryValueChange
            {
                Location = new SourceLocation { Hive = RegistryHive.LocalMachine, View = RegistryViewKind.Default, KeyPath = @"Directory\shell\Cursor" },
                ValueName = "command", // not the disable marker
                BeforeValue = null,
                AfterValue = "evil.exe"
            }
        };
        Assert.False(RegistryKeyAllowlist.IsAllowedChangeSet(changes));
    }

    [Fact]
    public void EmptyChangeSet_IsRejected() =>
        Assert.False(RegistryKeyAllowlist.IsAllowedChangeSet(Array.Empty<RegistryValueChange>()));

    [Fact]
    public void ValidMarkerChangeSet_IsAllowed()
    {
        var changes = new[]
        {
            new RegistryValueChange
            {
                Location = new SourceLocation { Hive = RegistryHive.LocalMachine, View = RegistryViewKind.Default, KeyPath = @"Directory\shell\Cursor" },
                ValueName = MutationPlanner.DisableMarkerValue,
                BeforeValue = null,
                AfterValue = ""
            }
        };
        Assert.True(RegistryKeyAllowlist.IsAllowedChangeSet(changes));
    }
}

public class ElevatedRequestProcessorTests
{
    private static RegistryValueChange MarkerChange(string key, string? before, string? after) => new()
    {
        Location = new SourceLocation { Hive = RegistryHive.LocalMachine, View = RegistryViewKind.Default, KeyPath = key },
        ValueName = MutationPlanner.DisableMarkerValue,
        BeforeValue = before,
        AfterValue = after
    };

    [Fact]
    public async Task DisallowedRequest_IsRejected_WithoutTouchingRegistry()
    {
        var reg = new InMemoryRegistryGateway();
        var processor = new ElevatedRequestProcessor(new GatewayMutationExecutor(reg));

        var request = new ElevatedRequest
        {
            OperationId = "op1",
            Changes = new[]
            {
                new RegistryValueChange
                {
                    Location = new SourceLocation { Hive = RegistryHive.LocalMachine, View = RegistryViewKind.Default, KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run" },
                    ValueName = "Backdoor",
                    BeforeValue = null,
                    AfterValue = "evil.exe"
                }
            }
        };

        var response = await processor.ProcessAsync(request);
        Assert.False(response.Success);
        Assert.Null(reg.ReadValue(RegistryHive.LocalMachine, RegistryViewKind.Default, @"Software\Microsoft\Windows\CurrentVersion\Run", "Backdoor"));
    }

    [Fact]
    public async Task AllowedRequest_Applies()
    {
        var reg = new InMemoryRegistryGateway();
        reg.CreateKey(RegistryHive.LocalMachine, RegistryViewKind.Default, @"Directory\shell\Cursor");
        var processor = new ElevatedRequestProcessor(new GatewayMutationExecutor(reg));

        var request = new ElevatedRequest
        {
            OperationId = "op2",
            Changes = new[] { MarkerChange(@"Directory\shell\Cursor", before: null, after: "") }
        };

        var response = await processor.ProcessAsync(request);
        Assert.True(response.Success);
        Assert.Equal("", reg.ReadValue(RegistryHive.LocalMachine, RegistryViewKind.Default, @"Directory\shell\Cursor", MutationPlanner.DisableMarkerValue));
    }

    [Fact]
    public async Task StalePrecondition_IsRejected()
    {
        var reg = new InMemoryRegistryGateway();
        // Live value already set to something unexpected.
        reg.SetValue(RegistryHive.LocalMachine, RegistryViewKind.Default, @"Directory\shell\Cursor", MutationPlanner.DisableMarkerValue, "someone-else");
        var processor = new ElevatedRequestProcessor(new GatewayMutationExecutor(reg));

        // Request assumes the value was absent (before=null).
        var request = new ElevatedRequest
        {
            OperationId = "op3",
            Changes = new[] { MarkerChange(@"Directory\shell\Cursor", before: null, after: "") }
        };

        var response = await processor.ProcessAsync(request);
        Assert.False(response.Success);
        Assert.Contains("Precondition", response.Error);
        // Existing value preserved.
        Assert.Equal("someone-else", reg.ReadValue(RegistryHive.LocalMachine, RegistryViewKind.Default, @"Directory\shell\Cursor", MutationPlanner.DisableMarkerValue));
    }
}
