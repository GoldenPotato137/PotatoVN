using System.Collections.ObjectModel;
using CommunityToolkit.WinUI.Collections;
using GalgameManager.Contracts.Services;
using GalgameManager.Helpers;
using GalgameManager.Helpers.API.Market;

namespace GalgameManager.Models.BgTasks;

/// <summary>
/// 从插件市场获取插件列表，填入插件商店页面的列表
/// </summary>
public class GetStorePluginTask(AdvancedCollectionView pluginList) : BgTaskBase
{
    private readonly IPluginService _pluginService = App.GetService<IPluginService>();

    public override string Title => "GetStorePluginTask_Title".GetLocalized();

    protected override Task RecoverFromJsonInternal() => Task.CompletedTask;

    protected override Task RunInternal() => Task.Run(async () =>
    {
        ChangeProgress(0, 1, "GetStorePluginTask_Fetching".GetLocalized());
        await UiThreadInvokeHelper.InvokeAsync(pluginList.Clear);

        // 列表接口一次就带上了详细描述与全部版本，之后不再联网
        List<MarketPlugin> plugins = await PluginMarketApi.GetApi().GetAllPluginsAsync();
        // 热门的插件排在前面
        List<StorePlugin> storePlugins = plugins
            .OrderByDescending(p => p.Downloads)
            .Select(StorePlugin.Create)
            .ToList();

        ObservableCollection<PluginX> installed = await _pluginService.GetAllPluginsAsync();
        await UiThreadInvokeHelper.InvokeAsync(() =>
        {
            foreach (StorePlugin plugin in storePlugins)
            {
                plugin.UpdateStatus(installed.FirstOrDefault(p => p.Info.Id == plugin.Id)?.Version);
                pluginList.Add(plugin);
            }
            pluginList.RefreshFilter();
        });

        ChangeProgress(1, 1, "GetStorePluginTask_Fetched".GetLocalized(storePlugins.Count), false);
    });
}
