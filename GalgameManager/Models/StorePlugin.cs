using CommunityToolkit.Mvvm.ComponentModel;
using GalgameManager.Enums;
using GalgameManager.Helpers.API.Market;

namespace GalgameManager.Models;

/// <summary>
/// 用来展示插件商店里的插件
/// </summary>
public partial class StorePlugin : ObservableObject
{
    /// 插件ID
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(StoreCardAutomationId))] private Guid _id;
    public string StoreCardAutomationId => $"StorePlugin_{Id:N}";
    /// 插件名
    [ObservableProperty] private string _name = string.Empty;
    /// 插件简述
    [ObservableProperty] private string _descriptionShort = string.Empty;
    /// 插件详细描述
    [ObservableProperty] private string _descriptionDetailed = string.Empty;
    [ObservableProperty] private string? _developer;
    [ObservableProperty] private string? _developerUrl;
    [ObservableProperty] private string? _projectUrl;
    /// 作者显式填写的项目地址（未填写时为null；ProjectUrl由服务端自动回退到StoreUrl）
    [ObservableProperty] private string? _customProjectUrl;
    /// 插件网页商店详情页地址
    [ObservableProperty] private string? _storeUrl;
    /// 插件图标URL
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Logo))] private string? _logoUrl;
    /// 插件图标本地路径
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Logo))] private string? _logoPath;
    public string? Logo => !string.IsNullOrEmpty(LogoPath) ? LogoPath : LogoUrl;
    /// 插件发布日期
    [ObservableProperty] private DateTime _releaseDate;
    /// 首次上架日期
    [ObservableProperty] private DateTime _createdAt;
    /// 最近更新日期
    [ObservableProperty] private DateTime _updatedAt;
    /// 插件各个版本与下载链接，按版本号从新到旧排列
    public List<StorePluginVersion> Versions { get; set; } = [];
    /// 插件总下载量，由商店直接提供（含被作者隐藏的版本，所以不能用<see cref="Versions"/>累加）
    public long Downloads { get; set; }
    /// 点赞数
    [ObservableProperty] private int _likesCount;
    /// 收藏数
    [ObservableProperty] private int _bookmarksCount;
    /// 讨论/反馈帖总数
    [ObservableProperty] private int _topicsCount;
    /// 待处理的讨论/反馈帖数
    [ObservableProperty] private int _openTopicsCount;
    /// 当前用户是否已点赞
    [ObservableProperty] private bool _isLiked;
    /// 当前用户是否已收藏
    [ObservableProperty] private bool _isBookmarked;
    /// 插件类别
    public List<PluginType> Types { get; set; } = [];

    [ObservableProperty] private StorePluginStatus _status = StorePluginStatus.NotInstalled;
    [ObservableProperty] private Version? _installedVersion;

    /// <summary>
    /// 由插件市场接口返回的插件创建商店条目，需要接口带上详细描述与全部版本（include=description,versions）
    /// </summary>
    public static StorePlugin Create(MarketPlugin plugin)
    {
        List<MarketPluginVersion> versions = plugin.Versions
                                             ?? (plugin.LatestVersion is null ? [] : [plugin.LatestVersion]);
        return new StorePlugin
        {
            Id = plugin.Id,
            Name = plugin.Name,
            DescriptionShort = plugin.DescriptionShort,
            DescriptionDetailed = plugin.DescriptionDetailed ?? string.Empty,
            Developer = plugin.Developer,
            DeveloperUrl = plugin.DeveloperUrl,
            ProjectUrl = plugin.ProjectUrl,
            CustomProjectUrl = plugin.CustomProjectUrl,
            StoreUrl = plugin.StoreUrl,
            LogoUrl = plugin.IconUrl,
            Types = PluginTypeHelper.Separate(plugin.Types),
            ReleaseDate = plugin.LatestVersion?.ReleasedAt?.ToLocalTime() ?? default,
            CreatedAt = plugin.CreatedAt?.ToLocalTime() ?? default,
            UpdatedAt = plugin.UpdatedAt?.ToLocalTime() ?? plugin.LatestVersion?.ReleasedAt?.ToLocalTime() ?? default,
            Downloads = plugin.Downloads,
            LikesCount = plugin.LikesCount,
            BookmarksCount = plugin.BookmarksCount,
            TopicsCount = plugin.TopicsCount,
            OpenTopicsCount = plugin.OpenTopicsCount,
            // 接口已经按版本号降序，这里仍然排一次：UpdateStatus与详情对话框都把Versions[0]当作最新版
            Versions = versions.OrderByDescending(v => v.Version).Select(v => new StorePluginVersion
            {
                Version = v.Version,
                DownloadUrl = v.DownloadUrl,
                ReleaseDate = v.ReleasedAt?.ToLocalTime() ?? default,
                Downloads = v.Downloads,
                Size = v.Size,
                Changelog = v.Changelog,
                Sha256 = v.Sha256,
            }).ToList(),
        };
    }

    /// <summary>
    /// 根据已安装的版本刷新<see cref="InstalledVersion"/>与<see cref="Status"/>。<br/>
    /// 注意：会改动ObservableProperty，若插件已经在界面上显示则需要在UI线程调用。
    /// </summary>
    /// <param name="installedVersion">已安装的版本，为null表示未安装</param>
    public void UpdateStatus(Version? installedVersion)
    {
        InstalledVersion = installedVersion;
        if (installedVersion is null)
        {
            Status = StorePluginStatus.NotInstalled;
            return;
        }
        // 装的不是最新版（用户可以在详情对话框里选旧版本安装）时仍然算作有更新
        Status = Versions.Count > 0 && Versions[0].Version > installedVersion
            ? StorePluginStatus.UpdateAvailable
            : StorePluginStatus.Installed;
    }
}

public enum StorePluginStatus
{
    NotInstalled,
    Installed,
    UpdateAvailable
}

public class StorePluginVersion
{
    public Version Version = new();
    public string DownloadUrl = string.Empty;
    public DateTime ReleaseDate;
    public long Downloads;
    public long? Size;
    public string Changelog = string.Empty;
    /// 插件包的SHA-256（小写十六进制），为null表示不校验
    public string? Sha256;
}

/// <summary>
/// 待升级的插件（<see cref="KeyValues.ToUpgradePlugin"/>），只保存安装所需的最少信息。<br/>
/// MSIX下这个列表存在LocalSettings里，单个设置不能超过8KB，
/// 不能直接存整个<see cref="StorePlugin"/>（含详细描述与全部历史版本，版本一多就会超限）
/// </summary>
public class ToInstallStorePlugin
{
    public Guid Id;
    public string Name = string.Empty;
    public Version Version = new();
    public string DownloadUrl = string.Empty;
    /// 插件包的SHA-256，旧版本排队的升级没有这个字段（为null），不校验
    public string? Sha256;

    public static ToInstallStorePlugin Create(StorePlugin plugin, StorePluginVersion version) => new()
    {
        Id = plugin.Id,
        Name = plugin.Name,
        Version = version.Version,
        DownloadUrl = version.DownloadUrl,
        Sha256 = version.Sha256,
    };
}
