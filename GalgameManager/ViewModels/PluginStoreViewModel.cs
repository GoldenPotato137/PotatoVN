using System.Collections;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.WinUI.Collections;
using GalgameManager.Contracts.Services;
using GalgameManager.Contracts.ViewModels;
using GalgameManager.Enums;
using GalgameManager.Helpers;
using GalgameManager.Models;
using GalgameManager.Models.BgTasks;
using Microsoft.UI.Xaml.Controls;

namespace GalgameManager.ViewModels;

public partial class PluginStoreViewModel : ObservableRecipient, INavigationAware
{
    private readonly IInfoService _infoService;
    private readonly IBgTaskService _bgTaskService;
    private readonly IPluginCommunityService _communityService;
    private readonly INavigationService _navigationService;

    public ObservableCollection<StorePlugin> SourcePlugins { get; } = [];
    public AdvancedCollectionView Plugins { get; }
    // ReSharper disable once CollectionNeverQueried.Global
    public readonly ObservableCollection<PluginTypeViewModel> PluginTypes = [];
    [ObservableProperty] private PluginTypeViewModel _selectedPluginType = null!;
    // ReSharper disable once CollectionNeverQueried.Global
    public readonly List<StorePluginFilter> StatusFilters = StorePluginFilterHelper.GetAllFilters();
    [ObservableProperty] private StorePluginFilter _selectedStatusFilter = StorePluginFilter.All;
    // ReSharper disable once CollectionNeverQueried.Global
    public readonly List<StorePluginSort> SortOptions = StorePluginSortHelper.GetAllSorts();
    [ObservableProperty] private StorePluginSort _selectedSort = StorePluginSort.Downloads;
    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasDeveloperFilter))] private string? _developerFilter;
    public bool HasDeveloperFilter => !string.IsNullOrWhiteSpace(DeveloperFilter);
    /// 过滤结果为空时才提示"没有插件"，插件还在下载的时候空列表是正常的
    [ObservableProperty] private bool _showEmptyHint;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _showBookmarkedLoginHint;
    [ObservableProperty] private string _bookmarkedLoginHintMessage = string.Empty;

    private bool _loading = true;
    private bool _initialized;

    public PluginStoreViewModel(
        IInfoService infoService,
        IBgTaskService bgTaskService,
        IPluginCommunityService communityService,
        INavigationService navigationService)
    {
        _infoService = infoService;
        _bgTaskService = bgTaskService;
        _communityService = communityService;
        _navigationService = navigationService;
        Plugins = new AdvancedCollectionView(SourcePlugins);
        Plugins.Filter = IsVisible; //过滤器只设置一次，条件变化时走RefreshFilter，原因见IsVisible的注释
        Plugins.VectorChanged += (_, _) => UpdateEmptyHint();
        ApplySort();
    }

    public void OnNavigatedTo(object parameter)
    {
        _communityService.PluginCommunityChanged += OnPluginCommunityChanged;

        if (!_initialized)
        {
            _initialized = true;
            foreach (PluginType type in PluginTypeHelper.GetAllTypes())
                PluginTypes.Add(new()
                {
                    Type = type, Title = type.GetLocalized(), Icon = new FontIcon { Glyph = type.ToGlyph() }
                });
            SelectedPluginType = PluginTypes.FirstOrDefault(p => p.Type == PluginType.All) ?? PluginTypes.First();
        }

        if (parameter is PluginStoreNavigationParameter nav && !string.IsNullOrWhiteSpace(nav.DeveloperFilter))
        {
            DeveloperFilter = nav.DeveloperFilter.Trim();
            SelectedStatusFilter = StorePluginFilter.All;
            SelectedPluginType = PluginTypes.FirstOrDefault(p => p.Type == PluginType.All) ?? SelectedPluginType;
        }

        _ = RefreshAsync();
    }

    public void OnNavigatedFrom()
    {
        _communityService.PluginCommunityChanged -= OnPluginCommunityChanged;
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        _loading = true;
        IsLoading = true;
        UpdateEmptyHint();
        try
        {
            await UpdateBookmarkedLoginHintAsync();
            GetStorePluginTask task = _bgTaskService.CreateBgTask<GetStorePluginTask>(Plugins);
            await _bgTaskService.AddBgTask(task);
        }
        catch (Exception e)
        {
            _infoService.DeveloperEvent(e: e);
        }
        finally
        {
            _loading = false;
            IsLoading = false;
            Plugins.RefreshFilter();
            Plugins.RefreshSorting();
            UpdateEmptyHint();
        }
    }

    private void OnPluginCommunityChanged(object? sender, PluginCommunityChangedEventArgs e)
    {
        _ = UiThreadInvokeHelper.InvokeAsync(() =>
        {
            StorePlugin? target = SourcePlugins.FirstOrDefault(p => p.Id == e.PluginGuid);
            if (target is null) return;
            if (e.LikesCount.HasValue) target.LikesCount = e.LikesCount.Value;
            if (e.BookmarksCount.HasValue) target.BookmarksCount = e.BookmarksCount.Value;
            if (e.TopicsCount.HasValue) target.TopicsCount = e.TopicsCount.Value;
            if (e.OpenTopicsCount.HasValue) target.OpenTopicsCount = e.OpenTopicsCount.Value;
            if (e.IsLiked.HasValue) target.IsLiked = e.IsLiked.Value;
            if (e.IsBookmarked.HasValue) target.IsBookmarked = e.IsBookmarked.Value;
            if (SelectedStatusFilter == StorePluginFilter.Bookmarked)
                Plugins.RefreshFilter();
            if (SelectedSort == StorePluginSort.Likes)
                Plugins.RefreshSorting();
        });
    }

    private async Task UpdateBookmarkedLoginHintAsync()
    {
        if (SelectedStatusFilter != StorePluginFilter.Bookmarked)
        {
            ShowBookmarkedLoginHint = false;
            return;
        }

        PluginCommunityAuthStatus authStatus = await _communityService.GetAuthStatusAsync();
        ShowBookmarkedLoginHint = authStatus != PluginCommunityAuthStatus.OfficialLoggedIn;
        BookmarkedLoginHintMessage = authStatus == PluginCommunityAuthStatus.CustomServerUnsupported
            ? "PluginCommunity_CustomServerNotSupported".GetLocalized()
            : "PluginStorePage_BookmarkLoginHint".GetLocalized();
    }

    private void UpdateEmptyHint() => ShowEmptyHint = !_loading && Plugins.Count == 0 && !ShowBookmarkedLoginHint;

    [RelayCommand]
    private void ItemClick(StorePlugin? clickedItem)
    {
        if (clickedItem is null) return;
        _navigationService.NavigateTo(typeof(PluginStoreDetailViewModel).FullName!, clickedItem, title: clickedItem.Name);
    }

    [RelayCommand]
    private void FilterByDeveloper(string? developer)
    {
        if (string.IsNullOrWhiteSpace(developer)) return;
        DeveloperFilter = developer.Trim();
    }

    [RelayCommand]
    private void ClearDeveloperFilter() => DeveloperFilter = null;

    [RelayCommand]
    private void GoToAccountPage() => _navigationService.NavigateTo(typeof(AccountViewModel).FullName!);

    /// 把过滤条件恢复成默认值（全部类别 + 全部安装状态 + 清空搜索与开发者筛选），给空状态提示用
    [RelayCommand]
    private void ResetFilter()
    {
        SelectedStatusFilter = StorePluginFilter.All;
        SelectedPluginType = PluginTypes.FirstOrDefault(p => p.Type == PluginType.All) ?? SelectedPluginType;
        SearchQuery = string.Empty;
        DeveloperFilter = null;
    }

    partial void OnSelectedPluginTypeChanged(PluginTypeViewModel value) => Plugins.RefreshFilter();

    partial void OnSelectedStatusFilterChanged(StorePluginFilter value)
    {
        _ = OnStatusFilterChangedAsync();
    }

    private async Task OnStatusFilterChangedAsync()
    {
        await UpdateBookmarkedLoginHintAsync();
        Plugins.RefreshFilter();
        UpdateEmptyHint();
    }

    partial void OnSelectedSortChanged(StorePluginSort value) => ApplySort();

    partial void OnSearchQueryChanged(string value) => Plugins.RefreshFilter();

    partial void OnDeveloperFilterChanged(string? value) => Plugins.RefreshFilter();

    private void ApplySort()
    {
        using (Plugins.DeferRefresh())
        {
            Plugins.SortDescriptions.Clear();
            Plugins.SortDescriptions.Add(new SortDescription(SortDirection.Ascending,
                new StorePluginComparer(SelectedSort)));
        }
    }

    /// <summary>
    /// 插件列表的过滤条件（类别 + 安装/收藏状态 + 开发者 + 关键词），直接读取当前选中项。<br/>
    /// 注意：不要在条件变化时重新给<see cref="AdvancedCollectionView.Filter"/>赋值。这个方法只捕获this，
    /// 每次生成的委托在Delegate相等性上（比较Method+Target）都是相等的，
    /// 而Filter的setter有 <c>if (_filter == value) return;</c> 短路，重新赋值不会触发刷新。
    /// 条件变化时一律调用<see cref="AdvancedCollectionView.RefreshFilter"/>。
    /// </summary>
    private bool IsVisible(object p)
    {
        StorePlugin plugin = (StorePlugin)p;
        PluginType type = SelectedPluginType?.Type ?? PluginType.All;
        if (type != PluginType.All && !plugin.Types.Contains(type)) return false;

        var statusMatch = SelectedStatusFilter switch
        {
            // 有更新的插件同样是已安装的插件
            StorePluginFilter.Installed => plugin.Status is StorePluginStatus.Installed
                or StorePluginStatus.UpdateAvailable,
            StorePluginFilter.UpdateAvailable => plugin.Status == StorePluginStatus.UpdateAvailable,
            StorePluginFilter.Bookmarked => plugin.IsBookmarked,
            _ => true,
        };
        if (!statusMatch) return false;

        if (!string.IsNullOrWhiteSpace(DeveloperFilter))
        {
            var dev = plugin.Developer?.Trim();
            if (!string.Equals(dev, DeveloperFilter.Trim(), StringComparison.OrdinalIgnoreCase))
                return false;
        }

        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            var q = SearchQuery.Trim();
            var matched = plugin.Name.Contains(q, StringComparison.OrdinalIgnoreCase)
                          || plugin.DescriptionShort.Contains(q, StringComparison.OrdinalIgnoreCase)
                          || (!string.IsNullOrEmpty(plugin.Developer) &&
                              plugin.Developer.Contains(q, StringComparison.OrdinalIgnoreCase));
            if (!matched) return false;
        }

        return true;
    }

    private sealed class StorePluginComparer(StorePluginSort sort) : IComparer
    {
        public int Compare(object? x, object? y)
        {
            if (x is not StorePlugin a || y is not StorePlugin b) return 0;
            var cmp = sort switch
            {
                StorePluginSort.Likes => b.LikesCount.CompareTo(a.LikesCount),
                StorePluginSort.Updated => b.UpdatedAt.CompareTo(a.UpdatedAt),
                StorePluginSort.Created => b.CreatedAt.CompareTo(a.CreatedAt),
                StorePluginSort.Name => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name),
                _ => b.Downloads.CompareTo(a.Downloads),
            };
            if (cmp != 0) return cmp;
            cmp = b.Downloads.CompareTo(a.Downloads);
            if (cmp != 0) return cmp;
            return a.Id.CompareTo(b.Id);
        }
    }
}

public class PluginTypeViewModel
{
    public string Title = string.Empty;
    public IconElement Icon = new FontIcon() { Glyph = "\uE8EF" };
    public required PluginType Type { get; init; }
}
