using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace ContextHub.App.Services;

/// <summary>Abstracts confirmation/notification dialogs so ViewModels stay UI-agnostic.</summary>
public interface IDialogService
{
    XamlRoot? XamlRoot { get; set; }
    Task<bool> ConfirmAsync(string title, string message, string confirmText = "Confirm");
    Task NotifyAsync(string title, string message);
}

/// <summary>ContentDialog-based implementation.</summary>
public sealed class DialogService : IDialogService
{
    public XamlRoot? XamlRoot { get; set; }

    public async Task<bool> ConfirmAsync(string title, string message, string confirmText = "Confirm")
    {
        if (XamlRoot is null)
            return false;

        var dialog = new ContentDialog
        {
            Title = title,
            Content = message,
            PrimaryButtonText = confirmText,
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot
        };
        var result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary;
    }

    public async Task NotifyAsync(string title, string message)
    {
        if (XamlRoot is null)
            return;

        var dialog = new ContentDialog
        {
            Title = title,
            Content = message,
            CloseButtonText = "OK",
            XamlRoot = XamlRoot
        };
        await dialog.ShowAsync();
    }
}
