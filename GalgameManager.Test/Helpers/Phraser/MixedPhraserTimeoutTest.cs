using GalgameManager.Contracts.Phrase;
using GalgameManager.Enums;
using GalgameManager.Helpers.Phrase;
using GalgameManager.Models;
using Moq;

namespace GalgameManager.Test.Helpers.Phraser;

[TestFixture]
public class MixedPhraserTimeoutTest
{
    [Test]
    public async Task GetGalgameInfo_FastSourceSucceeds_SlowSourceTimedOut_ReturnsMergedResult()
    {
        MixedPhraser phraser = CreateMixedPhraser(
            timeoutSeconds: 1,
            CreateDelayedPhraser(RssType.Bangumi, TimeSpan.FromMilliseconds(50), "bgm-1"),
            CreateDelayedPhraser(RssType.Vndb, TimeSpan.FromSeconds(5), "vndb-1"));

        Galgame? result = await phraser.GetGalgameInfo(new Galgame("TestGame"));

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.Ids[(int)RssType.Bangumi], Is.EqualTo("bgm-1"));
        Assert.That(result.Ids[(int)RssType.Vndb], Is.Null.Or.Empty);
    }

    [Test]
    public async Task GetGalgameInfo_TimeoutZero_WaitsForSlowSource()
    {
        MixedPhraser phraser = CreateMixedPhraser(
            timeoutSeconds: 0,
            CreateDelayedPhraser(RssType.Bangumi, TimeSpan.FromMilliseconds(50), "bgm-1"),
            CreateDelayedPhraser(RssType.Vndb, TimeSpan.FromMilliseconds(400), "vndb-1"));

        Galgame? result = await phraser.GetGalgameInfo(new Galgame("TestGame"));

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.Ids[(int)RssType.Bangumi], Is.EqualTo("bgm-1"));
        Assert.That(result.Ids[(int)RssType.Vndb], Is.EqualTo("vndb-1"));
    }

    [Test]
    public async Task GetGalgameInfo_AllSourcesTimedOut_ReturnsNull()
    {
        MixedPhraser phraser = CreateMixedPhraser(
            timeoutSeconds: 1,
            CreateDelayedPhraser(RssType.Bangumi, TimeSpan.FromSeconds(5), "bgm-1"),
            CreateDelayedPhraser(RssType.Vndb, TimeSpan.FromSeconds(5), "vndb-1"));

        Galgame? result = await phraser.GetGalgameInfo(new Galgame("TestGame"));

        Assert.That(result, Is.Null);
    }

    [Test]
    public async Task GetGalgameInfo_JapaneseVndbAndChineseSteamTitle_KeepsSteamIdViaCandidateTitles()
    {
        IGalInfoPhraser vndb = CreateStaticPhraser(RssType.Vndb, new Galgame
        {
            RssType = RssType.Vndb,
            Id = "999999",
            Name = "架空の新作タイトル",
            CnName = "架空新作中文名",
        });
        IGalInfoPhraser steam = CreateStaticPhraser(RssType.Steam, new Galgame
        {
            RssType = RssType.Steam,
            Id = "888888",
            Name = "架空新作中文名",
        });
        MixedPhraser phraser = CreateVndbAndSteamMixedPhraser(vndb, steam);

        Galgame? result = await phraser.GetGalgameInfo(new Galgame("架空新作中文名"));

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.Ids[(int)RssType.Vndb], Is.EqualTo("999999"));
        Assert.That(result.Ids[(int)RssType.Steam], Is.EqualTo("888888"));
    }

    [Test]
    public async Task GetGalgameInfo_MappedVndb32811AndEnglishSteamTitle_KeepsSteamIdViaMapper()
    {
        IGalInfoPhraser vndb = CreateStaticPhraser(RssType.Vndb, new Galgame
        {
            RssType = RssType.Vndb,
            Id = "32811",
            Name = "フタマタ恋愛",
        });
        IGalInfoPhraser steam = CreateStaticPhraser(RssType.Steam, new Galgame
        {
            RssType = RssType.Steam,
            Id = "3113990",
            Name = "Futamata Ren'ai: Two Times the Trouble",
        });
        MixedPhraser phraser = CreateVndbAndSteamMixedPhraser(vndb, steam);

        Galgame? result = await phraser.GetGalgameInfo(new Galgame { Name = { Value = null }, Ids = { [(int)RssType.Vndb] = "32811" } });

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.Ids[(int)RssType.Vndb], Is.EqualTo("32811"));
        Assert.That(result.Ids[(int)RssType.Steam], Is.EqualTo("3113990"));
    }

    [Test]
    public async Task GetGalgameInfo_MismatchedUnrelatedSteamResult_StillDropsSteamId()
    {
        IGalInfoPhraser vndb = CreateStaticPhraser(RssType.Vndb, new Galgame
        {
            RssType = RssType.Vndb,
            Id = "32811",
            Name = "フタマタ恋愛",
            CnName = "恋爱成双",
        });
        IGalInfoPhraser steam = CreateStaticPhraser(RssType.Steam, new Galgame
        {
            RssType = RssType.Steam,
            Id = "730",
            Name = "Counter-Strike 2",
        });
        MixedPhraser phraser = CreateVndbAndSteamMixedPhraser(vndb, steam);

        Galgame? result = await phraser.GetGalgameInfo(new Galgame("恋爱成双"));

        Assert.That(result, Is.Not.Null);
        Assert.That(result!.Ids[(int)RssType.Vndb], Is.EqualTo("32811"));
        Assert.That(result.Ids[(int)RssType.Steam], Is.Null);
    }

    private static MixedPhraser CreateVndbAndSteamMixedPhraser(IGalInfoPhraser vndb, IGalInfoPhraser steam)
    {
        return new MixedPhraser(
            CreateDelayedPhraser(RssType.Bangumi, TimeSpan.Zero, null),
            vndb,
            CreateDelayedPhraser(RssType.Ymgal, TimeSpan.Zero, null),
            steam,
            CreateDelayedPhraser(RssType.Hikarinagi, TimeSpan.Zero, null),
            new MixedPhraserData
            {
                Order = new MixedPhraserOrder().SetToDefault(),
                Enabled = new MixedPhraserEnabled
                {
                    BangumiEnabled = false,
                    VndbEnabled = true,
                    YmgalEnabled = false,
                    SteamEnabled = true,
                    HikarinagiEnabled = false,
                },
                TimeoutSeconds = 5,
            });
    }

    private static IGalInfoPhraser CreateStaticPhraser(RssType type, Galgame? result)
    {
        Mock<IGalInfoPhraser> mock = new();
        mock.Setup(p => p.GetPhraseType()).Returns(type);
        mock.Setup(p => p.GetGalgameInfo(It.IsAny<Galgame>())).ReturnsAsync(result);
        return mock.Object;
    }

    private static MixedPhraser CreateMixedPhraser(
        int timeoutSeconds,
        IGalInfoPhraser bangumi,
        IGalInfoPhraser vndb)
    {
        return new MixedPhraser(
            bangumi,
            vndb,
            CreateDelayedPhraser(RssType.Ymgal, TimeSpan.Zero, null),
            CreateDelayedPhraser(RssType.Steam, TimeSpan.Zero, null),
            CreateDelayedPhraser(RssType.Hikarinagi, TimeSpan.Zero, null),
            new MixedPhraserData
            {
                Order = new MixedPhraserOrder().SetToDefault(),
                Enabled = new MixedPhraserEnabled
                {
                    BangumiEnabled = true,
                    VndbEnabled = true,
                    YmgalEnabled = false,
                    SteamEnabled = false,
                    HikarinagiEnabled = false,
                },
                TimeoutSeconds = timeoutSeconds,
            });
    }

    private static IGalInfoPhraser CreateDelayedPhraser(RssType type, TimeSpan delay, string? id)
    {
        Mock<IGalInfoPhraser> mock = new();
        mock.Setup(p => p.GetPhraseType()).Returns(type);
        mock.Setup(p => p.GetGalgameInfo(It.IsAny<Galgame>()))
            .Returns(async (Galgame _) =>
            {
                if (delay > TimeSpan.Zero)
                    await Task.Delay(delay);
                if (id is null)
                    return null;
                return new Galgame
                {
                    Name = "TestGame",
                    RssType = type,
                    Id = id,
                    Description = $"{type}-desc",
                };
            });
        return mock.Object;
    }
}
