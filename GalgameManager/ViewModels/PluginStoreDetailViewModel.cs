using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GalgameManager.Contracts.Services;
using GalgameManager.Contracts.ViewModels;
using GalgameManager.Enums;
using GalgameManager.Helpers;
using GalgameManager.Helpers.API.Market;
using GalgameManager.Models;
using GalgameManager.Models.BgTasks;
using Microsoft.UI.Xaml.Controls;

namespace GalgameManager.ViewModels;

public sealed class CommunityFilterOption(string key, string label)
{
    public string Key { get; } = key;
    public string Label { get; } = label;
    public override string ToString() => Label;
}

public sealed partial class CommunityAttachmentItemViewModel(CommunityAttachmentDto dto) : ObservableObject
{
    public string Id { get; } = dto.Id;
    public string Filename { get; } = dto.Filename;
    public string ContentType { get; } = dto.ContentType;
    public long Size { get; } = dto.Size;
    public string Url { get; } = dto.Url;
    public DateTime? CreatedAt { get; } = dto.CreatedAt?.ToLocalTime();
}

public sealed partial class CommunityReplyItemViewModel : ObservableObject
{
    public string Id { get; }
    public string TopicId { get; }
    [ObservableProperty] private string _body;
    public string AuthorId { get; }
    public string AuthorName { get; }
    public string AuthorAvatar { get; }
    public bool IsPluginAuthor { get; }
    public bool CanEdit { get; }
    public bool CanDelete { get; }
    public bool HasAttachments => Attachments.Count > 0;
    public ObservableCollection<CommunityAttachmentItemViewModel> Attachments { get; } = [];
    public string CreatedAtText { get; }
    [ObservableProperty] private string _updatedHint = string.Empty;

    public CommunityReplyItemViewModel(CommunityReplyDto dto)
    {
        Id = dto.Id;
        TopicId = dto.TopicId;
        _body = dto.Body;
        AuthorId = dto.Author.Id;
        AuthorName = string.IsNullOrWhiteSpace(dto.Author.Username) ? "PluginCommunity_UnknownUser".GetLocalized() : dto.Author.Username;
        AuthorAvatar = dto.Author.Avatar;
        IsPluginAuthor = dto.Author.IsPluginAuthor;
        CanEdit = dto.Permissions.CanEdit;
        CanDelete = dto.Permissions.CanDelete;
        CreatedAtText = FormatTime(dto.CreatedAt);
        UpdateEditedHint(dto.CreatedAt, dto.UpdatedAt);
        foreach (CommunityAttachmentDto att in dto.Attachments)
            Attachments.Add(new CommunityAttachmentItemViewModel(att));
    }

    public void UpdateFrom(CommunityReplyDto dto)
    {
        Body = dto.Body;
        UpdateEditedHint(dto.CreatedAt, dto.UpdatedAt);
    }

    private void UpdateEditedHint(DateTime? created, DateTime? updated)
    {
        UpdatedHint = updated.HasValue && created.HasValue && (updated.Value - created.Value).TotalSeconds > 5
            ? "PluginCommunity_Edited".GetLocalized()
            : string.Empty;
    }

    private static string FormatTime(DateTime? dt) =>
        dt.HasValue ? dt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm") : string.Empty;
}

