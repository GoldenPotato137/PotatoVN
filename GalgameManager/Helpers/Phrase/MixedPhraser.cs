using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Reflection;
using CommunityToolkit.Mvvm.Messaging;
using GalgameManager.Contracts.Phrase;
using GalgameManager.Enums;
using GalgameManager.Models;
using PotatoDBMapper.Models;

namespace GalgameManager.Helpers.Phrase;

public class MixedPhraser : IGalInfoPhraser, IGalCharacterPhraser, IGalStaffParser, IGalCoversParser
{
    private MixedPhraserData _data;
    private IEnumerable<string> _developerList;
    private bool _init;
    private Dictionary<RssType, IGalInfoPhraser?> _phrasers = new();
    private readonly IMessenger? _bus;

    private void Init()
    {
        _init = true;
        _developerList = ProducerDataHelper.Producers.SelectMany(p => p.Names);
    }

    private string? GetDeveloperFromTags(Galgame galgame)
    {
        if (!_init)
            Init();
        string? result = null;
        foreach (var tag in galgame.Tags.Value!)
        {
            double maxSimilarity = 0;
            foreach (var dev in _developerList)
            {
                if (IGalInfoPhraser.Similarity(dev, tag) > maxSimilarity)
                {
                    maxSimilarity = IGalInfoPhraser.Similarity(dev, tag);
                    result = dev;
                }
            }

            if (result != null && maxSimilarity > 0.75) // magic number: 一个tag和开发商的相似度大于0.75就认为是开发商
                break;
        }

        return result;
    }

    private bool IsPhraserEnabled(RssType rssType)
    {
        return rssType switch
        {
            RssType.Bangumi => _data.Enabled.BangumiEnabled,
            RssType.Vndb => _data.Enabled.VndbEnabled,
            RssType.Ymgal => _data.Enabled.YmgalEnabled,
            RssType.Steam => _data.Enabled.SteamEnabled,
            RssType.Hikarinagi => _data.Enabled.HikarinagiEnabled,
            _ => true
        };
    }

    public MixedPhraser(IGalInfoPhraser bgmPhraser, IGalInfoPhraser vndbPhraser, IGalInfoPhraser ymgalPhraser,
        IGalInfoPhraser steamParser, IGalInfoPhraser hikarinagiPhraser, MixedPhraserData data, IMessenger? bus = null)
    {
        _phrasers[RssType.Bangumi] = bgmPhraser;
        _phrasers[RssType.Vndb] = vndbPhraser;
        _phrasers[RssType.Ymgal] = ymgalPhraser;
        _phrasers[RssType.Steam] = steamParser;
        _phrasers[RssType.Hikarinagi] = hikarinagiPhraser;
        _data = data;
        _developerList = new List<string>();
        _bus = bus;
    }

