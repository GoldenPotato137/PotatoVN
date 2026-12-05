using System.Reflection;
using GalgameManager.Enums;
using GalgameManager.Helpers.Phrase;
using GalgameManager.Models;
using GalgameManager.Models.BgTasks;
using LiteDB;

namespace GalgameManager.Test.Models;

[TestFixture]
public class GetHeaderFromRssTaskTest
{
    private LiteDatabase _database = null!;
    private FakeLocalSettingsService _settings = null!;

    [SetUp]
    public async Task SetUp()
    {
        _database = new LiteDatabase(new MemoryStream());
        _settings = new FakeLocalSettingsService(_database, Path.GetTempPath());
        await _settings.SaveSettingAsync(KeyValues.UsePvnBanner, true);
    }

    [TearDown]
    public void TearDown() => _database.Dispose();

    [Test]
    [TestCase("https://cdn.akamai.steamstatic.com/steam/apps/1/library_hero.jpg", true, false)]
    [TestCase("https://statics.potatovn.net/banner/v17.png", true, false)]
    [TestCase("https://t.vndb.org/sf/02/102.jpg", true, true)]
    [TestCase("https://example.com/header.png", false, false)]
    public void HeaderUrl_ShouldMapToProcessAndCutRule(string url, bool expectedProcess, bool expectedCutBottom)
    {
        Assert.That(GetHeaderFromRssTask.ShouldProcess(url), Is.EqualTo(expectedProcess));
        Assert.That(GetHeaderFromRssTask.ShouldCutBottom(url), Is.EqualTo(expectedCutBottom));
    }

    [Test]
    [TestCase(null)]
    [TestCase("")]
    [TestCase("-1")]
    public async Task NeedPvnBanner_NonSteamUnlockedGame_ShouldOnlyTryOncePerSession(string? steamId)
    {
        Galgame game = new("game");
        game.Ids[(int)RssType.Steam] = steamId;

        Assert.That(await GetHeaderFromRssTask.NeedPvnBannerAsync(game, _settings), Is.True);
        Assert.That(await GetHeaderFromRssTask.NeedPvnBannerAsync(game, _settings), Is.False);
    }

    [Test]
    public async Task NeedPvnBanner_SettingDisabled_ShouldBeFalse()
    {
        await _settings.SaveSettingAsync(KeyValues.UsePvnBanner, false);
        Galgame game = new("game");

        Assert.That(await GetHeaderFromRssTask.NeedPvnBannerAsync(game, _settings), Is.False);
    }

    [Test]
    public async Task NeedPvnBanner_SteamGame_ShouldBeFalse()
    {
        Galgame game = new("game");
        game.Ids[(int)RssType.Steam] = "1234";

        Assert.That(await GetHeaderFromRssTask.NeedPvnBannerAsync(game, _settings), Is.False);
    }

    [Test]
    public async Task NeedPvnBanner_HeaderLocked_ShouldBeFalse()
    {
        Galgame game = new("game");
        game.HeaderImagePath.IsLock = true;

        Assert.That(await GetHeaderFromRssTask.NeedPvnBannerAsync(game, _settings), Is.False);
    }

    [Test]
    public async Task NeedPvnBanner_AlreadyReplaced_ShouldBeFalse()
    {
        Galgame game = new("game");
        await _settings.SaveSettingAsync(KeyValues.PvnBannerReplacedMap,
            new Dictionary<Guid, bool> { [game.Uuid] = true }, isLarge: true);

        Assert.That(await GetHeaderFromRssTask.NeedPvnBannerAsync(game, _settings), Is.False);
    }

    [Test]
    public async Task NeedPvnBanner_SteamHeaderUrlWithoutSteamId_ShouldBeFalse()
    {
        Galgame game = new("フタマタ恋愛")
        {
            Ids = { [(int)RssType.Vndb] = "32811" },
            HeaderImageUrl = "https://cdn.akamai.steamstatic.com/steam/apps/3113990/library_hero.jpg",
        };

        Assert.That(await GetHeaderFromRssTask.NeedPvnBannerAsync(game, _settings), Is.False);
    }

    [Test]
    public async Task CanFetchSteamHeader_MappedGameWithoutSteamId_ShouldBeTrue()
    {
        Galgame byVndbIdNullName = new() { Name = { Value = null }, Ids = { [(int)RssType.Vndb] = "32811" } };
        Galgame byPrefixedVndbId = new("フタマタ恋愛") { Ids = { [(int)RssType.Vndb] = "v32811" } };
        Galgame byChineseTitle = new("恋爱成双");

        Assert.That(await GetHeaderFromRssTask.CanFetchSteamHeaderAsync(byVndbIdNullName), Is.True);
        Assert.That(await GetHeaderFromRssTask.CanFetchSteamHeaderAsync(byPrefixedVndbId), Is.True);
        Assert.That(await GetHeaderFromRssTask.CanFetchSteamHeaderAsync(byChineseTitle), Is.True);
    }

    [Test]
    public async Task CanFetchSteamHeader_DisabledOrUnmapped_ShouldBeFalse()
    {
        Galgame disabledSteam = new("恋爱成双")
        {
            Ids = { [(int)RssType.Vndb] = "32811", [(int)RssType.Steam] = "-1" },
        };
        Galgame unmapped = new("unmapped_non_steam_game_for_test");

        Assert.That(await GetHeaderFromRssTask.CanFetchSteamHeaderAsync(disabledSteam), Is.False);
        Assert.That(await GetHeaderFromRssTask.CanFetchSteamHeaderAsync(unmapped), Is.False);
    }

    [Test]
    public async Task SteamParser_GetGalHeaderAsync_VndbIdOnlyWithNullName_ResolvesMappedHeroUrl()
    {
        SteamParser parser = new("schinese");
        Galgame game = new() { Name = { Value = null }, Ids = { [(int)RssType.Vndb] = "32811" } };

        string? headerUrl = await parser.GetGalHeaderAsync(game);

        Assert.That(headerUrl, Is.EqualTo("https://cdn.akamai.steamstatic.com/steam/apps/3113990/library_hero.jpg"));
    }

    [Test]
    public void GetHeaderFromRssTask_ShouldKeepGalgameQueueSignatureForPluginHarmonyPatch()
    {
        MethodInfo? processItem = typeof(GetHeaderFromRssTask).GetMethod("ProcessItemAsync",
            BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.Multiple(() =>
        {
            Assert.That(typeof(GetHeaderFromRssTask).BaseType, Is.EqualTo(typeof(QueueTaskBase<Galgame>)));
            Assert.That(processItem, Is.Not.Null);
            Assert.That(processItem!.GetParameters().Select(p => p.ParameterType),
                Is.EqualTo(new[] { typeof(Galgame) }));
        });
    }

    [Test]
    public async Task QueueTaskBase_ProcessItemReturnsNullTask_ShouldNotThrow()
    {
        NullReturningQueueTask task = new();
        task.Queue.Enqueue("item");

        await task.Run();

        Assert.That(task.ProcessedCount, Is.EqualTo(1));
    }

    private sealed class NullReturningQueueTask : QueueTaskBase<string>
    {
        public int ProcessedCount { get; private set; }
        public override string Title => "test";
        protected override string ProgressTitle() => "{0}";
        protected override string ProgressMsg(string item) => item;
        protected override string ProgressWaitingMsg() => "{0}";

        protected override Task ProcessItemAsync(string item)
        {
            ProcessedCount++;
            return null!;
        }
    }
}
