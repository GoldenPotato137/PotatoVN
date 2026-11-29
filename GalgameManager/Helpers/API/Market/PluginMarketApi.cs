using System.Net;
using GalgameManager.Models;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Refit;

namespace GalgameManager.Helpers.API.Market;

public static class PluginMarketApi
{
    /// 列表接口带上详细描述与全部版本，商店一次就能拿全
    public const string IncludeAll = "description,versions";
    /// 列表接口每页上限
    public const int MaxPageSize = 100;

    public static JsonSerializerSettings SerializerSettings => new()
    {
        Converters = { new VersionConverter() },
        NullValueHandling = NullValueHandling.Ignore,
    };

    public static IPluginMarketApi GetApi()
    {
        var apiUrl = App.GetService<IConfiguration>()["PluginOptions:MarketApi"]
                     ?? throw new PvnException("未配置MarketApi地址"); //不应该发生
        // 默认的HttpClient不带Accept-Encoding，服务端就不压缩；开了之后完整列表从约60KB降到约17KB
        HttpClient client = Utils.GetDefaultHttpClient(new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
        }).WithApplicationJson();
        // 接口路径以/开头，BaseAddress末尾不要再带/
        client.BaseAddress = new Uri(apiUrl.TrimEnd('/'));
        return RestService.For<IPluginMarketApi>(client, new RefitSettings
        {
            ContentSerializer = new NewtonsoftJsonContentSerializer(SerializerSettings),
        });
    }

    /// <summary>
    /// 翻页拿到全部插件，默认带上详细描述与全部版本
    /// </summary>
    public static async Task<List<MarketPlugin>> GetAllPluginsAsync(this IPluginMarketApi api,
        string? include = IncludeAll)
    {
        List<MarketPlugin> result = [];
        HashSet<Guid> ids = [];
        for (int page = 1, totalPages = 1; page <= totalPages; page++)
        {
            // 按上架时间升序翻页：新上架的插件只会排在最后，下载量在翻页过程中变化也不会让插件在页之间挪动
            MarketPluginPage res = await api.GetPluginsAsync(page, MaxPageSize, sort: "created", order: "asc",
                include: include);
            totalPages = res.TotalPages;
            result.AddRange(res.Items.Where(p => ids.Add(p.Id)));
        }
        return result;
    }
}
