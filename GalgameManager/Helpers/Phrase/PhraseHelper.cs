using System.Reflection;
using GalgameManager.Enums;
using GalgameManager.Models;
using NugetPackage;
using PotatoDBMapper.Models;
using SQLite;
using Windows.Storage;

namespace GalgameManager.Helpers.Phrase;

public static class PhraseHelper
{
    private const string DbFile = @"Assets\Data\vn_mapper.db";

    /// <summary>
    /// 只采用完全匹配（两边游戏名归一化后一模一样）的映射，低于此相似度的一律不用，
    /// 宁可查不到也不要给出错误的映射
    /// </summary>
    public const double MinSimilarity = 1d;

    /// <summary>
    /// 判断查询词与候选标题是否构成可靠匹配：
    /// 结合标准化包含关系、Jaro 相似度与编辑距离重合度双重校验，避免短词虚高导致的误匹配。
    /// </summary>
    public static bool IsTitleMatchAcceptable(string? query, string? candidate, double minJaro = 0.62, double minEditScore = 0.35)
    {
        if (string.IsNullOrWhiteSpace(query) || string.IsNullOrWhiteSpace(candidate)) return false;
        var normQ = GalgameManager.Contracts.Phrase.IGalInfoPhraser.Normalize(query);
        var normC = GalgameManager.Contracts.Phrase.IGalInfoPhraser.Normalize(candidate);
        if (string.IsNullOrEmpty(normQ) || string.IsNullOrEmpty(normC)) return false;
        if (normQ == normC) return true;
        if (normQ.Length >= 3 && normC.Length >= 3 && (normC.Contains(normQ) || normQ.Contains(normC)))
            return true;

        var jaro = GalgameManager.Contracts.Phrase.IGalInfoPhraser.Similarity(query, candidate);
        if (jaro < minJaro) return false;
        var maxLen = Math.Max(normQ.Length, normC.Length);
        var editScore = 1.0 - (normQ.Levenshtein(normC) / (double)maxLen);
        return editScore >= minEditScore;
    }

    private static VnDbMapper? _vnDbMapper;
    private static Task? _unloadDbTask;
    private static bool _isUsing;

    private static void Init()
    {
        if (_vnDbMapper is not null) return;
        Assembly assembly = Assembly.GetExecutingAssembly();
        var file = Path.Combine(Path.GetDirectoryName(assembly.Location)!, DbFile);
        if (!File.Exists(file)) return;
        _vnDbMapper = new VnDbMapper();
        _vnDbMapper.Init(file);
        if (_unloadDbTask is not null)
            _unloadDbTask = Task.Run(async () =>
            {
                do
                {
                    await Task.Delay(1000 * 60 * 5); // 5 minutes
                    if (_isUsing) continue;
                    _vnDbMapper.Dispose();
                    _vnDbMapper = null;
                    _unloadDbTask = null;
                }while (_vnDbMapper is not null);
            });
    }

    public static async Task<int?> TryGetVndbIdAsync(string name) =>
        await TryGetMapAsync(name) is { } mapModel ? mapModel.VndbId : null;

    public static async Task<int?> TryGetBgmIdAsync(string name) =>
        await TryGetMapAsync(name) is { BgmId: > 0 } mapModel && mapModel.BgmSimilarity >= MinSimilarity
            ? mapModel.BgmId
            : null;

    public static async Task<int?> TryGetSteamIdAsync(string name) =>
        await TryGetMapAsync(name) is { SteamId: > 0 } mapModel && mapModel.SteamSimilarity >= MinSimilarity
            ? mapModel.SteamId
            : null;

    public static async Task<int?> TryGetSteamIdAsync(Galgame game) =>
        await TryGetMapAsync(game) is { SteamId: > 0 } mapModel && mapModel.SteamSimilarity >= MinSimilarity
            ? mapModel.SteamId
            : null;

