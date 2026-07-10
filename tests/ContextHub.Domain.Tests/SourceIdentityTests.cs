using ContextHub.Domain;
using Xunit;

namespace ContextHub.Domain.Tests;

public class SourceIdentityTests
{
    private static SourceLocation Loc(string path, RegistryViewKind view = RegistryViewKind.Default, string? clsid = null) => new()
    {
        Hive = RegistryHive.ClassesRoot,
        View = view,
        KeyPath = path,
        Clsid = clsid
    };

    [Fact]
    public void Compute_IsDeterministic_Across1000Runs()
    {
        var loc = Loc(@"Directory\shell\Cursor");
        var first = SourceIdentity.Compute(loc, SourceKind.StaticRegistryCommand);

        for (var i = 0; i < 1000; i++)
            Assert.Equal(first, SourceIdentity.Compute(loc, SourceKind.StaticRegistryCommand));
    }

    [Fact]
    public void Compute_IsCaseInsensitive_OnKeyPath()
    {
        var lower = SourceIdentity.Compute(Loc(@"directory\shell\cursor"), SourceKind.StaticRegistryCommand);
        var upper = SourceIdentity.Compute(Loc(@"DIRECTORY\SHELL\CURSOR"), SourceKind.StaticRegistryCommand);
        Assert.Equal(lower, upper);
    }

    [Fact]
    public void Compute_IgnoresTrailingBackslash()
    {
        var a = SourceIdentity.Compute(Loc(@"Directory\shell\Cursor"), SourceKind.StaticRegistryCommand);
        var b = SourceIdentity.Compute(Loc(@"Directory\shell\Cursor\"), SourceKind.StaticRegistryCommand);
        Assert.Equal(a, b);
    }

    [Fact]
    public void Compute_DiffersBy32And64Views()
    {
        var v32 = SourceIdentity.Compute(Loc(@"Directory\shell\Cursor", RegistryViewKind.Registry32), SourceKind.StaticRegistryCommand);
        var v64 = SourceIdentity.Compute(Loc(@"Directory\shell\Cursor", RegistryViewKind.Registry64), SourceKind.StaticRegistryCommand);
        Assert.NotEqual(v32, v64);
    }

    [Fact]
    public void Compute_DiffersBySourceKind()
    {
        var loc = Loc(@"Directory\shell\Cursor");
        var stat = SourceIdentity.Compute(loc, SourceKind.StaticRegistryCommand);
        var com = SourceIdentity.Compute(loc, SourceKind.ComShellExtension);
        Assert.NotEqual(stat, com);
    }

    [Fact]
    public void Compute_ReturnsLowercaseHex64()
    {
        var id = SourceIdentity.Compute(Loc(@"Directory\shell\Cursor"), SourceKind.StaticRegistryCommand);
        Assert.Equal(64, id.Length);
        Assert.All(id, c => Assert.True(Uri.IsHexDigit(c) && !char.IsUpper(c)));
    }
}
