using ContextHub.Application;
using ContextHub.Application.Tests.Fakes;
using ContextHub.Domain;
using Xunit;

namespace ContextHub.Application.Tests;

public class MutationPlannerTests
{
    private readonly MutationPlanner _planner = new(new FixedClock(DateTimeOffset.UnixEpoch));

    private static ContextMenuItem Static(RegistryHive hive = RegistryHive.ClassesRoot, MenuState state = MenuState.Enabled) =>
        MenuItemNormalizer.Normalize(new DiscoveredSource
        {
            DisplayName = "Cursor",
            Targets = MenuTarget.Folder,
            Kind = SourceKind.StaticRegistryCommand,
            Location = new SourceLocation { Hive = hive, View = RegistryViewKind.Default, KeyPath = @"Directory\shell\Cursor" },
            State = state,
            Command = new MenuCommand { RawCommandLine = "cursor.exe" }
        });

    private static ContextMenuItem Com() =>
        MenuItemNormalizer.Normalize(new DiscoveredSource
        {
            DisplayName = "7-Zip",
            Targets = MenuTarget.AllFiles,
            Kind = SourceKind.ComShellExtension,
            Location = new SourceLocation { Hive = RegistryHive.ClassesRoot, View = RegistryViewKind.Default, KeyPath = @"*\shellex\ContextMenuHandlers\7-Zip", Clsid = "{23170F69}" },
            State = MenuState.Unknown
        });

    [Fact]
    public void DisablePlan_UsesReversibleMarker()
    {
        var plan = _planner.CreateDisablePlan(Static());
        var change = Assert.Single(plan.Changes);
        Assert.Equal(MutationPlanner.DisableMarkerValue, change.ValueName);
        Assert.Null(change.BeforeValue);
        Assert.Equal(string.Empty, change.AfterValue);
        Assert.Equal(MutationKind.Disable, plan.Kind);
    }

    [Fact]
    public void EnablePlan_RemovesMarker()
    {
        var plan = _planner.CreateEnablePlan(Static(state: MenuState.Disabled));
        var change = Assert.Single(plan.Changes);
        Assert.Equal(string.Empty, change.BeforeValue);
        Assert.Null(change.AfterValue);
    }

    [Fact]
    public void HkcuPlan_DoesNotRequireElevation()
    {
        var plan = _planner.CreateDisablePlan(Static(hive: RegistryHive.CurrentUser));
        Assert.False(plan.RequiresElevation);
    }

    [Theory]
    [InlineData(RegistryHive.LocalMachine)]
    [InlineData(RegistryHive.ClassesRoot)]
    public void HklmOrClassesRootPlan_RequiresElevation(RegistryHive hive)
    {
        var plan = _planner.CreateDisablePlan(Static(hive: hive));
        Assert.True(plan.RequiresElevation);
    }

    [Fact]
    public void ComExtension_CannotBePlanned()
    {
        Assert.Throws<MutationNotAllowedException>(() => _planner.CreateDisablePlan(Com()));
    }

    [Fact]
    public void OperationId_IsPopulated()
    {
        var plan = _planner.CreateDisablePlan(Static());
        Assert.False(string.IsNullOrWhiteSpace(plan.OperationId));
    }
}
