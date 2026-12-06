using Refit;

namespace GalgameManager.Helpers.API.Market;

/// <summary>
/// PotatoVN 插件市场、门户身份与社区互动统一 Refit API（站点根地址为 <see cref="PluginMarketApi.OfficialBaseUrl"/>）。<br/>
/// 市场接口（<c>/api/v1/market/*</c>）只读公开；社区写接口、个人互动及 <c>/api/auth/me</c> 需在 Authorization 头携带官方 PotatoVN 账号 Bearer JWT。
/// </summary>
public interface IPluginMarketApi
{
    #region Market (/api/v1/market)

    /// <param name="page">页码，从1开始，超出总页数时返回空列表</param>
    /// <param name="pageSize">每页条数，1-100</param>
    /// <param name="sort">downloads（默认）/ likes / updated / created / name</param>
    /// <param name="order">asc / desc</param>
    /// <param name="q">关键词，在名称、简述、开发者里做包含匹配</param>
    /// <param name="types">类别位掩码，返回含有其中任一类别的插件；要全部类别就传null，传0会得到空列表</param>
    /// <param name="guids">逗号分隔的插件ID，最多100个</param>
    /// <param name="include">逗号分隔：description（带详细描述）、versions（带全部版本）</param>
    /// <param name="developer">开发者精准筛选，大小写不敏感</param>
    [Get("/api/v1/market/plugins")]
    Task<MarketPluginPage> GetPluginsAsync(int page = 1, int pageSize = 100, string? sort = null,
        string? order = null, string? q = null, int? types = null, string? guids = null, string? include = null,
        string? developer = null);

    /// 插件详情，总是带详细描述与全部版本
    [Get("/api/v1/market/plugins/{guid}")]
    Task<MarketPlugin> GetPluginAsync(Guid guid);

    #endregion

    #region Portal Auth (/api/auth)

    /// 获取当前 Bearer JWT 对应的插件门户用户信息（含角色与邮箱绑定状态）
    [Get("/api/auth/me")]
    Task<IApiResponse<CommunityAuthMeDto>> GetMeAsync(
        [Header("Authorization")] string? authorization = null,
        CancellationToken ct = default);

    #endregion

    #region Community (/api/community)

    /// 获取当前用户的点赞列表、收藏列表与社区邮件通知偏好
    [Get("/api/community/my-interactions")]
    Task<IApiResponse<CommunityMyInteractionsDto>> GetMyInteractionsAsync(
        [Header("Authorization")] string? authorization = null,
        CancellationToken ct = default);

    /// 获取单个插件的社区互动摘要（点赞数、收藏数、讨论数及当前用户互动状态）
    [Get("/api/community/plugins/{guid}/summary")]
    Task<IApiResponse<CommunityPluginSummaryDto>> GetPluginSummaryAsync(
        Guid guid,
        [Header("Authorization")] string? authorization = null,
        CancellationToken ct = default);

    /// 切换指定插件的点赞状态
    [Post("/api/community/plugins/{guid}/like")]
    Task<IApiResponse<CommunityLikeResponseDto>> ToggleLikeAsync(
        Guid guid,
        [Header("Authorization")] string? authorization = null,
        CancellationToken ct = default);

    /// 切换指定插件的收藏状态
    [Post("/api/community/plugins/{guid}/bookmark")]
    Task<IApiResponse<CommunityBookmarkResponseDto>> ToggleBookmarkAsync(
        Guid guid,
        [Header("Authorization")] string? authorization = null,
        CancellationToken ct = default);

    /// 上传反馈/回复截图附件（multipart/form-data，字段名为 file，单张 ≤ 5 MiB）
    [Multipart]
    [Post("/api/community/plugins/{guid}/attachments")]
    Task<IApiResponse<CommunityAttachmentUploadResponseDto>> UploadAttachmentAsync(
        Guid guid,
        [AliasAs("file")] ByteArrayPart file,
        [Header("Authorization")] string? authorization = null,
        CancellationToken ct = default);

    /// 分页获取指定插件的讨论帖列表
    [Get("/api/community/plugins/{guid}/topics")]
    Task<IApiResponse<CommunityTopicPageDto>> GetTopicsAsync(
        Guid guid,
        [Query] string? category = null,
        [Query] string? status = null,
        [AliasAs("q")] [Query] string? query = null,
        [Query] int page = 1,
        [Query] int pageSize = 20,
        [Header("Authorization")] string? authorization = null,
        CancellationToken ct = default);

    /// 在指定插件下发布新的讨论/反馈帖
    [Post("/api/community/plugins/{guid}/topics")]
    Task<IApiResponse<CommunityTopicResponseDto>> CreateTopicAsync(
        Guid guid,
        [Body] CommunityCreateTopicRequest request,
        [Header("Authorization")] string? authorization = null,
        CancellationToken ct = default);

    /// 获取单篇讨论帖详情及全部未删除楼层回复
    [Get("/api/community/topics/{topicId}")]
    Task<IApiResponse<CommunityTopicDetailDto>> GetTopicDetailAsync(
        string topicId,
        [Header("Authorization")] string? authorization = null,
        CancellationToken ct = default);

    /// 更新讨论帖内容、分类、版本、状态、置顶或锁定属性
    [Patch("/api/community/topics/{topicId}")]
    Task<IApiResponse<CommunityTopicResponseDto>> UpdateTopicAsync(
        string topicId,
        [Body] CommunityUpdateTopicRequest request,
        [Header("Authorization")] string? authorization = null,
        CancellationToken ct = default);

    /// 软删除讨论帖
    [Delete("/api/community/topics/{topicId}")]
    Task<IApiResponse> DeleteTopicAsync(
        string topicId,
        [Header("Authorization")] string? authorization = null,
        CancellationToken ct = default);

    /// 向指定讨论帖发表回复
    [Post("/api/community/topics/{topicId}/replies")]
    Task<IApiResponse<CommunityReplyResponseDto>> CreateReplyAsync(
        string topicId,
        [Body] CommunityCreateReplyRequest request,
        [Header("Authorization")] string? authorization = null,
        CancellationToken ct = default);

    /// 编辑指定楼层回复正文
    [Patch("/api/community/replies/{replyId}")]
    Task<IApiResponse<CommunityReplyResponseDto>> UpdateReplyAsync(
        string replyId,
        [Body] CommunityUpdateReplyRequest request,
        [Header("Authorization")] string? authorization = null,
        CancellationToken ct = default);

    /// 软删除指定楼层回复
    [Delete("/api/community/replies/{replyId}")]
    Task<IApiResponse> DeleteReplyAsync(
        string replyId,
        [Header("Authorization")] string? authorization = null,
        CancellationToken ct = default);

    /// 切换指定讨论帖的邮件通知静音状态
    [Post("/api/community/topics/{topicId}/mute")]
    Task<IApiResponse<CommunityMuteResponseDto>> ToggleTopicMuteAsync(
        string topicId,
        [Header("Authorization")] string? authorization = null,
        CancellationToken ct = default);

    /// 获取当前用户的全局社区邮件通知开关
    [Get("/api/community/notification-settings")]
    Task<IApiResponse<CommunityNotificationSettingsDto>> GetNotificationSettingsAsync(
        [Header("Authorization")] string? authorization = null,
        CancellationToken ct = default);

    /// 更新当前用户的全局社区邮件通知开关
    [Put("/api/community/notification-settings")]
    Task<IApiResponse<CommunityNotificationSettingsDto>> SetNotificationSettingsAsync(
        [Body] CommunityNotificationSettingsDto request,
        [Header("Authorization")] string? authorization = null,
        CancellationToken ct = default);

    #endregion
}