    public async Task<Galgame?> GetGalgameInfo(Galgame galgame)
    {
        if (!_init) Init();
        Dictionary<RssType, Task<Galgame?>?> phraserTasks = new();
        object lockObj = new();
        foreach (RssType phraserType in RssTypeHelper.UsablePhrasers)
        {
            if (_phrasers.TryGetValue(phraserType, out IGalInfoPhraser? phraser) && phraser != null && IsPhraserEnabled(phraserType))
            {
                if (galgame.Ids[(int)phraserType] == "-1") continue;
                Galgame game = new() { Name = galgame.Name };
                game.RssType = phraserType;
                game.Ids = (string?[])galgame.Ids.Clone();
                lock (lockObj)
                {
                    phraserTasks[phraserType] = phraser.GetGalgameInfo(game);
                }
                _ = phraserTasks[phraserType]!.ContinueWith(_ =>
                {
                    _bus?.Send(new GalgameParsingEventArgs(galgame, GetWaitingMsg()));
                });
            }
        }

        _bus?.Send(new GalgameParsingEventArgs(galgame, GetWaitingMsg()));
        List<Task<Galgame?>> pending;
        lock (lockObj)
            pending = phraserTasks.Values.Where(t => t != null).Cast<Task<Galgame?>>().ToList();
        if (pending.Count > 0)
        {
            try
            {
                if (_data.TimeoutSeconds > 0)
                    await Task.WhenAll(pending).WaitAsync(TimeSpan.FromSeconds(_data.TimeoutSeconds));
                else
                    await Task.WhenAll(pending);
            }
            catch (TimeoutException)
            {
                // Soft timeout: drop incomplete sources below.
            }
            catch (Exception)
            {
                // WhenAll throws if any task faults; incomplete/faulted sources are dropped below.
            }
        }

        foreach (var (rssType, task) in phraserTasks.ToList())
        {
            if (task is null) continue;
            if (!task.IsCompletedSuccessfully)
            {
                lock (lockObj)
                    phraserTasks[rssType] = null;
            }
        }

        Dictionary<RssType, Galgame> metas = new();
        Galgame result = new();
        foreach (var (rssType, task) in phraserTasks)
        {
            if (task == null) continue;
            if (await task is { } game)
            {
                metas[rssType] = game;
                result.Ids[(int)rssType] = game.Id;
            }
        }
        foreach (RssType rss in RssTypeHelper.UsablePhrasers.Where(rss => galgame.Ids[(int)rss] == "-1"))
            result.Ids[(int)rss] = "-1";

        if (metas.Count == 0) return null;

        // 对比所有的phraser的游戏名（含原名/中文译名等候选标题及本地映射表ID）
        // 如果有一个phraser的游戏名和当前的游戏名不一样，就认为是不同的游戏，重新获取

        // 构建源之间“同一游戏”的邻接关系，找出最大共识群并剔除离群搜错源
        List<KeyValuePair<RssType, Galgame>> metaList = metas.ToList();
        var n = metaList.Count;
        bool[,] sameMatrix = new bool[n, n];
        MapModel? mapped = n > 1 ? await PhraseHelper.TryGetMapAsync(result) : null;

        for (var i = 0; i < n; i++)
        {
            sameMatrix[i, i] = true;
            for (var j = i + 1; j < n; j++)
            {
                if (AreSameGame(metaList[i], metaList[j], mapped))
                {
                    sameMatrix[i, j] = true;
                    sameMatrix[j, i] = true;
                }
            }
        }

        var queryName = galgame.Name.Value ?? string.Empty;
        HashSet<RssType> keepTypes = SelectConsistentSources(metaList, sameMatrix, queryName, galgame.Ids);
        foreach (RssType rssType in metas.Keys.ToList())
        {
            if (keepTypes.Contains(rssType)) continue;
            metas.Remove(rssType);
            result.Ids[(int)rssType] = null;
        }

        // 合并信息
        result.RssType = RssType.Mixed;
        result.UpdateMixedId();
        // name
        if (_data.Enabled.NameEnabled)
            result.Name = GetValue(metas, nameof(Galgame.Name), _ => true,
                new LockableProperty<string>(string.Empty));
        // description
        if (_data.Enabled.DescriptionEnabled)
            result.Description = GetValue(metas, nameof(Galgame.Description),
                _ => true, new LockableProperty<string>(string.Empty));
        // expectedPlayTime
        if (_data.Enabled.ExpectedPlayTimeEnabled)
            result.ExpectedPlayTime = GetValue(metas, nameof(Galgame.ExpectedPlayTime),
                meta => CheckStr(meta.ExpectedPlayTime.Value),
                new LockableProperty<string>(Galgame.DefaultString));
        // rating
        if (_data.Enabled.RatingEnabled)
            result.Rating = GetValue(metas, nameof(Galgame.Rating),
                _ => true, new LockableProperty<float>(0));
        // imageUrl
        if (_data.Enabled.ImageUrlEnabled)
        {
            result.ImageUrl = GetValue<string>(metas, nameof(Galgame.ImageUrl),
                meta => CheckStr(meta.ImageUrl), null!);
            foreach (RssType type in _data.Order.ImageUrlOrder)
                if (metas.TryGetValue(type, out Galgame? tmp) && !string.IsNullOrEmpty(tmp?.ImageUrl))
                    result.AlternateImageUrls.Add(tmp.ImageUrl);
            result.AlternateImageUrls.Remove(result.ImageUrl);
        }
        // release date
        if (_data.Enabled.ReleaseDateEnabled)
            result.ReleaseDate = GetValue(metas, nameof(Galgame.ReleaseDate),
                meta => meta.ReleaseDate.Value != DateTime.MinValue,
                new LockableProperty<DateTime>(DateTime.MinValue));
        // characters
        if (_data.Enabled.CharactersEnabled)
            result.Characters = GetValue(metas, nameof(Galgame.Characters),
                meta => meta.Characters.Count > 0, new ObservableCollection<GalgameCharacter>());
        // Chinese name
        if (_data.Enabled.CnNameEnabled)
            result.CnName = GetValue(metas, nameof(Galgame.CnName),
                meta => CheckStr(meta.CnName), string.Empty);
        // tags (must be scraped before developer extraction from tags)
        if (_data.Enabled.TagsEnabled)
            result.Tags = GetValue(metas, nameof(Galgame.Tags),
                meta => meta.Tags.Value?.Count > 0,
                new LockableProperty<ObservableCollection<string>>(new ObservableCollection<string>()));
        // developer
        if (_data.Enabled.DeveloperEnabled)
        {
            result.Developer = GetValue(metas, nameof(Galgame.Developer),
                meta => CheckStr(meta.Developer),
                new LockableProperty<string>(Galgame.DefaultString));
            // developer from tag
            if (_data.Enabled.TagsEnabled && result.Developer == Galgame.DefaultString)
            {
                var tmp = GetDeveloperFromTags(result);
                if (tmp != null)
                    result.Developer = tmp;
            }
        }
        // engine
        if (_data.Enabled.EngineEnabled)
        {
            result.Engine = GetValue(metas, nameof(Galgame.Engine),
                meta => CheckStr(meta.Engine),
                new LockableProperty<string>(Galgame.DefaultString));
        }

        _bus?.Send(new GalgameParsingEventArgs(galgame, "done!"));
        return result;

        bool CheckStr(string? str) => !string.IsNullOrEmpty(str) && str != Galgame.DefaultString;

        static bool AreSameGame(KeyValuePair<RssType, Galgame> first, KeyValuePair<RssType, Galgame> second,
            MapModel? map)
        {
            if (IsMatchedByMap(first.Key, first.Value.Id, map) && IsMatchedByMap(second.Key, second.Value.Id, map))
                return true;
            List<string> titles1 = GetCandidateTitles(first.Value);
            foreach (var name1 in titles1)
            {
                foreach (var name2 in GetCandidateTitles(second.Value))
                {
                    int threshold = (int)(Math.Max(name1.Length, name2.Length) * 0.3);
                    if (name1.Levenshtein(name2) <= threshold)
                        return true;
                }
            }
            return false;
        }

        static List<string> GetCandidateTitles(Galgame meta)
        {
            List<string> titles = [];
            AddTitle(meta.Name.Value);
            AddTitle(meta.CnName);
            AddTitle(meta.ChineseName.Value);
            AddTitle(meta.OriginalName.Value);
            if (titles.Count == 0) titles.Add(string.Empty);
            return titles;

            void AddTitle(string? title)
            {
                if (!string.IsNullOrWhiteSpace(title) && title != Galgame.DefaultString && !titles.Contains(title))
                    titles.Add(title);
            }
        }

        static bool IsMatchedByMap(RssType rssType, string? rawId, MapModel? map)
        {
            if (map is null || string.IsNullOrEmpty(rawId)) return false;
            return rssType switch
            {
                RssType.Vndb => map.VndbId > 0 && VndbPhraser.GetId(rawId) == map.VndbId,
                RssType.Bangumi => map.BgmId > 0 && map.BgmSimilarity >= PhraseHelper.MinSimilarity &&
                                   int.TryParse(rawId, out var bgmId) && bgmId == map.BgmId,
                RssType.Steam => map.SteamId > 0 && map.SteamSimilarity >= PhraseHelper.MinSimilarity &&
                                 int.TryParse(rawId, out var steamId) && steamId == map.SteamId,
                RssType.Ymgal => map.YmgalId > 0 && map.YmgalSimilarity >= PhraseHelper.MinSimilarity &&
                                 int.TryParse(rawId, out var ymgalId) && ymgalId == map.YmgalId,
                _ => false,
            };
        }

        string GetWaitingMsg()
        {
            lock (lockObj)
            {
                var tmp = "MixedParser_WaitingMsg".GetLocalized();
                foreach (var (rssType, task) in phraserTasks)
                {
                    if (task == null) continue;
                    if (!task.IsCompleted)
                        tmp += rssType + " ";
                }
                return tmp.Trim();
            }
        }
    }

