using GalgameManager.Enums;
using GalgameManager.Helpers;
using GalgameManager.Helpers.API;
using GalgameManager.Helpers.Phrase;
using GalgameManager.Models;

namespace GalgameManager.Test.Helpers.Phrase;

/// <summary>
/// 针对搜刮器匹配门槛、MixedPhraser 共识群选择、VNDB 候选优选与 NameRegex 回退的离线回归测试。
/// </summary>
[TestFixture]
public class PhraserAccuracyTest
{
    [Test]
    public void NameRegex_GetName_FallsBackToOriginalWhenCaptureIsEmpty()
    {
        var result = NameRegex.GetName("ATRI -My Dear Moments-", "(?<=\\[)[^\\]]+(?=\\])", removeBorder: false, index: 0);
        Assert.That(result, Is.EqualTo("ATRI -My Dear Moments-"));
    }

    [Test]
    public void PhraseHelper_IsTitleMatchAcceptable_RejectsShortNoiseAndAcceptsValidMatches()
    {
        Assert.Multiple(() =>
        {
            Assert.That(PhraseHelper.IsTitleMatchAcceptable("装甲恶鬼村正", "装甲恶鬼村正"), Is.True);
            Assert.That(PhraseHelper.IsTitleMatchAcceptable("ATRI", "ATRI -My Dear Moments-"), Is.True);
            Assert.That(PhraseHelper.IsTitleMatchAcceptable("Game", "Soukou Akki Muramasa"), Is.False);
            Assert.That(PhraseHelper.IsTitleMatchAcceptable("", "Anything"), Is.False);
            Assert.That(PhraseHelper.IsTitleMatchAcceptable("Kanon", null), Is.False);
        });
    }

    [Test]
    public void MixedPhraser_SelectConsistentSources_DropsOutlierSource()
    {
        Galgame vndb = new("樱之诗") { CnName = "樱之诗" };
        Galgame ymgal = new("樱之诗") { CnName = "樱之诗" };
        Galgame steamWrong = new("Completely Wrong Game") { CnName = "无关游戏" };

        List<KeyValuePair<RssType, Galgame>> metaList =
        [
            new(RssType.Vndb, vndb),
            new(RssType.Ymgal, ymgal),
            new(RssType.Steam, steamWrong),
        ];
        // Vndb 与 Ymgal 互认，Steam 离群
        bool[,] sameMatrix =
        {
            { true, true, false },
            { true, true, false },
            { false, false, true },
        };

        HashSet<RssType> kept = MixedPhraser.SelectConsistentSources(metaList, sameMatrix, "樱之诗", null);
        Assert.That(kept, Is.EquivalentTo(new[] { RssType.Vndb, RssType.Ymgal }));
        Assert.That(kept, Does.Not.Contain(RssType.Steam));
    }

    [Test]
    public void MixedPhraser_SelectConsistentSources_PrefersExplicitIdWhenDisjoint()
    {
        Galgame bgm = new("Game A") { CnName = "游戏甲" };
        Galgame vndb = new("Game B") { CnName = "游戏乙" };
        List<KeyValuePair<RssType, Galgame>> metaList =
        [
            new(RssType.Bangumi, bgm),
            new(RssType.Vndb, vndb),
        ];
        bool[,] sameMatrix =
        {
            { true, false },
            { false, true },
        };
        var explicitIds = new string?[Enum.GetValues<RssType>().Length];
        explicitIds[(int)RssType.Vndb] = "v2016";

        HashSet<RssType> kept = MixedPhraser.SelectConsistentSources(metaList, sameMatrix, "Unknown", explicitIds);
        Assert.That(kept, Is.EquivalentTo(new[] { RssType.Vndb }));
    }

    [Test]
    public void VndbPhraser_SelectBestVndbResult_PicksBestAndRejectsUnrelated()
    {
        List<VndbVn> candidates =
        [
            new() { Id = "v9", Title = "Kanon", Titles = [new VndbTitle { Lang = "zh-Hans", Title = "雪之少女" }] },
            new() { Id = "v2016", Title = "Soukou Akki Muramasa", Titles = [new VndbTitle { Lang = "zh-Hans", Title = "装甲恶鬼村正" }] },
        ];

        VndbVn? matched = VndbPhraser.SelectBestVndbResult("装甲恶鬼村正", candidates);
        Assert.That(matched?.Id, Is.EqualTo("v2016"));

        VndbVn? rejected = VndbPhraser.SelectBestVndbResult("Game", candidates);
        Assert.That(rejected, Is.Null);
    }
}
