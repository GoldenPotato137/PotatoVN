using GalgameManager.Enums;
using GalgameManager.Helpers.API.Market;
using GalgameManager.Models;
using Newtonsoft.Json;

namespace GalgameManager.Test.Models;

[TestFixture]
public class StorePluginTest
{
    [Test]
    public void UpdateStatus_WithoutInstalledVersion_MarksNotInstalled()
    {
        StorePlugin plugin = CreatePlugin("2.0", "1.0");
        plugin.UpdateStatus(new Version(1, 0));

        plugin.UpdateStatus(null);

        Assert.Multiple(() =>
        {
            Assert.That(plugin.Status, Is.EqualTo(StorePluginStatus.NotInstalled));
            Assert.That(plugin.InstalledVersion, Is.Null);
        });
    }

    [Test]
    public void UpdateStatus_WithLatestVersionInstalled_MarksInstalled()
    {
        StorePlugin plugin = CreatePlugin("2.0", "1.0");

        plugin.UpdateStatus(new Version(2, 0));

        Assert.Multiple(() =>
        {
            Assert.That(plugin.Status, Is.EqualTo(StorePluginStatus.Installed));
            Assert.That(plugin.InstalledVersion, Is.EqualTo(new Version(2, 0)));
        });
    }

    [Test]
    public void UpdateStatus_WithOlderVersionInstalled_MarksUpdateAvailable()
    {
        StorePlugin plugin = CreatePlugin("2.0", "1.0");

        plugin.UpdateStatus(new Version(1, 0));

        Assert.Multiple(() =>
        {
            Assert.That(plugin.Status, Is.EqualTo(StorePluginStatus.UpdateAvailable));
            Assert.That(plugin.InstalledVersion, Is.EqualTo(new Version(1, 0)));
        });
    }

    [Test]
    public void UpdateStatus_WithoutKnownVersions_MarksInstalled()
    {
        StorePlugin plugin = CreatePlugin();

        plugin.UpdateStatus(new Version(1, 0));

        Assert.That(plugin.Status, Is.EqualTo(StorePluginStatus.Installed));
    }

    [Test]
    public void Create_FromMarketPlugin_MapsFields()
    {
        Guid id = Guid.NewGuid();
        DateTime released = new(2026, 8, 2, 17, 22, 36, DateTimeKind.Utc);
        MarketPlugin market = new()
        {
            Id = id,
            Name = "游戏库增强",
            DescriptionShort = "short",
            DescriptionDetailed = "detailed",
            IconUrl = "https://example.com/icon.png",
            Developer = "dev",
            DeveloperUrl = "https://example.com/dev",
            ProjectUrl = "https://example.com/project",
            CustomProjectUrl = "https://example.com/project",
            StoreUrl = "https://plugin.potatovn.net/plugins/" + id.ToString("D"),
            Types = (int)(PluginType.View | PluginType.Utility),
            // 总下载量含被隐藏的版本，比各个可见版本加起来大
            Downloads = 1000,
            LikesCount = 12,
            BookmarksCount = 5,
            TopicsCount = 4,
            OpenTopicsCount = 2,
            CreatedAt = released.AddDays(-10),
            UpdatedAt = released.AddDays(1),
            LatestVersion = new MarketPluginVersion { Version = new Version(1, 1), ReleasedAt = released },
            Versions =
            [
                new MarketPluginVersion
                {
                    Version = new Version(1, 1), ReleasedAt = released, Downloads = 30, Size = 4096,
                    Changelog = "fixed bug", Sha256 = "abc",
                    DownloadUrl = "https://example.com/1.1",
                },
                new MarketPluginVersion { Version = new Version(1, 0), Downloads = 20 },
            ],
        };

        StorePlugin plugin = StorePlugin.Create(market);

        Assert.Multiple(() =>
        {
            Assert.That(plugin.Id, Is.EqualTo(id));
            Assert.That(plugin.Name, Is.EqualTo("游戏库增强"));
            Assert.That(plugin.DescriptionShort, Is.EqualTo("short"));
            Assert.That(plugin.DescriptionDetailed, Is.EqualTo("detailed"));
            Assert.That(plugin.LogoUrl, Is.EqualTo("https://example.com/icon.png"));
            Assert.That(plugin.Developer, Is.EqualTo("dev"));
            Assert.That(plugin.DeveloperUrl, Is.EqualTo("https://example.com/dev"));
            Assert.That(plugin.ProjectUrl, Is.EqualTo("https://example.com/project"));
            Assert.That(plugin.CustomProjectUrl, Is.EqualTo("https://example.com/project"));
            Assert.That(plugin.StoreUrl, Is.EqualTo("https://plugin.potatovn.net/plugins/" + id.ToString("D")));
            Assert.That(plugin.Types, Is.EquivalentTo(new[] { PluginType.View, PluginType.Utility }));
            Assert.That(plugin.Downloads, Is.EqualTo(1000));
            Assert.That(plugin.LikesCount, Is.EqualTo(12));
            Assert.That(plugin.BookmarksCount, Is.EqualTo(5));
            Assert.That(plugin.TopicsCount, Is.EqualTo(4));
            Assert.That(plugin.OpenTopicsCount, Is.EqualTo(2));
            Assert.That(plugin.ReleaseDate, Is.EqualTo(released.ToLocalTime()));
            Assert.That(plugin.CreatedAt, Is.EqualTo(released.AddDays(-10).ToLocalTime()));
            Assert.That(plugin.UpdatedAt, Is.EqualTo(released.AddDays(1).ToLocalTime()));
            Assert.That(plugin.Versions.Select(v => v.Version), Is.EqualTo(new[] { new Version(1, 1), new Version(1, 0) }));
            Assert.That(plugin.Versions[0].DownloadUrl, Is.EqualTo("https://example.com/1.1"));
            Assert.That(plugin.Versions[0].ReleaseDate, Is.EqualTo(released.ToLocalTime()));
            Assert.That(plugin.Versions[0].Downloads, Is.EqualTo(30));
            Assert.That(plugin.Versions[0].Size, Is.EqualTo(4096));
            Assert.That(plugin.Versions[0].Changelog, Is.EqualTo("fixed bug"));
            Assert.That(plugin.Versions[0].Sha256, Is.EqualTo("abc"));
            Assert.That(plugin.Versions[1].ReleaseDate, Is.EqualTo(default(DateTime)));
        });
    }