    /// <summary>
    /// 基于各数据源之间“是否同一游戏”的邻接矩阵，选出最大共识连通分量并剔除离群错误源；
    /// 若无任意两源互认，则优先保留用户显式指定 ID 的源，否则选择与查询名最匹配的单个源。
    /// </summary>
    public static HashSet<RssType> SelectConsistentSources(
        IReadOnlyList<KeyValuePair<RssType, Galgame>> metaList,
        bool[,] sameMatrix,
        string queryName,
        string?[]? explicitIds)
    {
        var n = metaList.Count;
        if (n <= 1) return metaList.Select(m => m.Key).ToHashSet();

        // 计算所有连通分量（共识群）
        var visited = new bool[n];
        List<List<int>> components = [];
        for (var i = 0; i < n; i++)
        {
            if (visited[i]) continue;
            List<int> comp = [];
            Queue<int> q = new();
            q.Enqueue(i);
            visited[i] = true;
            while (q.Count > 0)
            {
                var cur = q.Dequeue();
                comp.Add(cur);
                for (var nxt = 0; nxt < n; nxt++)
                {
                    if (!visited[nxt] && sameMatrix[cur, nxt])
                    {
                        visited[nxt] = true;
                        q.Enqueue(nxt);
                    }
                }
            }
            components.Add(comp);
        }

        // 若存在显式指定的外部 ID，且某共识群覆盖了显式 ID，则优先保留该群
        HashSet<RssType> explicitTypes = [];
        if (explicitIds is not null)
        {
            for (var i = 0; i < n; i++)
            {
                var rss = metaList[i].Key;
                if ((int)rss < explicitIds.Length &&
                    !string.IsNullOrWhiteSpace(explicitIds[(int)rss]) &&
                    explicitIds[(int)rss] != "-1")
                {
                    explicitTypes.Add(rss);
                }
            }
        }

        List<int> bestComp = components
            .OrderByDescending(c => c.Count(idx => explicitTypes.Contains(metaList[idx].Key)))
            .ThenByDescending(c => c.Count)
            .ThenByDescending(c => c.Max(idx => CalcQuerySimilarity(queryName, metaList[idx].Value)))
            .First();

        return bestComp.Select(idx => metaList[idx].Key).ToHashSet();

        static double CalcQuerySimilarity(string q, Galgame game)
        {
            if (string.IsNullOrWhiteSpace(q)) return 0;
            double best = 0;
            foreach (var candidate in new[] { game.Name.Value, game.CnName, game.ChineseName.Value, game.OriginalName.Value })
            {
                if (string.IsNullOrWhiteSpace(candidate) || candidate == Galgame.DefaultString) continue;
                best = Math.Max(best, IGalInfoPhraser.Similarity(q, candidate));
            }
            return best;
        }
    }

