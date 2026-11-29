using Refit;

namespace GalgameManager.Helpers.API.Market;

/// <summary>
/// PotatoVN插件市场API（v1），只读、公开，只返回已上架的插件
/// </summary>
public interface IPluginMarketApi
{
    /// <param name="page">页码，从1开始，超出总页数时返回空列表</param>
    /// <param name="pageSize">每页条数，1-100</param>
    /// <param name="sort">downloads（默认）/ updated / created / name</param>
    /// <param name="order">asc / desc</param>
    /// <param name="q">关键词，在名称、简述、开发者里做包含匹配</param>
    /// <param name="types">类别位掩码，返回含有其中任一类别的插件；要全部类别就传null，传0会得到空列表</param>
    /// <param name="guids">逗号分隔的插件ID，最多100个</param>
    /// <param name="include">逗号分隔：description（带详细描述）、versions（带全部版本）</param>
    [Get("/plugins")]
    Task<MarketPluginPage> GetPluginsAsync(int page = 1, int pageSize = 100, string? sort = null,
        string? order = null, string? q = null, int? types = null, string? guids = null, string? include = null);

    /// 插件详情，总是带详细描述与全部版本
    [Get("/plugins/{guid}")]
    Task<MarketPlugin> GetPluginAsync(Guid guid);
}