    public static async Task<MapModel?> TryGetMapAsync(Galgame game)
    {
        _isUsing = true;
        try
        {
            Init();
            if (_vnDbMapper is null) return null;
            MapModel? result = null;
            if (!string.IsNullOrEmpty(game.Ids[(int)RssType.Vndb]) &&
                VndbPhraser.GetId(game.Ids[(int)RssType.Vndb]!) is > 0 and var vndbId)
                result ??= await _vnDbMapper.TryGetMapAsync(vndbId);
            if (!string.IsNullOrEmpty(game.Ids[(int)RssType.Bangumi]) &&
                int.TryParse(game.Ids[(int)RssType.Bangumi], out var bgmId) && bgmId > 0)
                result ??= (await _vnDbMapper.TryGetMapsWithBgmId(bgmId))
                    .FirstOrDefault(map => map.BgmSimilarity >= MinSimilarity);
            if (!string.IsNullOrEmpty(game.Name.Value))
                result ??= await TryGetMapAsync(game.Name.Value);
            return result;
        }
        finally
        {
            _isUsing = false;
        }
    }

    /// <summary>
    /// 获取别名列表，若无则返回空列表
    /// </summary>
    /// <param name="name"></param>
    /// <returns></returns>
    public static async Task<List<string>> TryGetAliasesAsync(string name)
    {
        List<string> result = [];
        _isUsing = true;
        try
        {
            Init();
            if (_vnDbMapper is null) return result;
            List<(MapModel model, double similarity)> tmp = await _vnDbMapper.TryGetMapsWithName(name, MinSimilarity);
            if (tmp.Count > 0)
            {
                var vndbId = tmp[0].model.VndbId;
                List<TitleModel> t = await _vnDbMapper.Db.Table<TitleModel>().Where(t => t.VndbId == vndbId).ToListAsync();
                result.AddRange(t.Where(tit => !string.IsNullOrEmpty(tit.Title)).Select(title => title.Title!));
            }
            return result;
        }
        finally
        {
            _isUsing = false;
        }
    }

    private static async Task<MapModel?> TryGetMapAsync(string name)
    {
        _isUsing = true;
        try
        {
            Init();
            if (_vnDbMapper is null) return null;
            List<(MapModel model, double similarity)> result =
                await _vnDbMapper.TryGetMapsWithName(name, MinSimilarity);
            // 结果由库按相似度从高到低排好序，取第一个即可
            return result.Count > 0 ? result[0].model : null;
        }
        finally
        {
            _isUsing = false;
        }
    }
}

public static class ExVndb
{
    private const string DbFile = @"Assets\Data\ex-vndb.db";
    private const string LocalDbFile = "ex-vndb.db";
    private static SQLiteAsyncConnection? _db;
    private static Task? _unloadDbTask;
    private static bool _isUsing;

    private static void Init()
    {
        if (_db is not null) return;
        Assembly assembly = Assembly.GetExecutingAssembly();
        var sourceFile = Path.Combine(Path.GetDirectoryName(assembly.Location)!, DbFile);

        // 获取数据文件夹路径（便携模式下位于程序目录旁）
        var localStateFolder = AppStoragePaths.LocalDataPath;
        var localDbPath = Path.Combine(localStateFolder, LocalDbFile);

        // 如果LocalState中不存在数据库文件，则从安装目录复制
        if (!File.Exists(localDbPath) && File.Exists(sourceFile))
        {
            try
            {
                File.Copy(sourceFile, localDbPath, true);
            }
            catch (Exception)
            {
                // 如果复制失败，尝试直接使用源文件
                if (File.Exists(sourceFile))
                    _db = new SQLiteAsyncConnection(sourceFile);
                return;
            }
        }

        // 使用LocalState文件夹中的数据库
        if (File.Exists(localDbPath))
        {
            _db = new SQLiteAsyncConnection(localDbPath);

            if (_unloadDbTask is not null)
                _unloadDbTask = Task.Run(async () =>
                {
                    do
                    {
                        await Task.Delay(1000 * 60 * 5); // 5 minutes
                        if (_isUsing) continue;
                        await _db.CloseAsync();
                        _db = null;
                        _unloadDbTask = null;
                    }while (_db is not null);
                });
        }
    }

    public static async Task<ExVn?> TryGetExVnAsync(string id)
    {
        _isUsing = true;
        try
        {
            Init();
            if (_db is null) return null;
            return await _db.Table<ExVn>().Where(v => v.Id == id).FirstOrDefaultAsync();
        }
        finally
        {
            _isUsing = false;
        }
    }

    [Table("Vns")]
    public class ExVn
    {
        [MaxLength(50)]
        public string Id { get; set; } = null!;

        [MaxLength(50)]
        public string? BestHeaderImage { get; set; }

        [MaxLength(50)]
        public string? AlternativeHeaderImage { get; set; }

        [MaxLength(3)]
        public string? HeaderImageVersion { get; set; }
    }
}