    public void UpdateData(IGalInfoPhraserData data) => _data = (MixedPhraserData)data;

    public RssType GetPhraseType() => RssType.Mixed;

    /// <summary>
    /// 获取封面图片，遍历所有支持Cover的解析器
    /// </summary>
    public async Task<List<string>> GetGalCoversAsync(Galgame galgame)
    {
        if (!_init) Init();
        List<string> result = [];
        foreach (RssType phraserType in _data.Order.ImageUrlOrder)
        {
            if (!IsPhraserEnabled(phraserType)) continue;
            if (galgame.Ids[(int)phraserType] == "-1") continue;
            if (_phrasers.TryGetValue(phraserType, out IGalInfoPhraser? phraser) &&
                phraser != null && phraser is IGalCoversParser coverParser)
            {
                Galgame game = new() { Name = galgame.Name };
                game.RssType = phraserType;
                game.Ids = (string?[])galgame.Ids.Clone();

                try
                {
                    List<string> covers = await coverParser.GetGalCoversAsync(game);
                    result.AddRange(covers);
                }
                catch
                {
                    // ignore individual phraser failures
                }
            }
        }
        return result.Distinct().ToList();
    }

    public async Task<GalgameCharacter?> GetGalgameCharacter(GalgameCharacter galgameCharacter)
    {
        foreach (RssType phraserType in _data.Order.CharactersOrder)
        {
            if (galgameCharacter.Ids[(int)phraserType] != null &&
                _phrasers.TryGetValue(phraserType, out IGalInfoPhraser? phraser) &&
                phraser is IGalCharacterPhraser characterPhraser)
                return await characterPhraser.GetGalgameCharacter(galgameCharacter);
        }

        return null;
    }

