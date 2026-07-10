using System.Collections.ObjectModel;
using ContextHub.App.Services;
using ContextHub.Application;
using ContextHub.Domain;

namespace ContextHub.App.ViewModels;

/// <summary>A sidebar category that maps to a scan target (or "all").</summary>
public sealed record CategoryOption(string Label, MenuTarget? Target, SourceKind? Kind);

/// <summary>
/// Main window ViewModel. Owns the loaded snapshot, the current filter, the visible
/// list, the selected item, and the commands for scanning and toggling. All mutation
/// goes through the same safe use case exercised by the test suite.
/// </summary>
public sealed class ShellViewModel : ObservableObject
{
    private readonly IMenuSourceScanner _scanner;
    private readonly ShellExtensionScanner _shellExtScanner;
    private readonly MenuQueryService _query;
    private readonly ToggleMenuItemUseCase _toggle;
    private readonly IShellRefreshService _shell;
    private readonly ISystemInfoProvider _system;
    private readonly IDialogService _dialogs;
    private readonly IUiDispatcher _dispatcher;
    private readonly IIconImageProvider? _icons;

    private IReadOnlyList<ContextMenuItem> _allItems = Array.Empty<ContextMenuItem>();

    /// <summary>PNG bytes per item id, extracted once per scan and reused on filtering.</summary>
    private Dictionary<string, byte[]> _iconCache = new(StringComparer.Ordinal);

    public ShellViewModel(
        IMenuSourceScanner scanner,
        ShellExtensionScanner shellExtScanner,
        MenuQueryService query,
        ToggleMenuItemUseCase toggle,
        IShellRefreshService shell,
        ISystemInfoProvider system,
        IDialogService dialogs,
        IUiDispatcher? dispatcher = null,
        IIconImageProvider? icons = null)
    {
        _scanner = scanner;
        _shellExtScanner = shellExtScanner;
        _query = query;
        _toggle = toggle;
        _shell = shell;
        _system = system;
        _dialogs = dialogs;
        _dispatcher = dispatcher ?? new ImmediateDispatcher();
        _icons = icons;

        Categories = new ObservableCollection<CategoryOption>
        {
            new("All", null, null),
            new("File", MenuTarget.AllFiles, null),
            new("Folder", MenuTarget.Folder, null),
            new("Folder background", MenuTarget.DirectoryBackground, null),
            new("Drive", MenuTarget.Drive, null),
            new("Desktop", MenuTarget.Desktop, null),
            new("Shell extensions", null, SourceKind.ComShellExtension)
        };
        _selectedCategory = Categories[0];

        Items = new ObservableCollection<MenuItemViewModel>();
        Preview = new ObservableCollection<MenuItemViewModel>();

        ScanCommand = new RelayCommand(_ => ScanAsync());
        ToggleCommand = new RelayCommand(_ => ToggleSelectedAsync(), _ => SelectedItem?.CanToggle == true);
        ToggleItemCommand = new RelayCommand(o => ToggleItemAsync(o as MenuItemViewModel));
        RestartExplorerCommand = new RelayCommand(_ => RestartExplorerAsync());
    }

    public ObservableCollection<CategoryOption> Categories { get; }
    public ObservableCollection<MenuItemViewModel> Items { get; }
    public ObservableCollection<MenuItemViewModel> Preview { get; }

    public RelayCommand ScanCommand { get; }
    public RelayCommand ToggleCommand { get; }
    public RelayCommand ToggleItemCommand { get; }
    public RelayCommand RestartExplorerCommand { get; }

    private CategoryOption _selectedCategory;
    public CategoryOption SelectedCategory
    {
        get => _selectedCategory;
        set { if (SetProperty(ref _selectedCategory, value)) ApplyFilter(); }
    }

    private string _searchText = string.Empty;
    public string SearchText
    {
        get => _searchText;
        set { if (SetProperty(ref _searchText, value)) ApplyFilter(); }
    }

