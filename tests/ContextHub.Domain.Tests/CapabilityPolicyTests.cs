using ContextHub.Domain;
using Xunit;

namespace ContextHub.Domain.Tests;

public class CapabilityPolicyTests
{
    [Theory]
    [InlineData(SourceKind.ComShellExtension)]
    [InlineData(SourceKind.ExplorerCommand)]
    [InlineData(SourceKind.Unknown)]
    public void NonStaticSources_AreNeverMutable(SourceKind kind)
    {
        var caps = CapabilityPolicy.Evaluate(kind, MenuState.Enabled, ParseConfidence.High);

        Assert.False(caps.CanDisable);
        Assert.False(caps.CanRestore);
        Assert.False(caps.CanRename);
        Assert.False(caps.CanReorder);
        Assert.False(caps.CanGroup);
    }

    [Fact]
    public void StaticCommand_HighConfidence_KnownState_IsToggleable()
    {
        var caps = CapabilityPolicy.Evaluate(SourceKind.StaticRegistryCommand, MenuState.Enabled, ParseConfidence.High);

        Assert.True(caps.CanPreview);
        Assert.True(caps.CanDisable);
        Assert.True(caps.CanRestore);
        // Deferred to v2 even though feasible.
        Assert.False(caps.CanRename);
        Assert.False(caps.CanReorder);
        Assert.False(caps.CanGroup);
    }

    [Fact]
    public void StaticCommand_LowConfidence_IsNotMutable()
    {
        var caps = CapabilityPolicy.Evaluate(SourceKind.StaticRegistryCommand, MenuState.Enabled, ParseConfidence.Low);
        Assert.True(caps.CanPreview);
        Assert.False(caps.CanDisable);
    }

    [Theory]
    [InlineData(MenuState.Unknown)]
    [InlineData(MenuState.Unsupported)]
    public void StaticCommand_AmbiguousState_IsNotMutable(MenuState state)
    {
        var caps = CapabilityPolicy.Evaluate(SourceKind.StaticRegistryCommand, state, ParseConfidence.High);
        Assert.False(caps.CanDisable);
    }

    [Fact]
    public void Reason_IsAlwaysPopulated()
    {
        var caps = CapabilityPolicy.Evaluate(SourceKind.Unknown, MenuState.Unknown, ParseConfidence.Low);
        Assert.False(string.IsNullOrWhiteSpace(caps.Reason));
    }
}