    private T GetValue<T>(Dictionary<RssType, Galgame> metas, string propName, Func<Galgame, bool> isValueAvailable,
        T defaultValue)
    {
        ObservableCollection<RssType> order = GetOrder();
        foreach (RssType rssType in order)
        {
            if (!metas.TryGetValue(rssType, out Galgame? meta)) continue;
            if (isValueAvailable(meta))
                return (T)(meta.GetType().GetProperty(propName)?.GetValue(meta) ??
                           meta.GetType().GetField(propName)?.GetValue(meta)!);
        }

        return defaultValue;

        ObservableCollection<RssType> GetOrder()
        {
            Type type = typeof(MixedPhraserOrder);
            PropertyInfo? prop = type.GetProperty($"{propName}Order");
            Debug.Assert(prop != null, nameof(prop) + " != null");
            return (ObservableCollection<RssType>)prop.GetValue(_data.Order)!;
        }
    }

    public async Task<Staff?> GetStaffAsync(Staff staff)
    {
        foreach (RssType phraserType in _data.Order.StaffOrder)
        {
            try
            {
                if (staff.Ids[(int)phraserType] != null &&
                    _phrasers.TryGetValue(phraserType, out IGalInfoPhraser? phraser) &&
                    phraser is IGalStaffParser staffParser)
                    return await staffParser.GetStaffAsync(staff);
            }
            catch (Exception)
            {
                //ignore
            }
        }

        return null;
    }

    public async Task<List<StaffRelation>> GetStaffsAsync(Galgame game)
    {
        foreach (RssType phraserType in _data.Order.StaffOrder)
        {
            try
            {
                if (game.Ids[(int)phraserType] != null &&
                    _phrasers.TryGetValue(phraserType, out IGalInfoPhraser? phraser) &&
                    phraser is IGalStaffParser staffParser)
                    return await staffParser.GetStaffsAsync(game);
            }
            catch (Exception)
            {
                // ignore
            }
        }
        return [];
    }
}

public class MixedPhraserOrder
{
    // 版本号，每次添加新搜刮器/添加新字段的时候都应该把这个数字+1，以便galgameCollectionService能够更新配置中已有的顺序配置
    // 更新配置不需要手动编写，已经在GalgameCollectionService中使用反射实现，会自动添加新的默认配置
    public const int Version = 14;

    // 为什么使用ObservableCollection：为了能够在MixedPhraserOrderDialog中使顺序能够drag&drop
    // 所有变量都应该命名为：{字段名}Order，此处字段名应该与Galgame中对应的字段名一致（为了让GetValue中的反射能够找到对应的字段）
    public ObservableCollection<RssType> NameOrder { get; set; } = new();
    public ObservableCollection<RssType> DescriptionOrder { get; set; } = new();
    public ObservableCollection<RssType> ExpectedPlayTimeOrder { get; set; } = new();
    public ObservableCollection<RssType> RatingOrder { get; set; } = new();
    public ObservableCollection<RssType> ImageUrlOrder { get; set; } = new();
    public ObservableCollection<RssType> ReleaseDateOrder { get; set; } = new();
    public ObservableCollection<RssType> CharactersOrder { get; set; } = new();
    public ObservableCollection<RssType> CnNameOrder { get; set; } = new();
    public ObservableCollection<RssType> DeveloperOrder { get; set; } = new();
    public ObservableCollection<RssType> EngineOrder { get; set; } = new();
    public ObservableCollection<RssType> TagsOrder { get; set; } = new();
    public ObservableCollection<RssType> StaffOrder { get; set; } = new();