    private MenuItemViewModel? _selectedItem;
    public MenuItemViewModel? SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (SetProperty(ref _selectedItem, value))
            {
                OnPropertyChanged(nameof(HasSelection));
                ToggleCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool HasSelection => SelectedItem is not null;

    private bool _isBusy;
    public bool IsBusy
    {
        get => _isBusy;
        set { if (SetProperty(ref _isBusy, value)) OnPropertyChanged(nameof(IsNotBusy)); }
    }

    public bool IsNotBusy => !IsBusy;

    private string _statusText = "Ready. Click Scan to load context menu entries.";
    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    private int _totalCount;
    public int TotalCount { get => _totalCount; set => SetProperty(ref _totalCount, value); }

    private int _visibleCount;
    public int VisibleCount { get => _visibleCount; set => SetProperty(ref _visibleCount, value); }

    /// <summary>Runs the full discovery scan on a background thread.</summary>
    public async Task ScanAsync()
    {
        IsBusy = true;
        StatusText = "Scanning registry...";
        try
        {
            var (snapshot, extras) = await Task.Run(async () =>
            {
                var snap = await _scanner.ScanAsync();
                var ext = _shellExtScanner.Discover();
                return (snap, ext);
            });

            _allItems = MenuDeduplicator.Collapse(snapshot.Items.Concat(extras).ToList());

            // Extract real icons off the UI thread; cache PNG bytes per item id.
            var iconCache = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            if (_icons is not null)
            {
                await Task.Run(() =>
                {
                    foreach (var item in _allItems)
                    {
                        try
                        {
                            var png = _icons.GetIconPng(item.IconReference, item.Command?.Executable);
                            if (png is not null)
                                iconCache[item.Id] = png;
                        }
                        catch { /* icon is cosmetic; never fail a scan over it */ }
                    }
                });
            }

            _dispatcher.Post(() =>
            {
                _iconCache = iconCache;
                TotalCount = _allItems.Count;
                ApplyFilter();
                var warning = snapshot.IsPartial ? " (partial: some keys were not readable)" : string.Empty;
                StatusText = $"Found {_allItems.Count} entries on {_system.OsBuild} {_system.Architecture}{warning}.";
            });
        }
        catch (Exception ex)
        {
            StatusText = $"Scan failed: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Filters the loaded snapshot and rebuilds the visible list and preview.</summary>
    public void ApplyFilter()
    {
        var filter = new MenuFilter
        {
            SearchText = string.IsNullOrWhiteSpace(SearchText) ? null : SearchText,
            Target = SelectedCategory.Target,
            SourceKind = SelectedCategory.Kind
        };

        var filtered = _query.Query(_allItems, filter);

        Items.Clear();
        foreach (var item in filtered)
        {
            var vm = new MenuItemViewModel(item);
            if (_iconCache.TryGetValue(item.Id, out var png))
                vm.SetIconPng(png);
            Items.Add(vm);
        }

        VisibleCount = Items.Count;

        // Preview = the enabled, non-separator entries in display order (a simulated menu).
        Preview.Clear();
        foreach (var vm in Items.Where(i => i.IsEnabled))
            Preview.Add(vm);

        if (SelectedItem is not null)
            SelectedItem = Items.FirstOrDefault(i => i.Id == SelectedItem.Id);
    }

    private Task ToggleSelectedAsync() => ToggleItemAsync(SelectedItem);

    /// <summary>Toggle a specific item (invoked by clicking a row in the menu preview).</summary>
    private async Task ToggleItemAsync(MenuItemViewModel? target)
    {
        if (target is null || !target.CanToggle)
            return;

        var kind = target.IsEnabled ? MutationKind.Disable : MutationKind.Enable;
        var verb = kind == MutationKind.Disable ? "disable" : "enable";

        var elevationNote = target.Model.Location.Hive is RegistryHive.LocalMachine or RegistryHive.ClassesRoot
            ? "\n\nThis entry lives in a machine-wide location and may require administrator rights."
            : string.Empty;

        var confirmed = await _dialogs.ConfirmAsync(
            $"{char.ToUpper(verb[0])}{verb[1..]} \"{target.DisplayName}\"?",
            $"ContextHub will back up the affected registry values first, then {verb} this entry. " +
            $"You can revert this at any time.{elevationNote}",
            confirmText: char.ToUpper(verb[0]) + verb[1..]);

        if (!confirmed)
            return;

        IsBusy = true;
        StatusText = $"Applying {verb}...";
        try
        {
            var receipt = await Task.Run(() => _toggle.ExecuteAsync(target.Model, kind));

            if (receipt.Verified)
            {
                StatusText = $"{target.DisplayName} {verb}d successfully.";
                await ScanAsync();
            }
            else
            {
                var recovery = receipt.RolledBack
                    ? "Your registry was safely rolled back to its original state."
                    : "WARNING: automatic rollback did not complete. Use the backup to recover manually.";
                await _dialogs.NotifyAsync("Change not applied",
                    $"{receipt.FailureReason}\n\n{recovery}");
                StatusText = $"Failed to {verb} {target.DisplayName}.";
            }
        }
        catch (MutationNotAllowedException ex)
        {
            await _dialogs.NotifyAsync("Not supported", ex.Message);
        }
        catch (Exception ex)
        {
            await _dialogs.NotifyAsync("Unexpected error", ex.Message);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RestartExplorerAsync()
    {
        var confirmed = await _dialogs.ConfirmAsync(
            "Restart Windows Explorer?",
            "This closes and reopens Explorer so context menu changes take effect immediately. " +
            "Open Explorer windows will close.",
            confirmText: "Restart");
        if (!confirmed)
            return;

        await _shell.RestartExplorerAsync();
        StatusText = "Explorer restarted.";
    }
}
