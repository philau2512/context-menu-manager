using ContextHub.Domain;

namespace ContextHub.App.ViewModels;

/// <summary>Presentation wrapper around a <see cref="ContextMenuItem"/>.</summary>
public sealed class MenuItemViewModel : ObservableObject
{
    public MenuItemViewModel(ContextMenuItem model) => Model = model;

    public ContextMenuItem Model { get; private set; }

    public string Id => Model.Id;
    public string DisplayName => Model.DisplayName;
    public string SourceKindLabel => Model.SourceKind switch
    {
        SourceKind.StaticRegistryCommand => "Registry command",
        SourceKind.ComShellExtension => "Shell extension (COM)",
        SourceKind.ExplorerCommand => "Explorer command",
        _ => "Unknown"
    };

    public string TargetLabel => Model.Targets.ToString();
    public string StateLabel => Model.State.ToString();
    public string TrustLabel => Model.Trust.ToString();
    public string? Vendor => Model.Vendor;
    public string LocationLabel => Model.Location.ToString();
    public string? CommandLine => Model.Command?.RawCommandLine;
    public string CapabilityReason => Model.Capabilities.Reason;

    public bool IsEnabled => Model.State == MenuState.Enabled;
    public bool IsDisabled => Model.State == MenuState.Disabled;
    public bool CanToggle => Model.Capabilities.CanDisable || Model.Capabilities.CanRestore;

    /// <summary>True when the entry is dynamic/unsupported and should show a caution badge.</summary>
    public bool IsUnsupported => Model.SourceKind != SourceKind.StaticRegistryCommand;

    public string ToggleActionLabel => IsEnabled ? "Disable" : "Enable";

    /// <summary>Swap in an updated model after a rescan and refresh all bindings.</summary>
    public void UpdateModel(ContextMenuItem model)
    {
        Model = model;
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(StateLabel));
        OnPropertyChanged(nameof(IsEnabled));
        OnPropertyChanged(nameof(IsDisabled));
        OnPropertyChanged(nameof(CanToggle));
        OnPropertyChanged(nameof(ToggleActionLabel));
        OnPropertyChanged(nameof(CapabilityReason));
    }
}
