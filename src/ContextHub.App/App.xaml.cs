using ContextHub.App.Services;
using ContextHub.App.ViewModels;
using ContextHub.Application;
using ContextHub.Domain;
using ContextHub.Infrastructure;
using Microsoft.UI.Xaml;

namespace ContextHub.App;

/// <summary>
/// Application entry point and composition root. All dependencies are wired here
/// by hand (no DI container needed for a graph this small), honoring KISS.
/// </summary>
public partial class App : Microsoft.UI.Xaml.Application
{
    private Window? _window;

    public static ShellViewModel Shell { get; private set; } = null!;
    public static DialogService Dialogs { get; private set; } = null!;

    public App()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            LogStartupError("AppDomain", e.ExceptionObject as Exception);
        UnhandledException += (_, e) =>
        {
            LogStartupError("XamlUnhandled", e.Exception);
            e.Handled = true;
        };

        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            Shell = ComposeShell(new WinUiDispatcher(Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()));
            _window = new Window { Title = "ContextHub", Content = new MainPage() };
            _window.Activate();
        }
        catch (Exception ex)
        {
            LogStartupError("OnLaunched", ex);
            throw;
        }
    }

    /// <summary>Writes startup failures to %LOCALAPPDATA%\ContextHub\startup-error.log for diagnosis.</summary>
    private static void LogStartupError(string phase, Exception? ex)
    {
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ContextHub");
            Directory.CreateDirectory(dir);
            File.AppendAllText(
                Path.Combine(dir, "startup-error.log"),
                $"[{DateTimeOffset.Now:o}] {phase}: {ex}\n\n");
        }
        catch { /* logging must never mask the original failure */ }
    }

    private static ShellViewModel ComposeShell(IUiDispatcher dispatcher)
    {
        var registry = new WindowsRegistryGateway();
        var system = new WindowsSystemInfoProvider();
        var clock = new SystemClock();
        var shell = new WindowsShellRefreshService();
        var blobs = FileBlobStore.CreateDefault();

        // Scan both default and 32-bit views so nothing is hidden by bitness.
        var roots = ScanRoots.Default(RegistryViewKind.Default)
            .Concat(ScanRoots.Default(RegistryViewKind.Registry32))
            .ToList();

        var indirectStrings = new WindowsIndirectStringResolver();
        var scanner = new RegistryMenuScanner(registry, system, clock, roots, indirectStrings);
        var shellExtScanner = new ShellExtensionScanner(registry);
        var query = new MenuQueryService();
        var planner = new MutationPlanner(clock);
        var backup = new RegistryBackupStore(registry, blobs, clock);
        var directExecutor = new GatewayMutationExecutor(registry);
        var executor = new WindowsElevatedMutationExecutor(system, directExecutor);
        var toggle = new ToggleMenuItemUseCase(planner, backup, executor, shell, clock);

        Dialogs = new DialogService();
        var icons = new WindowsIconExtractor();

        return new ShellViewModel(scanner, shellExtScanner, query, toggle, shell, system, Dialogs, dispatcher, icons);
    }
}
