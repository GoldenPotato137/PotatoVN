using GalgameManager.Models;

namespace GalgameManager.Test.Models;

[TestFixture]
public class GalgameTest
{
    // 验证初始构造的LockableProperty实例（未经过整体替换）修改.Value也会触发GalPropertyChanged
    [Test]
    public void InitialLockableProperty_ValueEdit_RaisesGalPropertyChanged()
    {
        Galgame game = new("测试游戏");
        List<string> changed = new();
        game.GalPropertyChanged += (_, name, _) => changed.Add(name);

        game.Developer.Value = "新开发商";
        game.Engine.Value = "新引擎";

        Assert.That(changed, Is.EqualTo(new[] { nameof(Galgame.Developer), nameof(Galgame.Engine) }));
    }

    // 验证整体替换LockableProperty属性后的绑定行为：替换本身不触发GalPropertyChanged
    // （批量更新场景由GalgameMutated等显式路径兜底），旧实例被解绑、新实例已绑定
    [Test]
    public void ReplacedLockableProperty_OldInstanceUnbound_NewInstanceBound()
    {
        Galgame game = new("测试游戏");
        LockableProperty<string> oldDeveloper = game.Developer;
        var count = 0;
        game.GalPropertyChanged += (_, _, _) => count++;

        game.Developer = "整体替换";
        Assert.That(count, Is.EqualTo(0));

        oldDeveloper.Value = "修改旧实例";
        Assert.That(count, Is.EqualTo(0));

        game.Developer.Value = "修改新实例";
        Assert.That(count, Is.EqualTo(1));
    }

    [Test]
    public void UpdateLastPlayTime_SameDay_PreservesTimeOfDay()
    {
        DateTime expected = new(2026, 3, 10, 23, 34, 34);
        Galgame game = new("测试游戏")
        {
            PlayedTime = new Dictionary<string, int> { ["2026/3/10"] = 30 },
            LastPlayTime = expected,
        };

        game.UpdateLastPlayTime();

        Assert.That(game.LastPlayTime, Is.EqualTo(expected));
    }

    [Test]
    public void UpdateLastPlayTime_DifferentDay_UpdatesToMaxDate()
    {
        Galgame newerAdded = new("新增更晚日期")
        {
            PlayedTime = new Dictionary<string, int>
            {
                ["2026/3/9"] = 20,
                ["2026/3/10"] = 30,
            },
            LastPlayTime = new DateTime(2026, 3, 9, 20, 0, 0),
        };
        Galgame latestRemoved = new("删除最新日期")
        {
            PlayedTime = new Dictionary<string, int> { ["2026/3/9"] = 20 },
            LastPlayTime = new DateTime(2026, 3, 10, 23, 34, 34),
        };

        newerAdded.UpdateLastPlayTime();
        latestRemoved.UpdateLastPlayTime();

        Assert.Multiple(() =>
        {
            Assert.That(newerAdded.LastPlayTime, Is.EqualTo(new DateTime(2026, 3, 10)));
            Assert.That(latestRemoved.LastPlayTime, Is.EqualTo(new DateTime(2026, 3, 9)));
        });
    }

    [Test]
    public void UpdateLastPlayTime_EmptyPlayedTime_ResetsToMinValue()
    {
        Galgame game = new("清空游玩时长")
        {
            LastPlayTime = new DateTime(2026, 3, 10, 23, 34, 34),
        };

        game.UpdateLastPlayTime();

        Assert.That(game.LastPlayTime, Is.EqualTo(DateTime.MinValue));
    }

    [Test]
    public void MergeTime_SameDayWithoutOtherTimestamp_PreservesCurrentTimeOfDay()
    {
        DateTime expected = new(2026, 3, 10, 23, 34, 34);
        Galgame game = new("本地游戏")
        {
            PlayedTime = new Dictionary<string, int> { ["2026/3/10"] = 30 },
            LastPlayTime = expected,
        };
        Galgame synced = new()
        {
            PlayedTime = new Dictionary<string, int> { ["2026/3/10"] = 60 },
        };

        game.MergeTime(synced);

        Assert.Multiple(() =>
        {
            Assert.That(game.TotalPlayTime, Is.EqualTo(60));
            Assert.That(game.LastPlayTime, Is.EqualTo(expected));
        });
    }

    [Test]
    public void MergeTime_SameDayWithBothTimestamps_KeepsLaterTime()
    {
        DateTime earlier = new(2026, 3, 10, 10, 0, 0);
        DateTime later = new(2026, 3, 10, 22, 15, 30);

        Galgame gameTakesOther = new("取对方更晚时间")
        {
            PlayedTime = new Dictionary<string, int> { ["2026/3/10"] = 30 },
            LastPlayTime = earlier,
        };
        gameTakesOther.MergeTime(new Galgame
        {
            PlayedTime = new Dictionary<string, int> { ["2026/3/10"] = 45 },
            LastPlayTime = later,
        });

        Galgame gameKeepsOwn = new("保留己方更晚时间")
        {
            PlayedTime = new Dictionary<string, int> { ["2026/3/10"] = 30 },
            LastPlayTime = later,
        };
        gameKeepsOwn.MergeTime(new Galgame
        {
            PlayedTime = new Dictionary<string, int> { ["2026/3/10"] = 45 },
            LastPlayTime = earlier,
        });

        Assert.Multiple(() =>
        {
            Assert.That(gameTakesOther.LastPlayTime, Is.EqualTo(later));
            Assert.That(gameKeepsOwn.LastPlayTime, Is.EqualTo(later));
        });
    }

    [Test]
    public void MergeTime_CrossDay_UpdatesToMaxDateOrOtherTimeOnMaxDate()
    {
        DateTime otherTime = new(2026, 3, 10, 18, 30, 0);
        Galgame withOtherTime = new("跨日采用对方精确时间")
        {
            PlayedTime = new Dictionary<string, int> { ["2026/3/9"] = 30 },
            LastPlayTime = new DateTime(2026, 3, 9, 20, 0, 0),
        };
        var lastPlayTimeChangedCount = 0;
        withOtherTime.GalPropertyChanged += (_, name, _) =>
        {
            if (name == nameof(Galgame.LastPlayTime)) lastPlayTimeChangedCount++;
        };
        withOtherTime.MergeTime(new Galgame
        {
            PlayedTime = new Dictionary<string, int> { ["2026/3/10"] = 45 },
            LastPlayTime = otherTime,
        });

        Galgame withoutOtherTime = new("跨日无对方精确时间回退日期")
        {
            PlayedTime = new Dictionary<string, int> { ["2026/3/9"] = 30 },
            LastPlayTime = new DateTime(2026, 3, 9, 20, 0, 0),
        };
        withoutOtherTime.MergeTime(new Galgame
        {
            PlayedTime = new Dictionary<string, int> { ["2026/3/10"] = 45 },
        });

        Assert.Multiple(() =>
        {
            Assert.That(withOtherTime.LastPlayTime, Is.EqualTo(otherTime));
            Assert.That(lastPlayTimeChangedCount, Is.EqualTo(1));
            Assert.That(withoutOtherTime.LastPlayTime, Is.EqualTo(new DateTime(2026, 3, 10)));
        });
    }

    [Test]
    public void MergeTime_EmptyPlayedTime_ResetsLastPlayTimeToMinValue()
    {
        Galgame game = new("空时长合并")
        {
            LastPlayTime = new DateTime(2026, 3, 10, 12, 0, 0),
        };

        game.MergeTime(new Galgame());

        Assert.That(game.LastPlayTime, Is.EqualTo(DateTime.MinValue));
    }
}
