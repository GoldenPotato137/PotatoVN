using GalgameManager.Helpers.API.Market;

namespace GalgameManager.Contracts.Services;

/// <summary>
/// 当前客户端账号针对插件社区接口的鉴权可用状态
/// </summary>
public enum PluginCommunityAuthStatus
{
    /// 未登录 PotatoVN 账号（仅可只读浏览公开插件社区内容）
    NotLoggedIn,

    /// 已登录官方 PotatoVN 账号（可复用 Bearer JWT 执行点赞、收藏、发帖与回复等写操作）
    OfficialLoggedIn,

    /// 当前配置为自定义同步服务器（为避免凭据泄露与用户 ID 冲突，不向官方插件市场发送 Token）
    CustomServerUnsupported,
}

/// <summary>
/// 插件社区互动状态变更事件参数，用于在详情页与商店列表页之间实时同步计数与个人状态
/// </summary>
public class PluginCommunityChangedEventArgs : EventArgs
{
    /// 发生变更的插件 GUID
    public required Guid PluginGuid { get; init; }

    /// 更新后的总点赞数；为 null 表示本次事件未变更该字段
    public int? LikesCount { get; init; }

    /// 更新后的总收藏数；为 null 表示本次事件未变更该字段
    public int? BookmarksCount { get; init; }

    /// 更新后的未删除讨论帖总数；为 null 表示本次事件未变更该字段
    public int? TopicsCount { get; init; }

    /// 更新后的待处理（open）讨论帖数；为 null 表示本次事件未变更该字段
    public int? OpenTopicsCount { get; init; }

    /// 当前用户最新点赞状态；为 null 表示本次事件未变更该字段
    public bool? IsLiked { get; init; }

    /// 当前用户最新收藏状态；为 null 表示本次事件未变更该字段
    public bool? IsBookmarked { get; init; }
}

/// <summary>
/// 插件市场社区互动服务，封装基于官方 PotatoVN 账号 Bearer JWT 的鉴权、401 自动刷新重试及社区全链路操作
/// </summary>
public interface IPluginCommunityService
{
    /// <summary>
    /// 当任意插件的社区摘要、点赞或收藏状态更新时触发
    /// </summary>
    event EventHandler<PluginCommunityChangedEventArgs>? PluginCommunityChanged;

    /// <summary>
    /// 查询当前客户端是否具备调用社区写接口的官方账号登录态
    /// </summary>
    /// <returns>当前鉴权状态（未登录 / 官方账号已登录 / 自定义服务器不支持）</returns>
    Task<PluginCommunityAuthStatus> GetAuthStatusAsync();

    /// <summary>
    /// 将服务端返回的相对路径（如用户头像、截图附件）解析为完整的 http(s) 绝对 URL；
    /// 空值、协议相对路径（//）或非 http(s) 协议一律返回 null
    /// </summary>
    /// <param name="relativeOrAbsoluteUrl">相对路径或绝对 URL</param>
    /// <returns>安全的绝对 http(s) URL，非法或为空时返回 null</returns>
    string? ResolveUrl(string? relativeOrAbsoluteUrl);

    /// <summary>
    /// 获取当前官方 PotatoVN 账号在插件门户中的社区身份信息（含角色与邮箱绑定状态）
    /// </summary>
    /// <param name="ct">取消令牌</param>
    /// <returns>门户用户信息；未登录官方账号或凭据无效时返回 null</returns>
    Task<CommunityAuthMeDto?> GetCurrentUserAsync(CancellationToken ct = default);

    /// <summary>
    /// 批量获取当前用户的已点赞插件 GUID、已收藏插件 GUID 及全局社区邮件通知偏好；
    /// 未登录官方账号时直接返回空列表与默认偏好，不发起网络请求
    /// </summary>
    /// <param name="ct">取消令牌</param>
    /// <returns>当前用户的社区互动集合</returns>
    Task<CommunityMyInteractionsDto> GetMyInteractionsAsync(CancellationToken ct = default);

    /// <summary>
    /// 获取指定插件的社区摘要（点赞数、收藏数、讨论数及当前用户互动状态），并广播 <see cref="PluginCommunityChanged"/> 事件
    /// </summary>
    /// <param name="pluginGuid">插件 GUID</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>插件社区摘要</returns>
    Task<CommunityPluginSummaryDto> GetPluginSummaryAsync(Guid pluginGuid, CancellationToken ct = default);

    /// <summary>
    /// 切换当前用户对指定插件的点赞状态，并广播 <see cref="PluginCommunityChanged"/> 事件（需登录官方账号）
    /// </summary>
    /// <param name="pluginGuid">插件 GUID</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>切换后的点赞状态与最新总点赞数</returns>
    Task<CommunityLikeResponseDto> ToggleLikeAsync(Guid pluginGuid, CancellationToken ct = default);

    /// <summary>
    /// 切换当前用户对指定插件的收藏状态，并广播 <see cref="PluginCommunityChanged"/> 事件（需登录官方账号）
    /// </summary>
    /// <param name="pluginGuid">插件 GUID</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>切换后的收藏状态与最新总收藏数</returns>
    Task<CommunityBookmarkResponseDto> ToggleBookmarkAsync(Guid pluginGuid, CancellationToken ct = default);

