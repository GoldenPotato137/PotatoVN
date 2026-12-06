using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.System;
using GalgameManager.Contracts.Services;
using GalgameManager.Helpers;
using GalgameManager.Models;
using GalgameManager.ViewModels;
using GalgameManager.Views.Dialog;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;

namespace GalgameManager.Views;

public sealed partial class PluginStoreDetailPage : Page
{
    public PluginStoreDetailViewModel ViewModel { get; }

    public PluginStoreDetailPage()
    {
        ViewModel = App.GetService<PluginStoreDetailViewModel>();
        DataContext = ViewModel;
        InitializeComponent();

        ViewModel.ShowTopicEditorAsync = ShowTopicEditorDialogAsync;
        ViewModel.ShowReplyEditorAsync = ShowReplyEditorDialogAsync;
        ViewModel.ConfirmActionAsync = ShowConfirmDialogAsync;
        ViewModel.PickImageFileAsync = PickImageFileAsync;
        ViewModel.PreviewAttachmentAsync = ShowAttachmentPreviewDialogAsync;
        ViewModel.OpenExternalUrl = OpenExternalUrl;
    }

    private void DetailTabBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        ViewModel.SelectedTabIndex = sender.SelectedItem == DiscussionsTabItem ? 1 : 0;
    }

    private void TopicSearchBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
            ViewModel.SearchTopicsCommand.Execute(null);
    }

    private void InstallVersionButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: StorePluginVersion version })
            ViewModel.InstallSpecificVersionCommand.Execute(version);
    }

    private void TopicItemButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: CommunityTopicItemViewModel topic })
            ViewModel.OpenTopicCommand.Execute(topic);
    }

    private void EditReplyButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: CommunityReplyItemViewModel reply })
            ViewModel.EditReplyCommand.Execute(reply);
    }

    private void DeleteReplyButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: CommunityReplyItemViewModel reply })
            ViewModel.DeleteReplyCommand.Execute(reply);
    }

    private void AttachmentButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: CommunityAttachmentItemViewModel attachment })
            ViewModel.OpenAttachmentCommand.Execute(attachment);
    }

    private void RemovePendingReplyAttachment_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: CommunityAttachmentItemViewModel attachment })
            ViewModel.RemovePendingReplyAttachmentCommand.Execute(attachment);
    }

    private async Task<TopicEditorResult?> ShowTopicEditorDialogAsync(
        bool isEditMode,
        CommunityTopicItemViewModel? existing,
        string? defaultVersion)
    {
        IPluginCommunityService communityService = App.GetService<IPluginCommunityService>();
        PluginTopicDialog dialog = new(
            ViewModel.Plugin.Id,
            communityService,
            PickImageFileAsync,
            isEditMode,
            existing,
            defaultVersion);
        ContentDialogResult res = await dialog.ShowAsync();
        return res == ContentDialogResult.Primary ? dialog.Result : null;
    }

    private static async Task<string?> ShowReplyEditorDialogAsync(string initialBody)
    {
        PluginReplyEditDialog dialog = new(initialBody);
        ContentDialogResult res = await dialog.ShowAsync();
        return res == ContentDialogResult.Primary ? dialog.EditedBody : null;
    }

    private static async Task<bool> ShowConfirmDialogAsync(string title, string content)
    {
        ContentDialog dialog = new()
        {
            Title = title,
            Content = content,
            PrimaryButtonText = "Yes".GetLocalized(),
            CloseButtonText = "Cancel".GetLocalized(),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = App.MainWindow!.Content!.XamlRoot,
            RequestedTheme = App.MainWindow?.Content is FrameworkElement el ? el.RequestedTheme : ElementTheme.Default,
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private static async Task<PickedImageFile?> PickImageFileAsync()
    {
        FileOpenPicker picker = new()
        {
            ViewMode = PickerViewMode.Thumbnail,
            SuggestedStartLocation = PickerLocationId.PicturesLibrary,
        };
        WinRT.Interop.InitializeWithWindow.Initialize(picker, App.MainWindow!.GetWindowHandle());
        picker.FileTypeFilter.Add(".png");
        picker.FileTypeFilter.Add(".jpg");
        picker.FileTypeFilter.Add(".jpeg");
        picker.FileTypeFilter.Add(".webp");
        picker.FileTypeFilter.Add(".gif");

        StorageFile? file = await picker.PickSingleFileAsync();
        if (file is null) return null;

        await using Stream stream = await file.OpenStreamForReadAsync();
        using MemoryStream ms = new();
        await stream.CopyToAsync(ms);
        return new PickedImageFile
        {
            Bytes = ms.ToArray(),
            FileName = file.Name,
            ContentType = GuessImageMime(file.FileType),
        };
    }

    private static string GuessImageMime(string? extension) => (extension ?? string.Empty).ToLowerInvariant() switch
    {
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".webp" => "image/webp",
        ".gif" => "image/gif",
        _ => "application/octet-stream",
    };

    private static async Task ShowAttachmentPreviewDialogAsync(CommunityAttachmentItemViewModel attachment)
    {
        if (!Uri.TryCreate(attachment.Url, UriKind.Absolute, out Uri? uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return;

        ScrollViewer viewer = new()
        {
            MaxHeight = 560,
            MaxWidth = 820,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = new Image
            {
                Source = new BitmapImage(uri),
                Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform,
                MaxHeight = 540,
            },
        };

        ContentDialog dialog = new()
        {
            Title = attachment.Filename,
            Content = viewer,
            PrimaryButtonText = "PluginCommunity_OpenInBrowser".GetLocalized(),
            CloseButtonText = "PluginCommunity_Close".GetLocalized(),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = App.MainWindow!.Content!.XamlRoot,
            RequestedTheme = App.MainWindow?.Content is FrameworkElement el ? el.RequestedTheme : ElementTheme.Default,
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            _ = Launcher.LaunchUriAsync(uri);
    }

    private static void OpenExternalUrl(string rawUrl)
    {
        if (Uri.TryCreate(rawUrl, UriKind.Absolute, out Uri? uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            _ = Launcher.LaunchUriAsync(uri);
        }
    }
}