public sealed partial class CommunityTopicItemViewModel : ObservableObject
{
    public string Id { get; }
    public string TopicItemAutomationId => $"TopicItem_{Id}";
    public Guid PluginGuid { get; }
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CategoryText))] private string _category;
    [ObservableProperty] private string _title;
    [ObservableProperty] private string _body;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasPluginVersion))] private string _pluginVersion;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(StatusText))] private string _status;
    [ObservableProperty] private bool _pinned;
    [ObservableProperty] private bool _locked;
    [ObservableProperty] private int _replyCount;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasAttachmentCount))] private int _attachmentCount;

    public string AuthorId { get; }
    public string AuthorName { get; }
    public string AuthorAvatar { get; }
    public bool IsPluginAuthor { get; }
    public CommunityTopicPermissionsDto Permissions { get; private set; }
    public bool CanEdit => Permissions.CanEdit;
    public bool CanChangeStatus => Permissions.CanChangeStatus;
    public bool CanPin => Permissions.CanPin;
    public bool CanLock => Permissions.CanLock;
    public bool CanDelete => Permissions.CanDelete;
    public bool CanReply => Permissions.CanReply;
    public bool HasAnyManagementPermission => CanEdit || CanChangeStatus || CanPin || CanLock || CanDelete;
    public bool HasPluginVersion => !string.IsNullOrWhiteSpace(PluginVersion);
    public bool HasAttachmentCount => AttachmentCount > 0;
    public bool HasAttachments => Attachments.Count > 0;
    public ObservableCollection<CommunityAttachmentItemViewModel> Attachments { get; } = [];
    public string CreatedAtText { get; }
    public string LastActivityText { get; }
    public string CategoryText => GetCategoryLocalized(Category);
    public string StatusText => GetStatusLocalized(Status);

    public CommunityTopicItemViewModel(CommunityTopicDto dto)
    {
        Id = dto.Id;
        PluginGuid = dto.PluginGuid;
        _category = dto.Category;
        _title = dto.Title;
        _body = dto.Body;
        _pluginVersion = dto.PluginVersion;
        _status = dto.Status;
        _pinned = dto.Pinned;
        _locked = dto.Locked;
        _replyCount = dto.ReplyCount;
        _attachmentCount = dto.AttachmentCount > 0 ? dto.AttachmentCount : dto.Attachments.Count;
        AuthorId = dto.Author.Id;
        AuthorName = string.IsNullOrWhiteSpace(dto.Author.Username) ? "PluginCommunity_UnknownUser".GetLocalized() : dto.Author.Username;
        AuthorAvatar = dto.Author.Avatar;
        IsPluginAuthor = dto.Author.IsPluginAuthor;
        Permissions = dto.Permissions;
        CreatedAtText = FormatTime(dto.CreatedAt);
        LastActivityText = FormatTime(dto.LastActivityAt ?? dto.CreatedAt);
        foreach (CommunityAttachmentDto att in dto.Attachments)
            Attachments.Add(new CommunityAttachmentItemViewModel(att));
    }

    public void UpdateFrom(CommunityTopicDto dto)
    {
        Category = dto.Category;
        Title = dto.Title;
        Body = dto.Body;
        PluginVersion = dto.PluginVersion;
        Status = dto.Status;
        Pinned = dto.Pinned;
        Locked = dto.Locked;
        ReplyCount = dto.ReplyCount;
        if (dto.Attachments.Count > 0 || dto.AttachmentCount > 0)
            AttachmentCount = dto.AttachmentCount > 0 ? dto.AttachmentCount : dto.Attachments.Count;
        Permissions = dto.Permissions;
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(CanChangeStatus));
        OnPropertyChanged(nameof(CanPin));
        OnPropertyChanged(nameof(CanLock));
        OnPropertyChanged(nameof(CanDelete));
        OnPropertyChanged(nameof(CanReply));
        OnPropertyChanged(nameof(HasAnyManagementPermission));
        if (dto.Attachments.Count > 0)
        {
            Attachments.Clear();
            foreach (CommunityAttachmentDto att in dto.Attachments)
                Attachments.Add(new CommunityAttachmentItemViewModel(att));
            OnPropertyChanged(nameof(HasAttachments));
        }
    }

    public static string GetCategoryLocalized(string? category) => category switch
    {
        "feature" => "PluginCommunity_Category_Feature".GetLocalized(),
        "question" => "PluginCommunity_Category_Question".GetLocalized(),
        _ => "PluginCommunity_Category_Bug".GetLocalized(),
    };

    public static string GetStatusLocalized(string? status) => status switch
    {
        "resolved" => "PluginCommunity_Status_Resolved".GetLocalized(),
        "closed" => "PluginCommunity_Status_Closed".GetLocalized(),
        _ => "PluginCommunity_Status_Open".GetLocalized(),
    };

    private static string FormatTime(DateTime? dt) =>
        dt.HasValue ? dt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm") : string.Empty;
}

public sealed class TopicEditorResult
{
    public string Category { get; init; } = "bug";
    public string Title { get; init; } = string.Empty;
    public string Body { get; init; } = string.Empty;
    public string? PluginVersion { get; init; }
    public List<string>? AttachmentIds { get; init; }
}

public sealed class PickedImageFile
{
    public byte[] Bytes { get; init; } = [];
    public string FileName { get; init; } = string.Empty;
    public string ContentType { get; init; } = string.Empty;
}

public partial class PluginStoreDetailViewModel : ObservableRecipient, INavigationAware
{
    public const int MaxAttachmentsPerPost = 4;

    private readonly IInfoService _infoService;
    private readonly IBgTaskService _bgTaskService;
    private readonly IPluginService _pluginService;
    private readonly ILocalSettingsService _settingsService;
    private readonly IPluginCommunityService _communityService;
    private readonly INavigationService _navigationService;