    /// <summary>
    /// 为指定插件的反馈或回复上传单张截图附件（支持 PNG/JPEG/WebP/GIF，上限 5 MiB，需登录官方账号）
    /// </summary>
    /// <param name="pluginGuid">插件 GUID</param>
    /// <param name="fileBytes">图片原始字节数据</param>
    /// <param name="fileName">原始文件名</param>
    /// <param name="contentType">图片 MIME 类型</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>上传成功后的附件信息（URL 已规范化为绝对地址）</returns>
    Task<CommunityAttachmentDto> UploadAttachmentAsync(Guid pluginGuid, byte[] fileBytes, string fileName,
        string contentType, CancellationToken ct = default);

    /// <summary>
    /// 分页查询指定插件的反馈与讨论帖列表
    /// </summary>
    /// <param name="pluginGuid">插件 GUID</param>
    /// <param name="category">分类筛选（all / bug / feature / question）</param>
    /// <param name="status">状态筛选（all / open / resolved / closed）</param>
    /// <param name="query">标题或正文关键词</param>
    /// <param name="page">页码（从 1 开始）</param>
    /// <param name="pageSize">每页条数（1–50）</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>分页结果、各状态计数与帖子列表</returns>
    Task<CommunityTopicPageDto> GetTopicsAsync(Guid pluginGuid, string? category = null, string? status = null,
        string? query = null, int page = 1, int pageSize = 20, CancellationToken ct = default);

    /// <summary>
    /// 在指定插件下发布新的反馈/讨论帖（需登录官方账号）
    /// </summary>
    /// <param name="pluginGuid">插件 GUID</param>
    /// <param name="request">发帖请求体（分类、标题、正文、可选版本号与已上传附件 ID 列表）</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>服务端创建并返回的讨论帖</returns>
    Task<CommunityTopicDto> CreateTopicAsync(Guid pluginGuid, CommunityCreateTopicRequest request,
        CancellationToken ct = default);

    /// <summary>
    /// 获取单篇讨论帖的完整详情、附件及按时间正序排列的全部回复
    /// </summary>
    /// <param name="topicId">讨论帖 ID</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>讨论帖详情、回复列表与当前用户的通知静音状态</returns>
    Task<CommunityTopicDetailDto> GetTopicDetailAsync(string topicId, CancellationToken ct = default);

    /// <summary>
    /// 部分更新讨论帖信息（编辑内容、变更状态、置顶或锁定，权限由服务端按角色校验，需登录官方账号）
    /// </summary>
    /// <param name="topicId">讨论帖 ID</param>
    /// <param name="request">待更新字段集合（未提供的字段保持不变）</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>更新后的讨论帖</returns>
    Task<CommunityTopicDto> UpdateTopicAsync(string topicId, CommunityUpdateTopicRequest request,
        CancellationToken ct = default);

    /// <summary>
    /// 软删除指定讨论帖（仅发帖人、插件作者或管理员可操作，需登录官方账号）
    /// </summary>
    /// <param name="topicId">讨论帖 ID</param>
    /// <param name="ct">取消令牌</param>
    Task DeleteTopicAsync(string topicId, CancellationToken ct = default);

    /// <summary>
    /// 向指定讨论帖发表楼层回复（需登录官方账号）
    /// </summary>
    /// <param name="topicId">讨论帖 ID</param>
    /// <param name="request">回复正文及可选已上传附件 ID 列表</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>创建后的楼层回复</returns>
    Task<CommunityReplyDto> CreateReplyAsync(string topicId, CommunityCreateReplyRequest request,
        CancellationToken ct = default);

    /// <summary>
    /// 编辑指定楼层回复的正文内容（仅回复作者或管理员可操作，需登录官方账号）
    /// </summary>
    /// <param name="replyId">回复 ID</param>
    /// <param name="body">新的回复正文（1–10000 字）</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>更新后的楼层回复</returns>
    Task<CommunityReplyDto> UpdateReplyAsync(string replyId, string body, CancellationToken ct = default);

    /// <summary>
    /// 软删除指定楼层回复（仅回复作者、插件作者或管理员可操作，需登录官方账号）
    /// </summary>
    /// <param name="replyId">回复 ID</param>
    /// <param name="ct">取消令牌</param>
    Task DeleteReplyAsync(string replyId, CancellationToken ct = default);

    /// <summary>
    /// 切换当前用户对指定讨论帖的邮件通知静音状态（需登录官方账号）
    /// </summary>
    /// <param name="topicId">讨论帖 ID</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>切换后的静音状态</returns>
    Task<CommunityMuteResponseDto> ToggleTopicMuteAsync(string topicId, CancellationToken ct = default);

    /// <summary>
    /// 获取当前用户的全局社区邮件通知开关（需登录官方账号）
    /// </summary>
    /// <param name="ct">取消令牌</param>
    /// <returns>当前邮件通知设置</returns>
    Task<CommunityNotificationSettingsDto> GetNotificationSettingsAsync(CancellationToken ct = default);

    /// <summary>
    /// 更新当前用户的全局社区邮件通知开关（需登录官方账号）
    /// </summary>
    /// <param name="emailNotifyCommunity">是否接收插件反馈与讨论回复的邮件通知</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>保存后的邮件通知设置</returns>
    Task<CommunityNotificationSettingsDto> SetNotificationSettingsAsync(bool emailNotifyCommunity,
        CancellationToken ct = default);
}
