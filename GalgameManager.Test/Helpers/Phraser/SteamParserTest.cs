using System.Net;
using System.Text;
using GalgameManager.Enums;
using GalgameManager.Helpers.API.Steam;
using GalgameManager.Helpers.Phrase;
using GalgameManager.Models;
using Moq;

namespace GalgameManager.Test.Helpers.Phraser;

[TestFixture]
public class SteamParserTest
{
    [Test]
    public async Task GetGalgameInfo_HashedLibraryCapsule_PrefersSharedStoreAssetAndKeepsFallbacks()
    {
        const string appId = "2623190";
        const string headerImage = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/2623190/abc/header.jpg";
        const string storeAssetsJson = """
            {
              "response": {
                "store_items": [
                  {
                    "appid": 2623190,
                    "assets": {
                      "asset_url_format": "steam/apps/2623190/${FILENAME}?t=1786648304",
                      "library_capsule": "b52322f78cbdc7e6c267d873056abba7916f7ff3/library_600x900.jpg",
                      "library_hero": "86e12b26cd1eeadc774886061a67ca8c7db836e4/library_hero.jpg",
                      "header": "abc/header.jpg"
                    }
                  }
                ]
              }
            }
            """;

        SteamParser parser = CreateParser(appId, headerImage, storeAssetsJson);
        Galgame input = new() { Ids = { [(int)RssType.Steam] = appId } };

        Galgame? result = await parser.GetGalgameInfo(input);

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.ImageUrl,
            Is.EqualTo("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/2623190/b52322f78cbdc7e6c267d873056abba7916f7ff3/library_600x900.jpg?t=1786648304"));
        Assert.That(result.AlternateImageUrls, Is.EqualTo(new[]
        {
            "https://cdn.akamai.steamstatic.com/steam/apps/2623190/library_600x900.jpg",
            headerImage,
        }));
    }

    [Test]
    public async Task GetGalgameInfo_UnhashedLibraryCapsule_KeepsLegacyPrimaryAndAddsSharedFallback()
    {
        const string appId = "1776970";
        const string headerImage = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/1776970/header.jpg";
        const string storeAssetsJson = """
            {
              "response": {
                "store_items": [
                  {
                    "appid": 1776970,
                    "assets": {
                      "asset_url_format": "steam/apps/1776970/${FILENAME}?t=1761700355",
                      "library_capsule": "library_600x900.jpg",
                      "library_hero": "library_hero.jpg",
                      "header": "header.jpg"
                    }
                  }
                ]
              }
            }
            """;

        SteamParser parser = CreateParser(appId, headerImage, storeAssetsJson);
        Galgame input = new() { Ids = { [(int)RssType.Steam] = appId } };

        Galgame? result = await parser.GetGalgameInfo(input);

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.ImageUrl,
            Is.EqualTo("https://cdn.akamai.steamstatic.com/steam/apps/1776970/library_600x900.jpg"));
        Assert.That(result.AlternateImageUrls, Is.EqualTo(new[]
        {
            "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/1776970/library_600x900.jpg?t=1761700355",
            headerImage,
        }));
    }

    [Test]
    public async Task GetGalgameInfo_MissingLibraryCapsule_FallsBackToHeaderImageFirst()
    {
        const string appId = "10001";
        const string headerImage = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/10001/header.jpg";
        const string storeAssetsJson = """
            {
              "response": {
                "store_items": [
                  {
                    "appid": 10001,
                    "assets": {
                      "asset_url_format": "steam/apps/10001/${FILENAME}?t=100",
                      "header": "header.jpg"
                    }
                  }
                ]
              }
            }
            """;

        SteamParser parser = CreateParser(appId, headerImage, storeAssetsJson);
        Galgame input = new() { Ids = { [(int)RssType.Steam] = appId } };

        Galgame? result = await parser.GetGalgameInfo(input);

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.ImageUrl, Is.EqualTo(headerImage));
        Assert.That(result.AlternateImageUrls, Is.EqualTo(new[]
        {
            "https://cdn.akamai.steamstatic.com/steam/apps/10001/library_600x900.jpg",
        }));
    }

    [Test]
    public async Task GetGalgameInfo_StoreAssetsRequestFails_RetainsHeaderImageAsAlternate()
    {
        const string appId = "10002";
        const string headerImage = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/10002/header.jpg";

        SteamParser parser = CreateParser(appId, headerImage, storeAssetsJson: null, assetsStatus: HttpStatusCode.InternalServerError);
        Galgame input = new() { Ids = { [(int)RssType.Steam] = appId } };

        Galgame? result = await parser.GetGalgameInfo(input);

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.ImageUrl,
            Is.EqualTo("https://cdn.akamai.steamstatic.com/steam/apps/10002/library_600x900.jpg"));
        Assert.That(result.AlternateImageUrls, Is.EqualTo(new[] { headerImage }));
    }

    [Test]
    public async Task GetGalgameInfo_EmptyAssetsObject_FallsBackToLegacyPrimaryAndHeaderAlternate()
    {
        const string appId = "10003";
        const string headerImage = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/10003/header.jpg";
        const string storeAssetsJson = """
            {
              "response": {
                "store_items": [
                  {
                    "appid": 10003,
                    "assets": {}
                  }
                ]
              }
            }
            """;

        SteamParser parser = CreateParser(appId, headerImage, storeAssetsJson);
        Galgame input = new() { Ids = { [(int)RssType.Steam] = appId } };

        Galgame? result = await parser.GetGalgameInfo(input);

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.ImageUrl,
            Is.EqualTo("https://cdn.akamai.steamstatic.com/steam/apps/10003/library_600x900.jpg"));
        Assert.That(result.AlternateImageUrls, Is.EqualTo(new[] { headerImage }));
    }

    [Test]
    public async Task GetGalCoversAsync_HashedLibraryCapsule_ReturnsResolvedCapsuleAndHeaderWithoutBrokenLegacyUrl()
    {
        const string appId = "2623190";
        const string headerImage = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/2623190/abc/header.jpg";
        const string storeAssetsJson = """
            {
              "response": {
                "store_items": [
                  {
                    "appid": 2623190,
                    "assets": {
                      "asset_url_format": "steam/apps/2623190/${FILENAME}?t=1786648304",
                      "library_capsule": "b52322f78cbdc7e6c267d873056abba7916f7ff3/library_600x900.jpg",
                      "header": "abc/header.jpg"
                    }
                  }
                ]
              }
            }
            """;

        SteamParser parser = CreateParser(appId, headerImage, storeAssetsJson);
        Galgame input = new() { Ids = { [(int)RssType.Steam] = appId } };

        List<string> covers = await parser.GetGalCoversAsync(input);

        Assert.That(covers, Is.EqualTo(new[]
        {
            "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/2623190/b52322f78cbdc7e6c267d873056abba7916f7ff3/library_600x900.jpg?t=1786648304",
            headerImage,
        }));
    }

    [Test]
    public async Task MixedPhraser_PreservesSourceAlternateImageUrls()
    {
        const string appId = "2623190";
        const string headerImage = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/2623190/abc/header.jpg";
        const string storeAssetsJson = """
            {
              "response": {
                "store_items": [
                  {
                    "appid": 2623190,
                    "assets": {
                      "asset_url_format": "steam/apps/2623190/${FILENAME}?t=1786648304",
                      "library_capsule": "b52322f78cbdc7e6c267d873056abba7916f7ff3/library_600x900.jpg",
                      "header": "abc/header.jpg"
                    }
                  }
                ]
              }
            }
            """;

        SteamParser steamParser = CreateParser(appId, headerImage, storeAssetsJson);
        MixedPhraser mixed = new(
            new BgmPhraser(new BgmPhraserData()),
            new VndbPhraser(),
            new YmgalPhraser(),
            steamParser,
            new HikarinagiPhraser(),
            new MixedPhraserData
            {
                Order = new MixedPhraserOrder().SetToDefault(),
                Enabled = new MixedPhraserEnabled
                {
                    BangumiEnabled = false,
                    VndbEnabled = false,
                    YmgalEnabled = false,
                    SteamEnabled = true,
                    HikarinagiEnabled = false,
                },
            });

        Galgame? result = await mixed.GetGalgameInfo(new Galgame { Ids = { [(int)RssType.Steam] = appId } });

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.ImageUrl,
            Is.EqualTo("https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/2623190/b52322f78cbdc7e6c267d873056abba7916f7ff3/library_600x900.jpg?t=1786648304"));
        Assert.That(result.AlternateImageUrls, Does.Contain(headerImage));
        Assert.That(result.AlternateImageUrls, Does.Not.Contain(result.ImageUrl));
    }

    [Test]
    public async Task MixedPhraser_PrefersOtherSourcesPrimaryImageBeforeSteamAlternates()
    {
        const string steamPrimary = "https://cdn.akamai.steamstatic.com/steam/apps/2623190/library_600x900.jpg";
        const string steamHeader = "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/2623190/abc/header.jpg";
        const string vndbCover = "https://t.vndb.org/cv/01/12345.jpg";

        Mock<GalgameManager.Contracts.Phrase.IGalInfoPhraser> steamMock = new();
        steamMock.Setup(p => p.GetPhraseType()).Returns(RssType.Steam);
        steamMock.Setup(p => p.GetGalgameInfo(It.IsAny<Galgame>())).ReturnsAsync(new Galgame
        {
            RssType = RssType.Steam,
            Name = "Test Game",
            ImageUrl = steamPrimary,
            AlternateImageUrls = [steamHeader],
            Ids = { [(int)RssType.Steam] = "2623190" },
        });

        Mock<GalgameManager.Contracts.Phrase.IGalInfoPhraser> vndbMock = new();
        vndbMock.Setup(p => p.GetPhraseType()).Returns(RssType.Vndb);
        vndbMock.Setup(p => p.GetGalgameInfo(It.IsAny<Galgame>())).ReturnsAsync(new Galgame
        {
            RssType = RssType.Vndb,
            Name = "Test Game",
            ImageUrl = vndbCover,
            Ids = { [(int)RssType.Vndb] = "12345" },
        });

        MixedPhraserOrder order = new MixedPhraserOrder().SetToDefault();
        order.ImageUrlOrder = [RssType.Steam, RssType.Vndb];
        MixedPhraser mixed = new(
            new BgmPhraser(new BgmPhraserData()),
            vndbMock.Object,
            new YmgalPhraser(),
            steamMock.Object,
            new HikarinagiPhraser(),
            new MixedPhraserData
            {
                Order = order,
                Enabled = new MixedPhraserEnabled
                {
                    BangumiEnabled = false,
                    VndbEnabled = true,
                    YmgalEnabled = false,
                    SteamEnabled = true,
                    HikarinagiEnabled = false,
                },
            });

        Galgame? result = await mixed.GetGalgameInfo(new Galgame("Test Game")
        {
            Ids = { [(int)RssType.Steam] = "2623190", [(int)RssType.Vndb] = "12345" },
        });

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.ImageUrl, Is.EqualTo(steamPrimary));
        Assert.That(result.AlternateImageUrls, Is.EqualTo(new[] { vndbCover, steamHeader }));
    }

    private static SteamParser CreateParser(
        string appId,
        string? headerImage,
        string? storeAssetsJson,
        HttpStatusCode assetsStatus = HttpStatusCode.OK)
    {
        Mock<ISteamStoreApi> storeApi = new();
        storeApi.Setup(api => api.GetAppDetailsAsync(appId, It.IsAny<string>()))
            .ReturnsAsync(new Dictionary<string, SteamAppDetailResponse>
            {
                [appId] = new()
                {
                    Success = true,
                    Data = new SteamAppDetailDataDto
                    {
                        Name = "Test Game",
                        DetailedDescription = "Desc",
                        HeaderImage = headerImage,
                    },
                },
            });

        HttpClient httpClient = new(new StubHttpMessageHandler(_ =>
        {
            if (assetsStatus != HttpStatusCode.OK || storeAssetsJson is null)
                return new HttpResponseMessage(assetsStatus);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(storeAssetsJson, Encoding.UTF8, "application/json"),
            };
        }));

        return new SteamParser("schinese", httpClient, storeApi.Object);
    }

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(handler(request));
    }
}