    [ObservableProperty] private StorePlugin _plugin = new();
    [ObservableProperty] private StorePluginVersion? _selectedVersion;
    [ObservableProperty] private string _primaryActionText = string.Empty;
    [ObservableProperty] private bool _canExecutePrimaryAction;
    [ObservableProperty] private bool _isInstalling;

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasDeveloper))] private string? _developer;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasDeveloperUrl))] private string? _developerUrl;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasCustomProjectUrl))] private string? _customProjectUrl;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasStoreUrl))] private string? _storeUrl;
    public bool HasDeveloper => !string.IsNullOrWhiteSpace(Developer);
    public bool HasDeveloperUrl => !string.IsNullOrWhiteSpace(DeveloperUrl);
    public bool HasCustomProjectUrl => !string.IsNullOrWhiteSpace(CustomProjectUrl);
    public bool HasStoreUrl => !string.IsNullOrWhiteSpace(StoreUrl);
    public ObservableCollection<string> LocalizedTypes { get; } = [];

    // 认证与互动状态
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CanInteract), nameof(ShowAuthHint))]
    private PluginCommunityAuthStatus _authStatus = PluginCommunityAuthStatus.NotLoggedIn;
    public bool CanInteract => AuthStatus == PluginCommunityAuthStatus.OfficialLoggedIn;
    public bool ShowAuthHint => AuthStatus != PluginCommunityAuthStatus.OfficialLoggedIn;
    [ObservableProperty] private string _authHintMessage = string.Empty;
    [ObservableProperty] private bool _isLikeBusy;
    [ObservableProperty] private bool _isBookmarkBusy;
    [ObservableProperty] private bool _emailNotifyCommunity = true;
    [ObservableProperty] private bool _isNotificationBusy;
    private bool _suppressNotifySettingSave;

    // 选项卡（0=详情与版本，1=讨论与反馈）
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsOverviewTabSelected), nameof(IsDiscussionsTabSelected))]
    private int _selectedTabIndex;
    public bool IsOverviewTabSelected => SelectedTabIndex == 0;
    public bool IsDiscussionsTabSelected => SelectedTabIndex == 1;

    // 讨论列表
    public ObservableCollection<CommunityTopicItemViewModel> Topics { get; } = [];
    public List<CommunityFilterOption> CategoryFilters { get; }
    public List<CommunityFilterOption> StatusFilters { get; }
    public List<CommunityFilterOption> EditableStatuses { get; }
    [ObservableProperty] private CommunityFilterOption _selectedCategoryFilter;
    [ObservableProperty] private CommunityFilterOption _selectedStatusFilter;
    [ObservableProperty] private string _topicSearchQuery = string.Empty;
    [ObservableProperty] private bool _isTopicsLoading;
    [ObservableProperty] private bool _showTopicsEmpty;
    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _totalPages = 1;
    [ObservableProperty] private bool _hasMultiplePages;
    [ObservableProperty] private bool _canGoPrevPage;
    [ObservableProperty] private bool _canGoNextPage;
    [ObservableProperty] private string _pageSummaryText = "1 / 1";
    [ObservableProperty] private string _topicsTabTitle = string.Empty;
    [ObservableProperty] private string _topicCountsSummary = string.Empty;

    // 讨论详情
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsTopicListVisible))]
    private bool _isTopicDetailOpen;
    public bool IsTopicListVisible => !IsTopicDetailOpen;
    [ObservableProperty] private CommunityTopicItemViewModel? _selectedTopic;
    [ObservableProperty] private CommunityFilterOption? _selectedTopicStatusOption;
    [ObservableProperty] private bool _isTopicDetailLoading;
    [ObservableProperty] private bool _selectedTopicMuted;
    [ObservableProperty] private bool _isMuteBusy;
    [ObservableProperty] private bool _isStatusUpdating;
    public ObservableCollection<CommunityReplyItemViewModel> Replies { get; } = [];
    [ObservableProperty] private bool _showNoRepliesHint;
    [ObservableProperty] private bool _showTopicLockedHint;
    private bool _suppressStatusOptionChange;

    // 回复编辑器
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CanSubmitReply))]
    private string _replyDraftBody = string.Empty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CanSubmitReply))]
    private bool _isSubmittingReply;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CanAddReplyAttachment))]
    private bool _isUploadingReplyAttachment;
    public ObservableCollection<CommunityAttachmentItemViewModel> PendingReplyAttachments { get; } = [];
    public bool HasPendingReplyAttachments => PendingReplyAttachments.Count > 0;
    public bool CanAddReplyAttachment => !IsUploadingReplyAttachment && PendingReplyAttachments.Count < MaxAttachmentsPerPost;
    public bool CanSubmitReply => !IsSubmittingReply && !string.IsNullOrWhiteSpace(ReplyDraftBody);

    // UI 交互回调（由 Page 代码后置挂载，便于单元测试替换）
    public Func<bool, CommunityTopicItemViewModel?, string?, Task<TopicEditorResult?>>? ShowTopicEditorAsync { get; set; }
    public Func<string, Task<string?>>? ShowReplyEditorAsync { get; set; }
    public Func<string, string, Task<bool>>? ConfirmActionAsync { get; set; }
    public Func<Task<PickedImageFile?>>? PickImageFileAsync { get; set; }
    public Func<CommunityAttachmentItemViewModel, Task>? PreviewAttachmentAsync { get; set; }
    public Action<string>? OpenExternalUrl { get; set; }

    private bool _initializedFilters;

    public PluginStoreDetailViewModel(
        IInfoService infoService,
        IBgTaskService bgTaskService,
        IPluginService pluginService,
        ILocalSettingsService settingsService,
        IPluginCommunityService communityService,
        INavigationService navigationService)
    {
        _infoService = infoService;
        _bgTaskService = bgTaskService;
        _pluginService = pluginService;
        _settingsService = settingsService;
        _communityService = communityService;
        _navigationService = navigationService;

        CategoryFilters =
        [
            new("all", "PluginCommunity_Filter_AllCategories".GetLocalized()),
            new("bug", "PluginCommunity_Category_Bug".GetLocalized()),
            new("feature", "PluginCommunity_Category_Feature".GetLocalized()),
            new("question", "PluginCommunity_Category_Question".GetLocalized()),
        ];
        StatusFilters =
        [
            new("all", "PluginCommunity_Filter_AllStatuses".GetLocalized()),
            new("open", "PluginCommunity_Status_Open".GetLocalized()),
            new("resolved", "PluginCommunity_Status_Resolved".GetLocalized()),
            new("closed", "PluginCommunity_Status_Closed".GetLocalized()),
        ];
        EditableStatuses =
        [
            new("open", "PluginCommunity_Status_Open".GetLocalized()),
            new("resolved", "PluginCommunity_Status_Resolved".GetLocalized()),
            new("closed", "PluginCommunity_Status_Closed".GetLocalized()),
        ];
        _selectedCategoryFilter = CategoryFilters[0];
        _selectedStatusFilter = StatusFilters[0];
        _initializedFilters = true;

        PendingReplyAttachments.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(HasPendingReplyAttachments));
            OnPropertyChanged(nameof(CanAddReplyAttachment));
        };
    }

    public void OnNavigatedTo(object parameter)
    {
        if (parameter is not StorePlugin storePlugin) return;
        Plugin = storePlugin;
        Developer = storePlugin.Developer;
        DeveloperUrl = storePlugin.DeveloperUrl;
        CustomProjectUrl = storePlugin.CustomProjectUrl;
        StoreUrl = storePlugin.StoreUrl ?? storePlugin.ProjectUrl;

        LocalizedTypes.Clear();
        foreach (PluginType type in storePlugin.Types)
            LocalizedTypes.Add(type.GetLocalized());

        SelectedVersion = storePlugin.Versions.FirstOrDefault();
        UpdatePrimaryActionState();
        UpdateTopicsTabTitle(storePlugin.TopicsCount);

        _ = LoadInitialCommunityDataAsync();
    }

    public void OnNavigatedFrom()
    {
    }

    public async Task LoadInitialCommunityDataAsync()
    {
        await RefreshAuthStatusAsync();
        await Task.WhenAll(
            LoadSummaryAsync(),
            LoadTopicsAsync(1),
            LoadNotificationSettingsAsync());
    }

    public async Task RefreshAuthStatusAsync()
    {
        AuthStatus = await _communityService.GetAuthStatusAsync();
        AuthHintMessage = AuthStatus == PluginCommunityAuthStatus.CustomServerUnsupported
            ? "PluginCommunity_CustomServerNotSupported".GetLocalized()
            : "PluginCommunity_LoginHint".GetLocalized();
    }

    private async Task LoadSummaryAsync()
    {
        try
        {
            CommunityPluginSummaryDto summary = await _communityService.GetPluginSummaryAsync(Plugin.Id);
            await UiThreadInvokeHelper.InvokeAsync(() =>
            {
                Plugin.LikesCount = summary.LikesCount;
                Plugin.BookmarksCount = summary.BookmarksCount;
                Plugin.TopicsCount = summary.TopicsCount;
                Plugin.OpenTopicsCount = summary.OpenTopicsCount;
                Plugin.IsLiked = summary.Liked;
                Plugin.IsBookmarked = summary.Bookmarked;
                UpdateTopicsTabTitle(summary.TopicsCount);
            });
        }
        catch (Exception ex)
        {
            _infoService.DeveloperEvent(e: ex);
        }
    }

    private async Task LoadNotificationSettingsAsync()
    {
        if (!CanInteract) return;
        try
        {
            CommunityNotificationSettingsDto settings = await _communityService.GetNotificationSettingsAsync();
            await UiThreadInvokeHelper.InvokeAsync(() =>
            {
                _suppressNotifySettingSave = true;
                try
                {
                    EmailNotifyCommunity = settings.EmailNotifyCommunity;
                }
                finally
                {
                    _suppressNotifySettingSave = false;
                }
            });
        }
        catch
        {
            // 非关键状态，不打扰用户
        }
    }

    partial void OnSelectedVersionChanged(StorePluginVersion? value) => UpdatePrimaryActionState();

    public void UpdatePrimaryActionState()
    {
        if (_pluginService.PluginOffloadInProgress)
        {
            PrimaryActionText = "StorePluginDialog_WaitingOffload".GetLocalized();
            CanExecutePrimaryAction = false;
            return;
        }

        StorePluginVersion? selected = SelectedVersion ?? Plugin.Versions.FirstOrDefault();
        if (selected is null)
        {
            PrimaryActionText = "StorePluginDialog_DownloadLatest".GetLocalized();
            CanExecutePrimaryAction = false;
            return;
        }

        var isLatestSelected = Plugin.Versions.Count > 0 && ReferenceEquals(selected, Plugin.Versions[0]);
        if (Plugin.Status == StorePluginStatus.UpdateAvailable)
        {
            PrimaryActionText = isLatestSelected
                ? "StorePluginDialog_Update".GetLocalized()
                : "StorePluginDialog_DownloadSelected".GetLocalized(selected.Version);
            CanExecutePrimaryAction = true;
        }
        else if (Plugin.Status == StorePluginStatus.Installed)
        {
            if (Plugin.InstalledVersion is not null && selected.Version != Plugin.InstalledVersion)
            {
                PrimaryActionText = "StorePluginDialog_DownloadSelected".GetLocalized(selected.Version);
                CanExecutePrimaryAction = true;
            }
            else
            {
                PrimaryActionText = "StorePluginDialog_Installed".GetLocalized();
                CanExecutePrimaryAction = false;
            }
        }
        else
        {
            PrimaryActionText = isLatestSelected
                ? "StorePluginDialog_DownloadLatest".GetLocalized()
                : "StorePluginDialog_DownloadSelected".GetLocalized(selected.Version);
            CanExecutePrimaryAction = true;
        }
    }

    [RelayCommand]
    private async Task InstallOrUpdateAsync()
    {
        StorePluginVersion? version = SelectedVersion ?? Plugin.Versions.FirstOrDefault();
        if (version is null || IsInstalling) return;
        await InstallSpecificVersionAsync(version);
    }

    [RelayCommand]
    private async Task InstallSpecificVersionAsync(StorePluginVersion? version)
    {
        if (version is null || IsInstalling || _pluginService.PluginOffloadInProgress) return;
        IsInstalling = true;
        try
        {
            if ((await _pluginService.GetAllPluginsAsync()).Any(p => p.Id == Plugin.Id))
            {
                List<ToInstallStorePlugin> list = await _settingsService.ReadSettingAsync<List<ToInstallStorePlugin>>
                                                      (KeyValues.ToUpgradePlugin) ?? [];
                list.RemoveAll(p => p.Id == Plugin.Id);
                list.Add(ToInstallStorePlugin.Create(Plugin, version));
                await _settingsService.SaveSettingAsync(KeyValues.ToUpgradePlugin, list);
                _infoService.Info(InfoBarSeverity.Success, "PluginStorePage_UpgradeQueued".GetLocalized());
                return;
            }

            await _bgTaskService.AddBgTask(new InstallStorePluginTask(Plugin, version));
            UpdatePrimaryActionState();
        }
        catch (Exception e)
        {
            _infoService.DeveloperEvent(e: e);
        }
        finally
        {
            IsInstalling = false;
            UpdatePrimaryActionState();
        }
    }

    [RelayCommand]
    private async Task ToggleLikeAsync()
    {
        if (IsLikeBusy) return;
        if (!EnsureCanInteract()) return;
        IsLikeBusy = true;
        try
        {
            CommunityLikeResponseDto res = await _communityService.ToggleLikeAsync(Plugin.Id);
            Plugin.IsLiked = res.Liked;
            Plugin.LikesCount = res.LikesCount;
        }
        catch (PluginCommunityApiException ex)
        {
            _infoService.Info(InfoBarSeverity.Warning, ex.Message);
        }
        catch (Exception ex)
        {
            _infoService.Info(InfoBarSeverity.Error, ex.Message);
        }
        finally
        {
            IsLikeBusy = false;
        }
    }

    [RelayCommand]
    private async Task ToggleBookmarkAsync()
    {
        if (IsBookmarkBusy) return;
        if (!EnsureCanInteract()) return;
        IsBookmarkBusy = true;
        try
        {
            CommunityBookmarkResponseDto res = await _communityService.ToggleBookmarkAsync(Plugin.Id);
            Plugin.IsBookmarked = res.Bookmarked;
            Plugin.BookmarksCount = res.BookmarksCount;
        }
        catch (PluginCommunityApiException ex)
        {
            _infoService.Info(InfoBarSeverity.Warning, ex.Message);
        }
        catch (Exception ex)
        {
            _infoService.Info(InfoBarSeverity.Error, ex.Message);
        }
        finally
        {
            IsBookmarkBusy = false;
        }
    }

    partial void OnEmailNotifyCommunityChanged(bool value)
    {
        if (_suppressNotifySettingSave || !CanInteract) return;
        _ = SaveNotificationSettingAsync(value);
    }

    private async Task SaveNotificationSettingAsync(bool enabled)
    {
        if (IsNotificationBusy) return;
        IsNotificationBusy = true;
        try
        {
            CommunityNotificationSettingsDto res = await _communityService.SetNotificationSettingsAsync(enabled);
            _suppressNotifySettingSave = true;
            try
            {
                EmailNotifyCommunity = res.EmailNotifyCommunity;
            }
            finally
            {
                _suppressNotifySettingSave = false;
            }
        }
        catch (Exception ex)
        {
            _suppressNotifySettingSave = true;
            try
            {
                EmailNotifyCommunity = !enabled;
            }
            finally
            {
                _suppressNotifySettingSave = false;
            }
            _infoService.Info(InfoBarSeverity.Warning, ex.Message);
        }
        finally
        {
            IsNotificationBusy = false;
        }
    }

    [RelayCommand]
    private void FilterByDeveloper()
    {
        if (string.IsNullOrWhiteSpace(Developer)) return;
        _navigationService.NavigateTo(
            typeof(PluginStoreViewModel).FullName!,
            new PluginStoreNavigationParameter { DeveloperFilter = Developer.Trim() });
    }

    [RelayCommand]
    private void GoToAccountPage() => _navigationService.NavigateTo(typeof(AccountViewModel).FullName!);

    [RelayCommand]
    private void OpenStorePage()
    {
        if (!string.IsNullOrWhiteSpace(StoreUrl))
            OpenExternalUrl?.Invoke(StoreUrl);
    }

    [RelayCommand]
    private void OpenCustomProjectPage()
    {
        if (!string.IsNullOrWhiteSpace(CustomProjectUrl))
            OpenExternalUrl?.Invoke(CustomProjectUrl);
    }

    [RelayCommand]
    private void OpenDeveloperPage()
    {
        if (!string.IsNullOrWhiteSpace(DeveloperUrl))
            OpenExternalUrl?.Invoke(DeveloperUrl);
    }

    partial void OnSelectedCategoryFilterChanged(CommunityFilterOption value)
    {
        if (_initializedFilters && Plugin.Id != Guid.Empty)
            _ = LoadTopicsAsync(1);
    }

    partial void OnSelectedStatusFilterChanged(CommunityFilterOption value)
    {
        if (_initializedFilters && Plugin.Id != Guid.Empty)
            _ = LoadTopicsAsync(1);
    }

    [RelayCommand]
    private Task SearchTopicsAsync() => LoadTopicsAsync(1);

    [RelayCommand]
    private Task RefreshTopicsAsync() => LoadTopicsAsync(CurrentPage);

    [RelayCommand]
    private Task PrevTopicsPageAsync() => CurrentPage > 1 ? LoadTopicsAsync(CurrentPage - 1) : Task.CompletedTask;

    [RelayCommand]
    private Task NextTopicsPageAsync() => CurrentPage < TotalPages ? LoadTopicsAsync(CurrentPage + 1) : Task.CompletedTask;

    public async Task LoadTopicsAsync(int page)
    {
        if (Plugin.Id == Guid.Empty) return;
        IsTopicsLoading = true;
        try
        {
            CommunityTopicPageDto res = await _communityService.GetTopicsAsync(
                Plugin.Id,
                category: SelectedCategoryFilter?.Key,
                status: SelectedStatusFilter?.Key,
                query: TopicSearchQuery,
                page: page,
                pageSize: 20);

            await UiThreadInvokeHelper.InvokeAsync(() =>
            {
                Topics.Clear();
                foreach (CommunityTopicDto item in res.Items)
                    Topics.Add(new CommunityTopicItemViewModel(item));

                CurrentPage = Math.Max(1, res.Page);
                TotalPages = Math.Max(1, res.TotalPages);
                HasMultiplePages = TotalPages > 1;
                CanGoPrevPage = CurrentPage > 1;
                CanGoNextPage = CurrentPage < TotalPages;
                PageSummaryText = $"{CurrentPage} / {TotalPages}";
                ShowTopicsEmpty = Topics.Count == 0;

                Plugin.TopicsCount = res.Counts.Total;
                Plugin.OpenTopicsCount = res.Counts.Open;
                UpdateTopicsTabTitle(res.Counts.Total);
                TopicCountsSummary = "PluginCommunity_TopicCountsSummary".GetLocalized(
                    res.Counts.Total, res.Counts.Open, res.Counts.Resolved, res.Counts.Closed);
            });
        }
        catch (Exception ex)
        {
            _infoService.Info(InfoBarSeverity.Warning, ex.Message);
        }
        finally
        {
            IsTopicsLoading = false;
        }
    }

    [RelayCommand]
    private async Task CreateTopicAsync()
    {
        if (!EnsureCanInteract()) return;
        if (ShowTopicEditorAsync is null) return;

        var defaultVersion = Plugin.InstalledVersion?.ToString() ?? Plugin.Versions.FirstOrDefault()?.Version.ToString();
        TopicEditorResult? editorResult = await ShowTopicEditorAsync(false, null, defaultVersion);
        if (editorResult is null) return;

        try
        {
            CommunityTopicDto created = await _communityService.CreateTopicAsync(Plugin.Id, new CommunityCreateTopicRequest
            {
                Category = editorResult.Category,
                Title = editorResult.Title,
                Body = editorResult.Body,
                PluginVersion = editorResult.PluginVersion,
                AttachmentIds = editorResult.AttachmentIds,
            });
            _infoService.Info(InfoBarSeverity.Success, "PluginCommunity_TopicCreated".GetLocalized());
            await LoadSummaryAsync();
            await LoadTopicsAsync(1);
            await OpenTopicByIdAsync(created.Id);
        }
        catch (Exception ex)
        {
            _infoService.Info(InfoBarSeverity.Error, ex.Message);
        }
    }

    [RelayCommand]
    private Task OpenTopicAsync(CommunityTopicItemViewModel? topic)
    {
        return topic is null ? Task.CompletedTask : OpenTopicByIdAsync(topic.Id);
    }

    public async Task OpenTopicByIdAsync(string topicId)
    {
        IsTopicDetailOpen = true;
        IsTopicDetailLoading = true;
        ReplyDraftBody = string.Empty;
        PendingReplyAttachments.Clear();
        try
        {
            CommunityTopicDetailDto detail = await _communityService.GetTopicDetailAsync(topicId);
            await UiThreadInvokeHelper.InvokeAsync(() =>
            {
                CommunityTopicItemViewModel topicVm = new(detail.Topic);
                SelectedTopic = topicVm;
                SyncSelectedTopicStatusOption(topicVm.Status);
                SelectedTopicMuted = detail.ViewerMuted;
                ShowTopicLockedHint = topicVm.Locked && !topicVm.CanReply;

                Replies.Clear();
                foreach (CommunityReplyDto reply in detail.Replies)
                    Replies.Add(new CommunityReplyItemViewModel(reply));
                ShowNoRepliesHint = Replies.Count == 0;

                if (CanInteract)
                {
                    _suppressNotifySettingSave = true;
                    try
                    {
                        EmailNotifyCommunity = detail.ViewerEmailNotifyCommunity;
                    }
                    finally
                    {
                        _suppressNotifySettingSave = false;
                    }
                }
            });
        }
        catch (Exception ex)
        {
            _infoService.Info(InfoBarSeverity.Error, ex.Message);
            IsTopicDetailOpen = false;
        }
        finally
        {
            IsTopicDetailLoading = false;
        }
    }

    [RelayCommand]
    private void CloseTopicDetail()
    {
        IsTopicDetailOpen = false;
        SelectedTopic = null;
        Replies.Clear();
        ReplyDraftBody = string.Empty;
        PendingReplyAttachments.Clear();
    }

    [RelayCommand]
    private Task RefreshTopicDetailAsync() =>
        SelectedTopic is null ? Task.CompletedTask : OpenTopicByIdAsync(SelectedTopic.Id);

    partial void OnSelectedTopicStatusOptionChanged(CommunityFilterOption? value)
    {
        if (_suppressStatusOptionChange || value is null || SelectedTopic is null) return;
        if (string.Equals(value.Key, SelectedTopic.Status, StringComparison.OrdinalIgnoreCase)) return;
        _ = UpdateTopicStatusAsync(value.Key);
    }

    private async Task UpdateTopicStatusAsync(string newStatus)
    {
        if (SelectedTopic is null || IsStatusUpdating) return;
        IsStatusUpdating = true;
        var prevStatus = SelectedTopic.Status;
        try
        {
            CommunityTopicDto updated = await _communityService.UpdateTopicAsync(SelectedTopic.Id,
                new CommunityUpdateTopicRequest { Status = newStatus });
            SelectedTopic.UpdateFrom(updated);
            SyncSelectedTopicStatusOption(updated.Status);
            SyncTopicInList(updated);
            await LoadSummaryAsync();
        }
        catch (Exception ex)
        {
            SyncSelectedTopicStatusOption(prevStatus);
            _infoService.Info(InfoBarSeverity.Error, ex.Message);
        }
        finally
        {
            IsStatusUpdating = false;
        }
    }

    [RelayCommand]
    private async Task EditSelectedTopicAsync()
    {
        if (SelectedTopic is null || !SelectedTopic.CanEdit || ShowTopicEditorAsync is null) return;
        TopicEditorResult? editorResult = await ShowTopicEditorAsync(true, SelectedTopic, SelectedTopic.PluginVersion);
        if (editorResult is null) return;
        try
        {
            CommunityTopicDto updated = await _communityService.UpdateTopicAsync(SelectedTopic.Id,
                new CommunityUpdateTopicRequest
                {
                    Category = editorResult.Category,
                    Title = editorResult.Title,
                    Body = editorResult.Body,
                    PluginVersion = editorResult.PluginVersion ?? string.Empty,
                });
            SelectedTopic.UpdateFrom(updated);
            SyncTopicInList(updated);
            _infoService.Info(InfoBarSeverity.Success, "PluginCommunity_TopicUpdated".GetLocalized());
        }
        catch (Exception ex)
        {
            _infoService.Info(InfoBarSeverity.Error, ex.Message);
        }
    }

    [RelayCommand]
    private async Task TogglePinTopicAsync()
    {
        if (SelectedTopic is null || !SelectedTopic.CanPin) return;
        try
        {
            CommunityTopicDto updated = await _communityService.UpdateTopicAsync(SelectedTopic.Id,
                new CommunityUpdateTopicRequest { Pinned = !SelectedTopic.Pinned });
            SelectedTopic.UpdateFrom(updated);
            SyncTopicInList(updated);
            await LoadTopicsAsync(CurrentPage);
        }
        catch (Exception ex)
        {
            _infoService.Info(InfoBarSeverity.Error, ex.Message);
        }
    }

    [RelayCommand]
    private async Task ToggleLockTopicAsync()
    {
        if (SelectedTopic is null || !SelectedTopic.CanLock) return;
        try
        {
            CommunityTopicDto updated = await _communityService.UpdateTopicAsync(SelectedTopic.Id,
                new CommunityUpdateTopicRequest { Locked = !SelectedTopic.Locked });
            SelectedTopic.UpdateFrom(updated);
            ShowTopicLockedHint = SelectedTopic.Locked && !SelectedTopic.CanReply;
            SyncTopicInList(updated);
        }
        catch (Exception ex)
        {
            _infoService.Info(InfoBarSeverity.Error, ex.Message);
        }
    }

    [RelayCommand]
    private async Task DeleteSelectedTopicAsync()
    {
        if (SelectedTopic is null || !SelectedTopic.CanDelete) return;
        if (ConfirmActionAsync is not null)
        {
            var confirmed = await ConfirmActionAsync(
                "PluginCommunity_DeleteTopicConfirmTitle".GetLocalized(),
                "PluginCommunity_DeleteTopicConfirmContent".GetLocalized());
            if (!confirmed) return;
        }

        var topicId = SelectedTopic.Id;
        try
        {
            await _communityService.DeleteTopicAsync(topicId);
            CloseTopicDetail();
            _infoService.Info(InfoBarSeverity.Success, "PluginCommunity_TopicDeleted".GetLocalized());
            await LoadSummaryAsync();
            await LoadTopicsAsync(CurrentPage);
        }
        catch (Exception ex)
        {
            _infoService.Info(InfoBarSeverity.Error, ex.Message);
        }
    }

    [RelayCommand]
    private async Task ToggleMuteTopicAsync()
    {
        if (SelectedTopic is null || IsMuteBusy) return;
        if (!EnsureCanInteract()) return;
        IsMuteBusy = true;
        try
        {
            CommunityMuteResponseDto res = await _communityService.ToggleTopicMuteAsync(SelectedTopic.Id);
            SelectedTopicMuted = res.Muted;
        }
        catch (Exception ex)
        {
            _infoService.Info(InfoBarSeverity.Warning, ex.Message);
        }
        finally
        {
            IsMuteBusy = false;
        }
    }

    [RelayCommand]
    private async Task AddReplyAttachmentAsync()
    {
        if (!CanAddReplyAttachment || PickImageFileAsync is null) return;
        if (!EnsureCanInteract()) return;

        PickedImageFile? picked = await PickImageFileAsync();
        if (picked is null) return;

        IsUploadingReplyAttachment = true;
        try
        {
            CommunityAttachmentDto uploaded = await _communityService.UploadAttachmentAsync(
                Plugin.Id, picked.Bytes, picked.FileName, picked.ContentType);
            PendingReplyAttachments.Add(new CommunityAttachmentItemViewModel(uploaded));
        }
        catch (Exception ex)
        {
            _infoService.Info(InfoBarSeverity.Error, ex.Message);
        }
        finally
        {
            IsUploadingReplyAttachment = false;
        }
    }

    [RelayCommand]
    private void RemovePendingReplyAttachment(CommunityAttachmentItemViewModel? attachment)
    {
        if (attachment is null) return;
        PendingReplyAttachments.Remove(attachment);
    }

    [RelayCommand]
    private async Task SubmitReplyAsync()
    {
        if (SelectedTopic is null || !CanSubmitReply) return;
        if (!EnsureCanInteract()) return;

        IsSubmittingReply = true;
        try
        {
            CommunityReplyDto created = await _communityService.CreateReplyAsync(SelectedTopic.Id,
                new CommunityCreateReplyRequest
                {
                    Body = ReplyDraftBody.Trim(),
                    AttachmentIds = PendingReplyAttachments.Select(a => a.Id).ToList(),
                });
            Replies.Add(new CommunityReplyItemViewModel(created));
            ShowNoRepliesHint = false;
            SelectedTopic.ReplyCount = Replies.Count;
            SyncTopicReplyCountInList(SelectedTopic.Id, Replies.Count);
            ReplyDraftBody = string.Empty;
            PendingReplyAttachments.Clear();
        }
        catch (Exception ex)
        {
            _infoService.Info(InfoBarSeverity.Error, ex.Message);
        }
        finally
        {
            IsSubmittingReply = false;
        }
    }

    [RelayCommand]
    private async Task EditReplyAsync(CommunityReplyItemViewModel? reply)
    {
        if (reply is null || !reply.CanEdit || ShowReplyEditorAsync is null) return;
        var updatedBody = await ShowReplyEditorAsync(reply.Body);
        if (string.IsNullOrWhiteSpace(updatedBody)) return;

        try
        {
            CommunityReplyDto updated = await _communityService.UpdateReplyAsync(reply.Id, updatedBody.Trim());
            reply.UpdateFrom(updated);
            _infoService.Info(InfoBarSeverity.Success, "PluginCommunity_ReplyUpdated".GetLocalized());
        }
        catch (Exception ex)
        {
            _infoService.Info(InfoBarSeverity.Error, ex.Message);
        }
    }

    [RelayCommand]
    private async Task DeleteReplyAsync(CommunityReplyItemViewModel? reply)
    {
        if (reply is null || !reply.CanDelete) return;
        if (ConfirmActionAsync is not null)
        {
            var confirmed = await ConfirmActionAsync(
                "PluginCommunity_DeleteReplyConfirmTitle".GetLocalized(),
                "PluginCommunity_DeleteReplyConfirmContent".GetLocalized());
            if (!confirmed) return;
        }

        try
        {
            await _communityService.DeleteReplyAsync(reply.Id);
            Replies.Remove(reply);
            ShowNoRepliesHint = Replies.Count == 0;
            if (SelectedTopic is not null)
            {
                SelectedTopic.ReplyCount = Replies.Count;
                SyncTopicReplyCountInList(SelectedTopic.Id, Replies.Count);
            }
        }
        catch (Exception ex)
        {
            _infoService.Info(InfoBarSeverity.Error, ex.Message);
        }
    }

    [RelayCommand]
    private async Task OpenAttachmentAsync(CommunityAttachmentItemViewModel? attachment)
    {
        if (attachment is null) return;
        if (PreviewAttachmentAsync is not null)
            await PreviewAttachmentAsync(attachment);
    }

    private bool EnsureCanInteract()
    {
        if (CanInteract) return true;
        _infoService.Info(InfoBarSeverity.Warning, AuthHintMessage);
        return false;
    }

    private void UpdateTopicsTabTitle(int total)
    {
        TopicsTabTitle = total > 0
            ? "PluginStoreDetail_DiscussionsTabWithCount".GetLocalized(total)
            : "PluginStoreDetail_DiscussionsTab".GetLocalized();
    }

    private void SyncSelectedTopicStatusOption(string status)
    {
        _suppressStatusOptionChange = true;
        try
        {
            SelectedTopicStatusOption = EditableStatuses.FirstOrDefault(
                o => o.Key.Equals(status, StringComparison.OrdinalIgnoreCase)) ?? EditableStatuses[0];
        }
        finally
        {
            _suppressStatusOptionChange = false;
        }
    }

    private void SyncTopicInList(CommunityTopicDto updated)
    {
        CommunityTopicItemViewModel? existing = Topics.FirstOrDefault(t => t.Id == updated.Id);
        existing?.UpdateFrom(updated);
    }

    private void SyncTopicReplyCountInList(string topicId, int replyCount)
    {
        CommunityTopicItemViewModel? existing = Topics.FirstOrDefault(t => t.Id == topicId);
        if (existing is not null) existing.ReplyCount = replyCount;
    }
}
