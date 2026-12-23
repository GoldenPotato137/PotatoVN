using GalgameManager.Models;

namespace GalgameManager.Test.Helpers;

/// <summary>
/// 针对 HikarinagiId 外部 ID 匹配/冲突与标准化名称匹配的单元测试。
/// </summary>
[TestFixture]
public class UidAndStabilityFixTest
{
    [Test]
    public void GalgameUid_MatchesHikarinagiIdAndComputesSimilarity()
    {
        GalgameUid a = new() { Name = "ATRI -My Dear Moments-", HikarinagiId = "h123" };
        GalgameUid b = new() { Name = "亚托莉", HikarinagiId = "h123" };
        Assert.Multiple(() =>
        {
            Assert.That(a.GetMatchKind(b), Is.EqualTo(GalgameUidMatchKind.ExternalId));
            Assert.That(a.Similarity(b), Is.GreaterThanOrEqualTo(1));
        });
    }

    [Test]
    public void GalgameUid_RejectsConflictingHikarinagiId()
    {
        GalgameUid a = new() { Name = "ATRI", HikarinagiId = "h123" };
        GalgameUid b = new() { Name = "ATRI", HikarinagiId = "h456" };
        Assert.That(a.GetMatchKind(b), Is.EqualTo(GalgameUidMatchKind.None));
    }

    [Test]
    public void GalgameUid_MatchesNormalizedNameWhenNoExternalIds()
    {
        GalgameUid a = new() { Name = "ATRI -My Dear Moments-" };
        GalgameUid b = new() { Name = "atri -my dear moments-" };
        Assert.That(a.GetMatchKind(b), Is.EqualTo(GalgameUidMatchKind.NameOnly));
    }
}
