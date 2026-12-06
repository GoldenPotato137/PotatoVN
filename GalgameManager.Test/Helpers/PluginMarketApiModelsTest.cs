using System.Net;
using System.Text;
using GalgameManager.Helpers.API.Market;
using Moq;
using Newtonsoft.Json;

namespace GalgameManager.Test.Helpers;

[TestFixture]
public class PluginMarketApiModelsTest
{
    /// 线上 GET /plugins?pageSize=1&include=description,versions 的返回（版本有删减）
    private const string PageJson = """
        {"page":1,"pageSize":1,"total":34,"totalPages":34,"items":[
         {"guid":"a4cca4e3-c297-42af-a3eb-4d7a46aa3dbf","name":"游戏展厅",
          "descriptionShort":"新增一个类似 Steam Big Picture 的沉浸式游戏展厅界面🖼️",
          "iconUrl":"https://plugin.potatovn.net/api/v1/market/plugins/a4cca4e3-c297-42af-a3eb-4d7a46aa3dbf/icons/c7c8a5c09127a18e.png",
          "developer":"wydxmd","developerUrl":null,"projectUrl":"https://plugin.potatovn.net/plugins/a4cca4e3-c297-42af-a3eb-4d7a46aa3dbf",
          "customProjectUrl":null,"storeUrl":"https://plugin.potatovn.net/plugins/a4cca4e3-c297-42af-a3eb-4d7a46aa3dbf",
          "types":32,"downloads":1896,"likesCount":42,"bookmarksCount":15,"topicsCount":6,"openTopicsCount":2,
          "createdAt":"2026-07-17T15:49:09.000Z","updatedAt":"2026-10-04T02:28:36.429Z","versionCount":4,
          "latestVersion":{"version":"1.0.3","releasedAt":"2026-08-02T17:22:36.864Z","size":1072039,
           "sha256":"d2299c4523c91dcef5e4b6fe363f676741cc7e9fdb62933f3ac9105a234df402","downloads":1319,"changelog":"",
           "downloadUrl":"https://plugin.potatovn.net/api/v1/market/plugins/a4cca4e3-c297-42af-a3eb-4d7a46aa3dbf/versions/1.0.3/download"},
          "descriptionDetailed":"新增一个类似 Steam Big Picture 的沉浸式游戏展厅界面⭐",
          "versions":[
           {"version":"1.0.3","releasedAt":"2026-08-02T17:22:36.864Z","size":1072039,
            "sha256":"d2299c4523c91dcef5e4b6fe363f676741cc7e9fdb62933f3ac9105a234df402","downloads":1319,"changelog":"",
            "downloadUrl":"https://plugin.potatovn.net/api/v1/market/plugins/a4cca4e3-c297-42af-a3eb-4d7a46aa3dbf/versions/1.0.3/download"},
           {"version":"1.0.0","releasedAt":"2026-07-17T15:46:03.036Z","size":760231,
            "sha256":"53d5a8f90ac38519a13e1189f036c7b9e72accfd929e68b453381612d519d157","downloads":6,"changelog":"初代版本",
            "downloadUrl":"https://plugin.potatovn.net/api/v1/market/plugins/a4cca4e3-c297-42af-a3eb-4d7a46aa3dbf/versions/1.0.0/download"}]}]}
        """;

    [Test]
    public void MarketPluginPage_DeserializesListResponse()
    {
        MarketPluginPage page = JsonConvert.DeserializeObject<MarketPluginPage>(PageJson,
            PluginMarketApi.SerializerSettings)!;

        MarketPlugin plugin = page.Items.Single();
        Assert.Multiple(() =>
        {
            Assert.That(page.Total, Is.EqualTo(34));
            Assert.That(page.TotalPages, Is.EqualTo(34));
            Assert.That(plugin.Id, Is.EqualTo(Guid.Parse("a4cca4e3-c297-42af-a3eb-4d7a46aa3dbf")));
            Assert.That(plugin.Name, Is.EqualTo("游戏展厅"));
            Assert.That(plugin.DescriptionDetailed, Does.StartWith("新增一个类似"));
            Assert.That(plugin.IconUrl, Does.EndWith("/icons/c7c8a5c09127a18e.png"));
            Assert.That(plugin.Developer, Is.EqualTo("wydxmd"));
            Assert.That(plugin.DeveloperUrl, Is.Null);
            Assert.That(plugin.Types, Is.EqualTo(32));
            Assert.That(plugin.Downloads, Is.EqualTo(1896));
            Assert.That(plugin.LikesCount, Is.EqualTo(42));
            Assert.That(plugin.BookmarksCount, Is.EqualTo(15));
            Assert.That(plugin.TopicsCount, Is.EqualTo(6));
            Assert.That(plugin.OpenTopicsCount, Is.EqualTo(2));
            Assert.That(plugin.CustomProjectUrl, Is.Null);
            Assert.That(plugin.StoreUrl, Is.EqualTo("https://plugin.potatovn.net/plugins/a4cca4e3-c297-42af-a3eb-4d7a46aa3dbf"));
            Assert.That(plugin.UpdatedAt, Is.EqualTo(new DateTime(2026, 10, 4, 2, 28, 36, 429, DateTimeKind.Utc)));
            Assert.That(plugin.LatestVersion!.Version, Is.EqualTo(new Version(1, 0, 3)));
            Assert.That(plugin.Versions!.Select(v => v.Version),
                Is.EqualTo(new[] { new Version(1, 0, 3), new Version(1, 0, 0) }));
            Assert.That(plugin.Versions![1].Changelog, Is.EqualTo("初代版本"));
            Assert.That(plugin.Versions![1].Size, Is.EqualTo(760231));
            Assert.That(plugin.Versions![1].Sha256,
                Is.EqualTo("53d5a8f90ac38519a13e1189f036c7b9e72accfd929e68b453381612d519d157"));
            Assert.That(plugin.Versions![1].DownloadUrl, Does.EndWith("/versions/1.0.0/download"));
        });
    }

