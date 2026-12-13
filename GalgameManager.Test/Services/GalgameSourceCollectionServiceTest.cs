using GalgameManager.Contracts.Services;
using GalgameManager.Enums;
using GalgameManager.Helpers;
using GalgameManager.Models;
using GalgameManager.Models.BgTasks;
using GalgameManager.Models.Sources;
using GalgameManager.Services;
using Moq;

namespace GalgameManager.Test.Services;

[TestFixture]
public class GalgameSourceCollectionServiceTest : ServiceTestBase
{
    private GalgameSourceCollectionService CreateService() =>
        new(Settings, BgTaskService.Object, InfoService.Object, CreateServiceProvider());

    private async Task<GalgameSourceCollectionService> CreateInitializedServiceAsync()
    {
        GalgameSourceCollectionService service = CreateService();
        await service.InitAsync();
        return service;
    }

    // 验证全新数据库下InitAsync会跑完所有数据升级：自动创建虚拟游戏库，并把各项升级完成标记持久化到设置中
    [Test]
    public async Task InitAsync_FreshDatabase_CreatesVirtualSource_AndPersistsDataStatus()
    {
        GalgameSourceCollectionService service = await CreateInitializedServiceAsync();

        Assert.That(service.GetGalgameSources().Count(s => s.SourceType == GalgameSourceType.Virtual),
            Is.EqualTo(1));
        LocalSettingStatus? status = await Settings.ReadSettingAsync<LocalSettingStatus>(KeyValues.DataStatus, true);
        Assert.That(status, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(status!.GalgameSourceFormatUpgrade, Is.True);
            Assert.That(status.GalgameSourceAddVirtualSource, Is.True);
            Assert.That(status.MetaBackupPerSourceUpgrade, Is.True);
            Assert.That(status.GalgameMultiInstallUpgrade, Is.True);
        });
    }

    // 验证添加一个全新的本地库：库进入集合、可按路径找回，且经UiThreadInvokeHelper降级内联触发的OnSourceChanged事件恰好一次
    [Test]
    public async Task AddGalgameSourceAsync_NewLocalFolder_AddsSource_AndRaisesOnSourceChanged()
    {
        GalgameSourceCollectionService service = await CreateInitializedServiceAsync();
        var raised = 0;
        service.OnSourceChanged += () => raised++;
        string path = CreateDir("lib");

        GalgameSourceBase source = await service.AddGalgameSourceAsync(GalgameSourceType.LocalFolder, path,
            tryGetGalgame: false);

        Assert.Multiple(() =>
        {
            Assert.That(service.GetGalgameSources(), Does.Contain(source));
            Assert.That(service.GetGalgameSource(GalgameSourceType.LocalFolder, path), Is.SameAs(source));
            // UiThreadInvokeHelper未初始化时内联执行，因此事件在测试中可被断言
            Assert.That(raised, Is.EqualTo(1));
        });
    }

    // 验证重复添加同类型、同路径的库会抛出PvnException，防止同一库被添加两次
    [Test]
    public async Task AddGalgameSourceAsync_DuplicatePath_ThrowsPvnException()
    {
        GalgameSourceCollectionService service = await CreateInitializedServiceAsync();
        string path = CreateDir("lib");
        await service.AddGalgameSourceAsync(GalgameSourceType.LocalFolder, path, tryGetGalgame: false);

        Assert.ThrowsAsync<PvnException>(() =>
            service.AddGalgameSourceAsync(GalgameSourceType.LocalFolder, path, tryGetGalgame: false));
    }

    // 验证库会真实持久化到LiteDB：用同一份设置/数据库新建service实例（模拟应用重启）后能把之前添加的库重新加载出来
    [Test]
    public async Task Sources_PersistedToLiteDB_CanReloadInNewInstance()
    {
        GalgameSourceCollectionService service = await CreateInitializedServiceAsync();
        string path = CreateDir("lib");
        await service.AddGalgameSourceAsync(GalgameSourceType.LocalFolder, path, tryGetGalgame: false);

        // 用同一份设置/数据库新建实例，模拟应用重启后的加载
        GalgameSourceCollectionService service2 = await CreateInitializedServiceAsync();

        GalgameSourceBase? reloaded = service2.GetGalgameSource(GalgameSourceType.LocalFolder, path);
        Assert.That(reloaded, Is.Not.Null);
        Assert.That(reloaded!.SourceType, Is.EqualTo(GalgameSourceType.LocalFolder));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Startup_OfflineDrive_PreservesLibraryAndInstallation(bool checkOnStart)
    {
        string[] drives = Directory.GetLogicalDrives();
        string? root = "ZYXWVUTSRQPONMLKJIHGFEDCBA".Select(letter => $@"{letter}:\")
            .FirstOrDefault(path => !drives.Contains(path, StringComparer.OrdinalIgnoreCase));
        if (root is null) Assert.Ignore("No unused drive letter available");

        GalgameSourceCollectionService service = await CreateInitializedServiceAsync();
        string path = Path.Combine(root!, "Library");
        GalgameSourceBase source = await service.AddGalgameSourceAsync(GalgameSourceType.LocalFolder,
            path, tryGetGalgame: false);
        source.CheckOnStart = checkOnStart;
        source.ScanOnStart = true;
        Galgame game = new("Game");
        GalgameAndPath entry = service.MoveInNoOperate(source, game, Path.Combine(path, "Game"))!;
        GalgameCollectionService.Setup(x => x.GetGalgameFromUuid(game.Uuid))
            .Returns(() => new Galgame("Game") { Uuid = game.Uuid });

        GalgameSourceCollectionService restarted = await CreateInitializedServiceAsync();
        await restarted.StartAsync();
        GalgameSourceBase? reloaded = restarted.GetGalgameSourceFromId(source.Id);
        Assert.That(reloaded, Is.Not.Null);
        Assert.That(reloaded!.Galgames.Single().EntryId, Is.EqualTo(entry.EntryId));
        BgTaskService.Verify(x => x.AddBgTask(It.IsAny<GetGalgameInSourceTask>()), Times.Never);

        GalgameSourceCollectionService next = await CreateInitializedServiceAsync();
        Assert.That(next.GetGalgameSourceFromId(source.Id)?.Galgames.Single().EntryId, Is.EqualTo(entry.EntryId));
    }

    [TestCase(true, true)]
    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    public async Task RefreshDrives_OnlyRestoresEnabledFeaturesOnce(bool watch, bool scan)
    {
        Mock<IGalgameSourceService> listener = new();
        SourceServiceFactory.SetResolverForTest(_ => listener.Object);
        GalgameSourceCollectionService service = await CreateInitializedServiceAsync();
        string path = CreateDir("library");
        GalgameSourceBase source = await service.AddGalgameSourceAsync(GalgameSourceType.LocalFolder,
            path, tryGetGalgame: false);
        string? original = source.VolumeId;
        source.Detect = watch;
        source.ScanOnStart = scan;
        GalgameAndPath entry = service.MoveInNoOperate(source, new Galgame("Game"), CreateDir("library/game"))!;
        listener.Invocations.Clear();
        int changes = 0;
        service.OnSourceChanged += () => changes++;

        // The path still exists, but the drive letter now belongs to another volume.
        source.VolumeId = "different-volume";
        await service.RefreshDrivesAsync();
        await service.RefreshDrivesAsync();
        listener.Verify(s => s.RemoveListenAsync(source), Times.Once);
        listener.Verify(s => s.AddListenAsync(source), Times.Never);
        BgTaskService.Verify(s => s.AddBgTask(It.IsAny<GetGalgameInSourceTask>()), Times.Never);

        source.VolumeId = original;
        await Task.WhenAll(service.RefreshDrivesAsync(), service.RefreshDrivesAsync());
        listener.Verify(s => s.AddListenAsync(source), watch ? Times.Once() : Times.Never());
        BgTaskService.Verify(s => s.AddBgTask(It.IsAny<GetGalgameInSourceTask>()), scan ? Times.Once() : Times.Never());
        Assert.That(changes, Is.EqualTo(2));
        Assert.That(source.Galgames.Single(), Is.SameAs(entry));
    }

    [Test]
    public async Task Startup_WrongVolumeWithMatchingFolder_PreservesBindingAndSkipsScan()
    {
        GalgameSourceCollectionService service = await CreateInitializedServiceAsync();
        string path = CreateDir("library");
        GalgameSourceBase source = await service.AddGalgameSourceAsync(GalgameSourceType.LocalFolder,
            path, tryGetGalgame: false);
        source.VolumeId = "other-volume";
        source.ScanOnStart = true;
        Galgame game = new("Game");
        service.MoveInNoOperate(source, game, Path.Combine(path, "missing-game"));
        GalgameCollectionService.Setup(x => x.GetGalgameFromUuid(game.Uuid)).Returns(game);

        GalgameSourceCollectionService restarted = await CreateInitializedServiceAsync();
        await restarted.StartAsync();
        await restarted.RefreshDrivesAsync();

        GalgameSourceBase reloaded = restarted.GetGalgameSourceFromId(source.Id)!;
        Assert.That(reloaded.VolumeId, Is.EqualTo("other-volume"));
        Assert.That(reloaded.Galgames, Has.Count.EqualTo(1));
        BgTaskService.Verify(s => s.AddBgTask(It.IsAny<GetGalgameInSourceTask>()), Times.Never);
    }

    [Test]
    public async Task RefreshDrives_KnownVolumeChangesLetter_RebasesOnlyThatLibrary()
    {
        GalgameSourceCollectionService service = await CreateInitializedServiceAsync();
        string path = CreateDir("library");
        GalgameSourceBase source = await service.AddGalgameSourceAsync(GalgameSourceType.LocalFolder,
            path, tryGetGalgame: false);
        if (source.VolumeId is null) Assert.Ignore("Test directory has no local volume GUID");
        string? unused = "ZYXWVUTSRQPONMLKJIHGFEDCBA".Select(letter => $@"{letter}:\")
            .FirstOrDefault(root => !Directory.GetLogicalDrives().Contains(root, StringComparer.OrdinalIgnoreCase));
        if (unused is null) Assert.Ignore("No unused drive letter available");
        source.Path = unused + path[3..];
        string oldGame = Path.Combine(source.Path, "game");
        string gamePath = CreateDir(Path.Combine("library", "game"));
        string outside = Path.Combine(TestDir, "other.txt");
        GalgameAndPath entry = service.MoveInNoOperate(source, new Galgame("Game"), oldGame,
            new LocalInstallationConfig
            {
                ExePath = Path.Combine(oldGame, "game.exe"),
                TextPath = outside,
                DetectedSavePath = GamePortablePath.Create(Path.Combine(oldGame, "save"), oldGame)
            })!;
        source.DontScanPath.Add(Path.Combine(source.Path, "ignored"));

        await service.RefreshDrivesAsync();

        Assert.That(source.Path, Is.EqualTo(path).IgnoreCase);
        Assert.That(entry.Path, Is.EqualTo(gamePath).IgnoreCase);
        Assert.That(entry.LocalConfig!.ExePath, Is.EqualTo(Path.Combine(gamePath, "game.exe")).IgnoreCase);
        Assert.That(entry.LocalConfig.TextPath, Is.EqualTo(outside));
        Assert.That(entry.LocalConfig.DetectedSavePath?.ToPath(), Is.EqualTo(Path.Combine(gamePath, "save")).IgnoreCase);
        Assert.That(source.DontScanPath.Single(), Is.EqualTo(Path.Combine(path, "ignored")).IgnoreCase);
    }

    [TestCase(true, 0)]
    [TestCase(false, 1)]
    public async Task Startup_MissingGameOnOnlineDrive_RespectsCheckOnStart(bool checkOnStart, int expected)
    {
        GalgameSourceCollectionService service = await CreateInitializedServiceAsync();
        string path = CreateDir("library");
        GalgameSourceBase source = await service.AddGalgameSourceAsync(GalgameSourceType.LocalFolder,
            path, tryGetGalgame: false);
        source.CheckOnStart = checkOnStart;
        service.MoveInNoOperate(source, new Galgame("Game"), Path.Combine(path, "missing"));

        await service.StartAsync();
        Assert.That(source.Galgames, Has.Count.EqualTo(expected));
    }

    [Test]
    public async Task InitAsync_DeletedLibraryOnOnlineDrive_StillRemovesLibrary()
    {
        GalgameSourceCollectionService service = await CreateInitializedServiceAsync();
        GalgameSourceBase source = await service.AddGalgameSourceAsync(GalgameSourceType.LocalFolder,
            Path.Combine(TestDir, "missing"), tryGetGalgame: false);
        source.CheckOnStart = true;
        service.Save(source);
        GalgameSourceCollectionService restarted = await CreateInitializedServiceAsync();
        Assert.That(restarted.GetGalgameSourceFromId(source.Id), Is.Null);
    }

    // 验证安装条目的移入/移出：移入时双向挂接到game.Sources与source.Galgames，移出后双向解除，并通知IGalgameCollectionService保存该游戏
    [Test]
    public async Task MoveInThenMoveOut_AttachesAndDetachesSourceEntry()
    {
        GalgameSourceCollectionService service = await CreateInitializedServiceAsync();
        string path = CreateDir("lib");
        GalgameSourceBase source = await service.AddGalgameSourceAsync(GalgameSourceType.LocalFolder, path,
            tryGetGalgame: false);
        Galgame game = new();
        string gamePath = CreateDir("lib/game1");

        GalgameAndPath? entry = service.MoveInNoOperate(source, game, gamePath);
        Assert.That(entry, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(game.Sources, Does.Contain(source));
            Assert.That(source.Galgames, Does.Contain(entry));
        });

        await service.MoveOutNoOperate(entry!);
        Assert.Multiple(() =>
        {
            Assert.That(game.Sources, Is.Empty);
            Assert.That(source.Galgames, Does.Not.Contain(entry));
        });
        GalgameCollectionService.Verify(x => x.SaveGalgameAsync(game), Times.Once);
    }

    // 验证路径嵌套的两个库会被正确计算出父子归属：子库的ParentSource指向父库，父库的SubSources包含子库
    [Test]
    public async Task AddGalgameSourceAsync_NestedPaths_ComputesParentChildRelation()
    {
        GalgameSourceCollectionService service = await CreateInitializedServiceAsync();
        string parentPath = CreateDir("a");
        string childPath = CreateDir("a/b");

        GalgameSourceBase parentSource = await service.AddGalgameSourceAsync(GalgameSourceType.LocalFolder,
            parentPath, tryGetGalgame: false);
        GalgameSourceBase childSource = await service.AddGalgameSourceAsync(GalgameSourceType.LocalFolder,
            childPath, tryGetGalgame: false);

        Assert.Multiple(() =>
        {
            Assert.That(childSource.ParentSource, Is.SameAs(parentSource));
            Assert.That(parentSource.SubSources, Does.Contain(childSource));
        });
    }

    // 验证通过"type://path"形式的URL能解析出库类型与路径，并找回对应的库实例
    [Test]
    public async Task GetGalgameSourceFromUrl_LocalFolderUrl_ResolvesSource()
    {
        GalgameSourceCollectionService service = await CreateInitializedServiceAsync();
        string path = CreateDir("lib");
        GalgameSourceBase source = await service.AddGalgameSourceAsync(GalgameSourceType.LocalFolder, path,
            tryGetGalgame: false);

        string url = GalgameSourceBase.CalcUrl(GalgameSourceType.LocalFolder, path);

        Assert.That(service.GetGalgameSourceFromUrl(url), Is.SameAs(source));
    }
}