    [Test]
    public void Create_SortsVersionsNewestFirst()
    {
        MarketPlugin market = new()
        {
            Versions =
            [
                new MarketPluginVersion { Version = new Version(1, 9) },
                new MarketPluginVersion { Version = new Version(1, 10) },
                new MarketPluginVersion { Version = new Version(1, 2) },
            ],
        };

        StorePlugin plugin = StorePlugin.Create(market);

        Assert.That(plugin.Versions.Select(v => v.Version),
            Is.EqualTo(new[] { new Version(1, 10), new Version(1, 9), new Version(1, 2) }));
    }

    [Test]
    public void Create_WithoutVersionList_FallsBackToLatestVersion()
    {
        MarketPlugin market = new()
        {
            DescriptionDetailed = null,
            LatestVersion = new MarketPluginVersion { Version = new Version(2, 0), DownloadUrl = "https://example.com/2.0" },
        };

        StorePlugin plugin = StorePlugin.Create(market);

        Assert.Multiple(() =>
        {
            Assert.That(plugin.DescriptionDetailed, Is.Empty);
            Assert.That(plugin.Versions.Select(v => v.DownloadUrl), Is.EqualTo(new[] { "https://example.com/2.0" }));
        });
    }

    [Test]
    public void Create_WithoutAnyVersion_HasNoVersions()
    {
        StorePlugin plugin = StorePlugin.Create(new MarketPlugin());

        Assert.Multiple(() =>
        {
            Assert.That(plugin.Versions, Is.Empty);
            Assert.That(plugin.ReleaseDate, Is.EqualTo(default(DateTime)));
        });
    }

    [Test]
    public void ToInstallStorePlugin_WithManyVersions_FitsInMsixLocalSettings()
    {
        StorePlugin plugin = CreatePlugin(Enumerable.Range(0, 100).Select(i => $"1.{i}").ToArray());
        plugin.Id = Guid.NewGuid();
        plugin.Name = "游戏库增强";
        plugin.DescriptionDetailed = new string('长', 5000);
        foreach (StorePluginVersion v in plugin.Versions)
        {
            v.DownloadUrl = $"https://plugin.potatovn.net/api/v1/market/plugins/{plugin.Id}/versions/{v.Version}/download";
            v.Sha256 = "d2299c4523c91dcef5e4b6fe363f676741cc7e9fdb62933f3ac9105a234df402";
        }
        StorePluginVersion version = plugin.Versions[0];

        var json = JsonConvert.SerializeObject(new List<ToInstallStorePlugin> { ToInstallStorePlugin.Create(plugin, version) },
            new JsonSerializerSettings());
        ToInstallStorePlugin result = JsonConvert.DeserializeObject<List<ToInstallStorePlugin>>(json)!.Single();

        Assert.Multiple(() =>
        {
            // LocalSettings单个设置上限8KB（UTF-16），留足余量给同时排队多个插件
            Assert.That(json.Length * 2, Is.LessThan(1024));
            Assert.That(result.Id, Is.EqualTo(plugin.Id));
            Assert.That(result.Name, Is.EqualTo(plugin.Name));
            Assert.That(result.Version, Is.EqualTo(version.Version));
            Assert.That(result.DownloadUrl, Is.EqualTo(version.DownloadUrl));
            Assert.That(result.Sha256, Is.EqualTo(version.Sha256));
        });
    }

    /// <param name="versions">仓库里的版本号，按商店的约定从新到旧排列</param>
    private static StorePlugin CreatePlugin(params string[] versions)
    {
        return new StorePlugin
        {
            Versions = versions.Select(v => new StorePluginVersion { Version = new Version(v) }).ToList(),
        };
    }
}
