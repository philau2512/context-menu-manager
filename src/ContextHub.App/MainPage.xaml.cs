using ContextHub.App.ViewModels;
using Microsoft.UI.Xaml.Controls;

namespace ContextHub.App;

/// <summary>
/// Main page code-behind. Exposes the shared <see cref="ShellViewModel"/> for
/// x:Bind and wires the dialog service's XamlRoot once loaded so ContentDialogs
/// can be shown.
/// </summary>
public sealed partial class MainPage : Page
{
    public ShellViewModel Vm => App.Shell;

    public MainPage()
    {
        InitializeComponent();
        Loaded += (_, _) => App.Dialogs.XamlRoot = Root.XamlRoot;
    }
}
