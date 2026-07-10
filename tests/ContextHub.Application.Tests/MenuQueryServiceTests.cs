using ContextHub.Application;
using ContextHub.Domain;
using Xunit;

namespace ContextHub.Application.Tests;

public class MenuQueryServiceTests
{
    private static ContextMenuItem Item(
        string name,
        MenuTarget target = MenuTarget.Folder,
        SourceKind kind = SourceKind.StaticRegistryCommand,
        MenuState state = MenuState.Enabled,
        TrustLevel trust = TrustLevel.Unknown,
        bool separator = false)
    {
        var loc = new SourceLocation { Hive = RegistryHive.ClassesRoot, View = RegistryViewKind.Default, KeyPath = $@"Directory\shell\{name}" };
        return MenuItemNormalizer.Normalize(new DiscoveredSource
        {
            DisplayName = name,
            Targets = target,
            Kind = kind,
            Location = loc,
            State = state,
            Trust = trust,
            IsSeparator = separator
        });
    }

    private readonly MenuQueryService _svc = new();

    private IReadOnlyList<ContextMenuItem> Sample() => new[]
    {
        Item("Cursor"),
        Item("VS Code", trust: TrustLevel.Signed),
        Item("Git Bash", target: MenuTarget.Drive),
        Item("WinRAR", state: MenuState.Disabled),
        Item("OpenAsAdmin", kind: SourceKind.ComShellExtension, state: MenuState.Unknown),
        Item("---", separator: true)
    };

    [Fact]
    public void Empty_ExcludesSeparators_ByDefault()
    {
        var result = _svc.Query(Sample(), MenuFilter.Empty);
        Assert.DoesNotContain(result, i => i.IsSeparator);
        Assert.Equal(5, result.Count);
    }

    [Fact]
    public void Search_MatchesSubstring_CaseInsensitive()
    {
        var result = _svc.Query(Sample(), new MenuFilter { SearchText = "cur" });
        Assert.Single(result);
        Assert.Equal("Cursor", result[0].DisplayName);
    }

    [Fact]
    public void Filter_ByTarget()
    {
        var result = _svc.Query(Sample(), new MenuFilter { Target = MenuTarget.Drive });
        Assert.Single(result);
        Assert.Equal("Git Bash", result[0].DisplayName);
    }

    [Fact]
    public void Filter_ByState()
    {
        var result = _svc.Query(Sample(), new MenuFilter { State = MenuState.Disabled });
        Assert.Single(result);
        Assert.Equal("WinRAR", result[0].DisplayName);
    }

    [Fact]
    public void Filter_BySourceKind()
    {
        var result = _svc.Query(Sample(), new MenuFilter { SourceKind = SourceKind.ComShellExtension });
        Assert.Single(result);
    }

    [Fact]
    public void Filter_ByTrust()
    {
        var result = _svc.Query(Sample(), new MenuFilter { Trust = TrustLevel.Signed });
        Assert.Single(result);
        Assert.Equal("VS Code", result[0].DisplayName);
    }

    [Fact]
    public void Result_IsSortedByDisplayName()
    {
        var result = _svc.Query(Sample(), MenuFilter.Empty);
        var names = result.Select(i => i.DisplayName).ToList();
        var sorted = names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        Assert.Equal(sorted, names);
    }

    [Fact]
    public void Query_IsResponsive_On5000Items()
    {
        var many = Enumerable.Range(0, 5000).Select(i => Item($"Item{i:D5}")).ToList();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var result = _svc.Query(many, new MenuFilter { SearchText = "item0123" });
        sw.Stop();
        Assert.NotEmpty(result);
        Assert.True(sw.ElapsedMilliseconds < 100, $"Query took {sw.ElapsedMilliseconds} ms");
    }
}
