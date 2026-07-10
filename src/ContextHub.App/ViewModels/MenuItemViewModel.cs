using ContextHub.Domain;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace ContextHub.App.ViewModels;

/// <summary>Presentation wrapper around a <see cref="ContextMenuItem"/>.</summary>
public sealed class MenuItemViewModel : ObservableObject
{
    public MenuItemViewModel(ContextMenuItem model) => Model = model;

    public ContextMenuItem Model { get; private set; }

    private ImageSource? _iconImage;

    /// <summary>Real extracted icon; null until set, in which case the letter badge shows.</summary>
    public ImageSource? IconImage
    {
        get => _iconImage;
        private set
        {
            if (SetProperty(ref _iconImage, value))
            {
                OnPropertyChanged(nameof(HasIcon));
                OnPropertyChanged(nameof(HasNoIcon));
            }
        }
    }

    public bool HasIcon => _iconImage is not null;
    public bool HasNoIcon => _iconImage is null;

    /// <summary>Divider above this row, mirroring Explorer's grouping.</summary>
    public bool SeparatorBefore => Model.SeparatorBefore;

    /// <summary>Build a BitmapImage from PNG bytes. Must be called on the UI thread.</summary>
    public void SetIconPng(byte[]? png)
    {
        if (png is null || png.Length == 0)
        {
            IconImage = null;
            return;
        }
        try
        {
            var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
            using (var writer = new Windows.Storage.Streams.DataWriter(stream))
            {
                writer.WriteBytes(png);
                writer.StoreAsync().AsTask().GetAwaiter().GetResult();
                writer.DetachStream();
            }
            stream.Seek(0);

            var bitmap = new BitmapImage();
            bitmap.SetSource(stream);
            IconImage = bitmap;
        }
        catch
        {
            IconImage = null;
        }
    }

    public string Id => Model.Id;
    public string DisplayName => Model.DisplayName;

    /// <summary>Display name as Explorer renders it: access-key ampersands removed.</summary>
    public string CleanDisplayName => Model.DisplayName.Replace("&", string.Empty);

    /// <summary>First letter, used as a fallback glyph when no real icon is available.</summary>
    public string Glyph
    {
        get
        {
            var name = CleanDisplayName.TrimStart();
            return name.Length > 0 ? name[..1].ToUpperInvariant() : "?";
        }
    }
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

    // ---- Menu-preview presentation ----

    /// <summary>Dim disabled rows so the menu reads like Explorer's live state.</summary>
    public double RowOpacity => IsEnabled ? 1.0 : 0.4;

    /// <summary>Compact on/off pill text shown at the right edge of each row.</summary>
    public string StatePillText => IsEnabled ? "On" : "Off";

    /// <summary>Lock glyph shown for read-only (unsupported) entries.</summary>
    public string LockGlyph => "\uE72E"; // Segoe MDL2 lock

    /// <summary>Tooltip explaining what a click will do, or why it is read-only.</summary>
    public string RowTooltip => CanToggle
        ? $"Click to {(IsEnabled ? "disable" : "enable")}. {CommandLine}"
        : CapabilityReason;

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