    [Test]
    public void MarketPlugin_WithoutIncludes_LeavesDescriptionAndVersionsNull()
    {
        const string json = """
            {"guid":"70ee3f8a-361a-450a-acff-5371e85808b4","name":"游戏库增强","descriptionShort":"",
             "iconUrl":null,"developer":null,"developerUrl":null,"projectUrl":null,"types":100,"downloads":1753,
             "createdAt":"2026-08-12T16:22:22.000Z","updatedAt":"2026-10-25T10:49:26.414Z","versionCount":17,
             "latestVersion":{"version":"1.5.3","releasedAt":null,"size":null,"sha256":null,"downloads":249,
              "changelog":"","downloadUrl":"https://example.com/d"}}
            """;

        MarketPlugin plugin = JsonConvert.DeserializeObject<MarketPlugin>(json, PluginMarketApi.SerializerSettings)!;

        Assert.Multiple(() =>
        {
            Assert.That(plugin.DescriptionDetailed, Is.Null);
            Assert.That(plugin.Versions, Is.Null);
            Assert.That(plugin.IconUrl, Is.Null);
            Assert.That(plugin.LatestVersion!.Version, Is.EqualTo(new Version(1, 5, 3)));
            Assert.That(plugin.LatestVersion.ReleasedAt, Is.Null);
            Assert.That(plugin.LatestVersion.Sha256, Is.Null);
        });
    }

    [Test]
    public async Task GetAllPluginsAsync_FetchesEveryPageAndSkipsDuplicates()
    {
        Guid a = Guid.NewGuid(), b = Guid.NewGuid(), c = Guid.NewGuid();
        Mock<IPluginMarketApi> api = new();
        api.Setup(x => x.GetPluginsAsync(1, 100, "created", "asc", null, null, null, "description,versions", null))
            .ReturnsAsync(Page(2, a, b));
        // 翻页之间有插件上架/下架时，同一个插件可能在两页里都出现
        api.Setup(x => x.GetPluginsAsync(2, 100, "created", "asc", null, null, null, "description,versions", null))
            .ReturnsAsync(Page(2, b, c));

        List<MarketPlugin> result = await api.Object.GetAllPluginsAsync();

        Assert.That(result.Select(p => p.Id), Is.EqualTo(new[] { a, b, c }));
        api.Verify(x => x.GetPluginsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string?>(),
            It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<int?>(), It.IsAny<string?>(),
            It.IsAny<string?>(), It.IsAny<string?>()), Times.Exactly(2));
    }

    [Test]
    public async Task GetAllPluginsAsync_WithNoPlugins_RequestsOnce()
    {
        Mock<IPluginMarketApi> api = new();
        api.Setup(x => x.GetPluginsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string?>(),
                It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<int?>(), It.IsAny<string?>(),
                It.IsAny<string?>(), It.IsAny<string?>()))
            .ReturnsAsync(Page(0));

        List<MarketPlugin> result = await api.Object.GetAllPluginsAsync();

        Assert.That(result, Is.Empty);
        api.Verify(x => x.GetPluginsAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<string?>(),
            It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<int?>(), It.IsAny<string?>(),
            It.IsAny<string?>(), It.IsAny<string?>()), Times.Once);
    }

    [Test]
    public async Task GetApi_UsesHardcodedOfficialMarketRoute()
    {
        Uri? requestedUri = null;
        using HttpClient client = new(new StubHttpMessageHandler(req =>
        {
            requestedUri = req.RequestUri;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"page":1,"pageSize":100,"total":0,"totalPages":0,"items":[]}""",
                    Encoding.UTF8, "application/json"),
            });
        }));

        IPluginMarketApi api = PluginMarketApi.GetApi(client);
        List<MarketPlugin> result = await api.GetAllPluginsAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result, Is.Empty);
            Assert.That(requestedUri?.GetLeftPart(UriPartial.Path),
                Is.EqualTo("https://plugin.potatovn.net/api/v1/market/plugins"));
        });
    }

    private static MarketPluginPage Page(int totalPages, params Guid[] ids) => new()
    {
        TotalPages = totalPages,
        Items = ids.Select(id => new MarketPlugin { Id = id }).ToList(),
    };

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler)
        : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            HttpResponseMessage response = await handler(request);
            response.RequestMessage ??= request;
            return response;
        }
    }
}
