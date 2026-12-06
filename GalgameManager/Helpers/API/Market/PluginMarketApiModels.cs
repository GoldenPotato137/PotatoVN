using Newtonsoft.Json;

namespace GalgameManager.Helpers.API.Market;

public class MarketPluginPage
{
    [JsonProperty("page")] public int Page { get; set; }
    [JsonProperty("pageSize")] public int PageSize { get; set; }
    [JsonProperty("total")] public int Total { get; set; }
    [JsonProperty("totalPages")] public int TotalPages { get; set; }
    [JsonProperty("items")] public List<MarketPlugin> Items { get; set; } = [];
}

public class MarketPlugin
{
    [JsonProperty("guid")] public Guid Id { get; set; }
    [JsonProperty("name")] public string Name { get; set; } = string.Empty;
    [JsonProperty("descriptionShort")] public string DescriptionShort { get; set; } = string.Empty;
    /// 只在详情接口或列表带include=description时返回
    [JsonProperty("descriptionDetailed")] public string? DescriptionDetailed { get; set; }
    /// 会302到有效期1小时的预签名链接，同一个地址内容永远不变
    [JsonProperty("iconUrl")] public string? IconUrl { get; set; }
    [JsonProperty("developer")] public string? Developer { get; set; }
    [JsonProperty("developerUrl")] public string? DeveloperUrl { get; set; }
    [JsonProperty("projectUrl")] public string? ProjectUrl { get; set; }
    /// 作者显式填写的项目地址（未填写时为null；ProjectUrl会自动回退到StoreUrl）
    [JsonProperty("customProjectUrl")] public string? CustomProjectUrl { get; set; }
    /// 插件网页商店详情页地址
    [JsonProperty("storeUrl")] public string? StoreUrl { get; set; }
    /// 位标志，与<see cref="GalgameManager.Enums.PluginType"/>一致
    [JsonProperty("types")] public int Types { get; set; }
    /// 插件总下载量（含被隐藏的版本），比<see cref="Versions"/>加起来要大
    [JsonProperty("downloads")] public long Downloads { get; set; }
    [JsonProperty("likesCount")] public int LikesCount { get; set; }
    [JsonProperty("bookmarksCount")] public int BookmarksCount { get; set; }
    [JsonProperty("topicsCount")] public int TopicsCount { get; set; }
    [JsonProperty("openTopicsCount")] public int OpenTopicsCount { get; set; }
    [JsonProperty("createdAt")] public DateTime? CreatedAt { get; set; }
    [JsonProperty("updatedAt")] public DateTime? UpdatedAt { get; set; }
    [JsonProperty("versionCount")] public int VersionCount { get; set; }
    [JsonProperty("latestVersion")] public MarketPluginVersion? LatestVersion { get; set; }
    /// 全部可见版本，按版本号从大到小；只在详情接口或列表带include=versions时返回
    [JsonProperty("versions")] public List<MarketPluginVersion>? Versions { get; set; }
}

public class MarketPluginVersion
{
    [JsonProperty("version")] public Version Version { get; set; } = new();
    [JsonProperty("releasedAt")] public DateTime? ReleasedAt { get; set; }
    [JsonProperty("size")] public long? Size { get; set; }
    /// 插件包SHA-256，小写十六进制
    [JsonProperty("sha256")] public string? Sha256 { get; set; }
    [JsonProperty("downloads")] public long Downloads { get; set; }
    [JsonProperty("changelog")] public string Changelog { get; set; } = string.Empty;
    /// 长期有效，可以持久化；不要持久化它302之后的地址（1小时后失效）
    [JsonProperty("downloadUrl")] public string DownloadUrl { get; set; } = string.Empty;
}