    public MixedPhraserOrder SetToDefault(bool isChineseCulture = true)
    {

        // Hikarinagi不提供评分与Staff信息（且评分合并不做空值检查），故RatingOrder/StaffOrder中不加入Hikarinagi
        if (isChineseCulture)
        {
            // 中文用户偏好的顺序设置
            NameOrder = new() { RssType.Hikarinagi, RssType.Bangumi, RssType.Ymgal, RssType.Vndb, RssType.Steam };
            DescriptionOrder = new() { RssType.Hikarinagi, RssType.Bangumi, RssType.Ymgal, RssType.Vndb, RssType.Steam };
            ExpectedPlayTimeOrder = new() { RssType.Vndb };
            RatingOrder = new() { RssType.Bangumi, RssType.Vndb };
            ImageUrlOrder = new() { RssType.Steam, RssType.Vndb, RssType.Hikarinagi, RssType.Bangumi, RssType.Ymgal,  };
            ReleaseDateOrder = new() { RssType.Hikarinagi, RssType.Bangumi, RssType.Ymgal, RssType.Vndb };
            CharactersOrder = new() { RssType.Hikarinagi, RssType.Bangumi, RssType.Ymgal, RssType.Vndb };
            CnNameOrder = new() { RssType.Hikarinagi, RssType.Bangumi, RssType.Ymgal, RssType.Vndb };
            DeveloperOrder = new() { RssType.Hikarinagi, RssType.Bangumi, RssType.Ymgal, RssType.Vndb, RssType.Steam };
            EngineOrder = new() { RssType.Vndb };
            TagsOrder = new() { RssType.Hikarinagi, RssType.Bangumi, RssType.Vndb, RssType.Steam };
            StaffOrder = new() { RssType.Bangumi, RssType.Ymgal, RssType.Vndb };
        }
        else
        {
            // 非中文用户偏好的顺序设置
            NameOrder = new() { RssType.Vndb, RssType.Ymgal, RssType.Hikarinagi, RssType.Bangumi, RssType.Steam };
            DescriptionOrder = new() { RssType.Vndb, RssType.Ymgal, RssType.Steam, RssType.Hikarinagi, RssType.Bangumi };
            ExpectedPlayTimeOrder = new() { RssType.Vndb };
            RatingOrder = new() { RssType.Vndb, RssType.Bangumi };
            ImageUrlOrder = new() { RssType.Steam, RssType.Vndb, RssType.Ymgal, RssType.Hikarinagi, RssType.Bangumi };
            ReleaseDateOrder = new() { RssType.Vndb, RssType.Ymgal, RssType.Hikarinagi, RssType.Bangumi };
            CharactersOrder = new() { RssType.Vndb, RssType.Ymgal, RssType.Hikarinagi, RssType.Bangumi };
            CnNameOrder = new() { RssType.Vndb, RssType.Ymgal, RssType.Hikarinagi, RssType.Bangumi };
            DeveloperOrder = new() { RssType.Vndb, RssType.Steam, RssType.Ymgal, RssType.Hikarinagi, RssType.Bangumi };
            EngineOrder = new() { RssType.Vndb };
            TagsOrder = new() { RssType.Vndb, RssType.Steam, RssType.Hikarinagi, RssType.Bangumi };
            StaffOrder = new() { RssType.Vndb, RssType.Ymgal, RssType.Bangumi };
        }

        return this;
    }
}

public class MixedPhraserData : IGalInfoPhraserData
{
    public required MixedPhraserOrder Order { get; init; }
    public required MixedPhraserEnabled Enabled { get; init; }
    /// <summary>统一最长等待秒数；0 表示不限制。</summary>
    public int TimeoutSeconds { get; init; } = 30;
}

public class MixedPhraserEnabled
{
    public bool BangumiEnabled { get; set; } = false;
    public bool VndbEnabled { get; set; } = true;
    public bool YmgalEnabled { get; set; } = true;
    public bool SteamEnabled { get; set; } = true;
    public bool HikarinagiEnabled { get; set; } = true;

    // Information type scraping toggles
    public bool NameEnabled { get; set; } = true;
    public bool DescriptionEnabled { get; set; } = true;
    public bool DeveloperEnabled { get; set; } = true;
    public bool EngineEnabled { get; set; } = true;
    public bool TagsEnabled { get; set; } = true;
    public bool RatingEnabled { get; set; } = true;
    public bool ExpectedPlayTimeEnabled { get; set; } = true;
    public bool ReleaseDateEnabled { get; set; } = true;
    public bool CnNameEnabled { get; set; } = true;
    public bool ImageUrlEnabled { get; set; } = true;
    public bool CharactersEnabled { get; set; } = true;
}
