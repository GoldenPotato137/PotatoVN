using System.Collections.ObjectModel;
using CommunityToolkit.WinUI.Collections;
using GalgameManager.Contracts.Services;
using GalgameManager.Helpers;
using GalgameManager.Helpers.API.Market;
using Microsoft.Extensions.DependencyInjection;

namespace GalgameManager.Models.BgTasks;

/// <summary>
/// 从插件市场获取插件列表（以及当前用户的点赞/收藏状态），填入插件商店页面的列表
/// </summary>
public class GetStorePluginTask : BgTaskBase
{
    private readonly AdvancedCollectionView _pluginList;
    private readonly IPluginService _pluginService;
    private readonly IPluginCommunityService _communityService;
    private readonly Func<Task<List<MarketPlugin>>> _fetchPlugins;

    [ActivatorUtilitiesConstructor]
    public GetStorePluginTask(
        AdvancedCollectionView pluginList,
        IPluginService pluginService,
        IPluginCommunityService communityService)
        : this(pluginList, pluginService, communityService, () => PluginMarketApi.GetApi().GetAllPluginsAsync())
    {
    }

    internal GetStorePluginTask(
        AdvancedCollectionView pluginList,
        IPluginService pluginService,
        IPluginCommunityService communityService,
        Func<Task<List<MarketPlugin>>> fetchPlugins)
    {
        _pluginList = pluginList;
        _pluginService = pluginService;
        _communityService = communityService;
        _fetchPlugins = fetchPlugins;
    }

    public override string Title => "GetStorePluginTask_Title".GetLocalized();

    protected override Task RecoverFromJsonInternal() => Task.CompletedTask;

    protected override async Task RunInternal()
    {
        await Task.Run(async () =>
        {
            ChangeProgress(0, 1, "GetStorePluginTask_Fetching".GetLocalized());
            await UiThreadInvokeHelper.InvokeAsync(ClearPluginList);

            Task<List<MarketPlugin>> marketTask = _fetchPlugins();
            Task<CommunityMyInteractionsDto?> interactionsTask = TryGetMyInteractionsAsync();

            List<MarketPlugin> plugins = await marketTask;
            CommunityMyInteractionsDto? interactions = await interactionsTask;
            HashSet<Guid> likedSet = interactions is null ? [] : [.. interactions.LikedGuids];
            HashSet<Guid> bookmarkedSet = interactions is null ? [] : [.. interactions.BookmarkedGuids];

            List<StorePlugin> storePlugins = plugins
                .OrderByDescending(p => p.Downloads)
                .Select(p =>
                {
                    StorePlugin sp = StorePlugin.Create(p);
                    sp.IsLiked = likedSet.Contains(sp.Id);
                    sp.IsBookmarked = bookmarkedSet.Contains(sp.Id);
                    return sp;
                })
                .ToList();

            ObservableCollection<PluginX> installed = await _pluginService.GetAllPluginsAsync();
            await UiThreadInvokeHelper.InvokeAsync(() =>
            {
                using (_pluginList.DeferRefresh())
                {
                    ClearPluginList();
                    foreach (StorePlugin plugin in storePlugins)
                    {
                        plugin.UpdateStatus(installed.FirstOrDefault(p => p.Info.Id == plugin.Id)?.Version);
                        AddToPluginList(plugin);
                    }
                }
                _pluginList.RefreshFilter();
                _pluginList.RefreshSorting();
            });

            ChangeProgress(1, 1, "GetStorePluginTask_Fetched".GetLocalized(storePlugins.Count), false);
        });
    }

    private async Task<CommunityMyInteractionsDto?> TryGetMyInteractionsAsync()
    {
        try
        {
            return await _communityService.GetMyInteractionsAsync();
        }
        catch
        {
            // 互动状态拉取失败不应阻断插件商店列表加载
            return null;
        }
    }

    private void ClearPluginList()
    {
        if (_pluginList.Source is IList<StorePlugin> typedSource)
            typedSource.Clear();
        else
            _pluginList.Clear();
    }

    private void AddToPluginList(StorePlugin plugin)
    {
        if (_pluginList.Source is IList<StorePlugin> typedSource)
            typedSource.Add(plugin);
        else
            _pluginList.Add(plugin);
    }
}
