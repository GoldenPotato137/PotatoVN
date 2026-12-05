using GalgameManager.Helpers.Phrase;

namespace GalgameManager.Test.Helpers.Phraser;

[TestFixture]
[Category("Phraser")]
public class PhraseHelperTest
{
    [Test]
    [TestCase("恋爱成双", 32811)]
    [TestCase("ambitious mission", 33036)]
    [TestCase("近月少女的礼仪2.2 A×L+SA!!", 21501)]
    [TestCase("魔女的夜宴", 16044)]
    [TestCase("甜糖热恋! -sugarfull tempering-", 20196)] // 映射库里的中文名已由“糖调！”改为“甜糖热恋”
    [TestCase("近月少女的礼仪", 10680)]
    [TestCase("恋爱×决胜战", 28633)]
    [TestCase("冥契的牧神节", 29383)]
    [TestCase("大图书馆的牧羊人 -Dreaming Sheep-", 12480)]
    public async Task TryGetVndbIdAsyncTest(string name, int target)
    {
        // Arrange
        // Act
        var id = await PhraseHelper.TryGetVndbIdAsync(name);
        // Assert
        Assert.That(id, Is.EqualTo(target));
    }

    [Test]
    [TestCase("恋爱成双", 356907)]
    [TestCase("星光咖啡馆与死神之蝶", 289599)]
    [TestCase("少女理论及其之后的周边 -美好年代篇-", 143835)]
    [TestCase("美少女万华镜 -理与迷宫的少女-", 295320)]
    [TestCase("近月少女的礼仪", 44123)]
    [TestCase("千恋万花", 172612)]
    [TestCase("水仙", 1167)]
    public async Task TryGetBgmIdAsyncTest(string name, int target)
    {
        // Arrange
        // Act
        var id = await PhraseHelper.TryGetBgmIdAsync(name);
        // Assert
        Assert.That(id, Is.EqualTo(target));
    }

    /// <summary>
    /// 现在只采用相似度为<see cref="PhraseHelper.MinSimilarity"/>（即完全匹配）的映射，
    /// 名字与映射库里的标题对不上时不再模糊匹配，宁可查不到也不给出可能错误的映射
    /// </summary>
    [Test]
    [TestCase("青春好奇相伴的三角恋爱")] // 映射库的title表里没有收录这个中文名
    [TestCase("大图书馆的牧羊人 - Dreaming Sheep")] // 库里是“-Dreaming Sheep-”，连字符对不上
    public async Task TryGetBgmIdAsyncInexactNameTest(string name)
    {
        // Arrange
        // Act
        var id = await PhraseHelper.TryGetBgmIdAsync(name);
        // Assert
        Assert.That(id, Is.Null);
    }

    [Test]
    public async Task TryGetSteamIdAsync_WithVndbId32811AndNullName_Returns3113990()
    {
        // Arrange
        GalgameManager.Models.Galgame game = new()
        {
            Name = { Value = null },
            Ids = { [(int)GalgameManager.Enums.RssType.Vndb] = "32811" },
        };
        // Act
        var id = await PhraseHelper.TryGetSteamIdAsync(game);
        // Assert
        Assert.That(id, Is.EqualTo(3113990));
    }
}
