using System.Collections.ObjectModel;
using GalgameManager.Contracts.Services;
using GalgameManager.Helpers;
using GalgameManager.Helpers.API.Market;
using GalgameManager.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace GalgameManager.Views.Dialog;

public sealed partial class PluginTopicDialog : ContentDialog
{
    private readonly Guid _pluginGuid;
    private readonly IPluginCommunityService _communityService;
    private readonly Func<Task<PickedImageFile?>> _pickImageAsync;
    private readonly bool _isEditMode;
    private readonly List<CommunityFilterOption> _categories;
    private readonly ObservableCollection<CommunityAttachmentItemViewModel> _attachments = [];
    private bool _isUploading;

    public TopicEditorResult? Result { get; private set; }

    public PluginTopicDialog(
        Guid pluginGuid,
        IPluginCommunityService communityService,
        Func<Task<PickedImageFile?>> pickImageAsync,
        bool isEditMode,
        CommunityTopicItemViewModel? existingTopic,
        string? defaultPluginVersion)
    {
        _pluginGuid = pluginGuid;
        _communityService = communityService;
        _pickImageAsync = pickImageAsync;
        _isEditMode = isEditMode;

        InitializeComponent();
        RequestedTheme = App.MainWindow?.Content is FrameworkElement element ? element.RequestedTheme : RequestedTheme;
        XamlRoot = App.MainWindow!.Content!.XamlRoot;

        _categories =
        [
            new("bug", "PluginCommunity_Category_Bug".GetLocalized()),
            new("feature", "PluginCommunity_Category_Feature".GetLocalized()),
            new("question", "PluginCommunity_Category_Question".GetLocalized()),
        ];
        CategoryComboBox.ItemsSource = _categories;
        CategoryComboBox.DisplayMemberPath = nameof(CommunityFilterOption.Label);

        Title = isEditMode
            ? "PluginTopicDialog_EditTitle".GetLocalized()
            : "PluginTopicDialog_CreateTitle".GetLocalized();
        PrimaryButtonText = isEditMode
            ? "PluginTopicDialog_Save".GetLocalized()
            : "PluginTopicDialog_Submit".GetLocalized();
        CloseButtonText = "Cancel".GetLocalized();

        if (isEditMode && existingTopic is not null)
        {
            CategoryComboBox.SelectedItem = _categories.FirstOrDefault(c => c.Key == existingTopic.Category) ?? _categories[0];
            TitleTextBox.Text = existingTopic.Title;
            BodyTextBox.Text = existingTopic.Body;
            VersionTextBox.Text = existingTopic.PluginVersion;
            AttachmentsPanel.Visibility = Visibility.Collapsed;
        }
        else
        {
            CategoryComboBox.SelectedIndex = 0;
            VersionTextBox.Text = defaultPluginVersion ?? string.Empty;
            AttachmentsList.ItemsSource = _attachments;
            UpdateAttachmentHint();
        }

        PrimaryButtonClick += OnPrimaryButtonClick;
        UpdatePrimaryButtonState();
    }

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var title = TitleTextBox.Text.Trim();
        var body = BodyTextBox.Text.Trim();
        if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(body) || _isUploading)
        {
            args.Cancel = true;
            return;
        }

        var category = (CategoryComboBox.SelectedItem as CommunityFilterOption)?.Key ?? "bug";
        Result = new TopicEditorResult
        {
            Category = category,
            Title = title,
            Body = body,
            PluginVersion = VersionTextBox.Text.Trim(),
            AttachmentIds = _isEditMode ? null : _attachments.Select(a => a.Id).ToList(),
        };
    }

    private void Input_TextChanged(object sender, TextChangedEventArgs e) => UpdatePrimaryButtonState();

    private void UpdatePrimaryButtonState()
    {
        IsPrimaryButtonEnabled = !_isUploading
                                 && !string.IsNullOrWhiteSpace(TitleTextBox.Text)
                                 && !string.IsNullOrWhiteSpace(BodyTextBox.Text);
    }

    private void UpdateAttachmentHint()
    {
        AttachmentHintText.Text = "PluginCommunity_AttachmentCountHint".GetLocalized(
            _attachments.Count, PluginStoreDetailViewModel.MaxAttachmentsPerPost);
        AddImageButton.IsEnabled = !_isUploading && _attachments.Count < PluginStoreDetailViewModel.MaxAttachmentsPerPost;
    }

    private async void AddImageButton_Click(object sender, RoutedEventArgs e)
    {
        if (_isUploading || _attachments.Count >= PluginStoreDetailViewModel.MaxAttachmentsPerPost) return;
        UploadErrorText.Visibility = Visibility.Collapsed;
        PickedImageFile? picked = await _pickImageAsync();
        if (picked is null) return;

        _isUploading = true;
        UploadProgressRing.IsActive = true;
        UploadProgressRing.Visibility = Visibility.Visible;
        UpdateAttachmentHint();
        UpdatePrimaryButtonState();

        try
        {
            CommunityAttachmentDto uploaded = await _communityService.UploadAttachmentAsync(
                _pluginGuid, picked.Bytes, picked.FileName, picked.ContentType);
            _attachments.Add(new CommunityAttachmentItemViewModel(uploaded));
        }
        catch (Exception ex)
        {
            UploadErrorText.Text = ex.Message;
            UploadErrorText.Visibility = Visibility.Visible;
        }
        finally
        {
            _isUploading = false;
            UploadProgressRing.IsActive = false;
            UploadProgressRing.Visibility = Visibility.Collapsed;
            UpdateAttachmentHint();
            UpdatePrimaryButtonState();
        }
    }

    private void RemoveAttachmentButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: CommunityAttachmentItemViewModel item })
        {
            _attachments.Remove(item);
            UpdateAttachmentHint();
        }
    }
}
