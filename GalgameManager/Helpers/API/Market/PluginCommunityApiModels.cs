using System.Net;
using Newtonsoft.Json;

namespace GalgameManager.Helpers.API.Market;

public class CommunityMyInteractionsDto
{
    [JsonProperty("likedGuids")] public List<Guid> LikedGuids { get; set; } = [];
    [JsonProperty("bookmarkedGuids")] public List<Guid> BookmarkedGuids { get; set; } = [];
    [JsonProperty("emailNotifyCommunity")] public bool EmailNotifyCommunity { get; set; } = true;
}

public class CommunityPluginSummaryDto
{
    [JsonProperty("pluginGuid")] public Guid PluginGuid { get; set; }
    [JsonProperty("ownerId")] public string OwnerId { get; set; } = string.Empty;
    [JsonProperty("likesCount")] public int LikesCount { get; set; }
    [JsonProperty("bookmarksCount")] public int BookmarksCount { get; set; }
    [JsonProperty("topicsCount")] public int TopicsCount { get; set; }
    [JsonProperty("openTopicsCount")] public int OpenTopicsCount { get; set; }
    [JsonProperty("liked")] public bool Liked { get; set; }
    [JsonProperty("bookmarked")] public bool Bookmarked { get; set; }
    [JsonProperty("isPluginAuthor")] public bool IsPluginAuthor { get; set; }
    [JsonProperty("isAdmin")] public bool IsAdmin { get; set; }
}

public class CommunityLikeResponseDto
{
    [JsonProperty("liked")] public bool Liked { get; set; }
    [JsonProperty("likesCount")] public int LikesCount { get; set; }
}

public class CommunityBookmarkResponseDto
{
    [JsonProperty("bookmarked")] public bool Bookmarked { get; set; }
    [JsonProperty("bookmarksCount")] public int BookmarksCount { get; set; }
}

public class CommunityMuteResponseDto
{
    [JsonProperty("muted")] public bool Muted { get; set; }
}

public class CommunityNotificationSettingsDto
{
    [JsonProperty("emailNotifyCommunity")] public bool EmailNotifyCommunity { get; set; } = true;
}

public class CommunityAttachmentDto
{
    [JsonProperty("id")] public string Id { get; set; } = string.Empty;
    [JsonProperty("filename")] public string Filename { get; set; } = string.Empty;
    [JsonProperty("contentType")] public string ContentType { get; set; } = string.Empty;
    [JsonProperty("size")] public long Size { get; set; }
    [JsonProperty("url")] public string Url { get; set; } = string.Empty;
    [JsonProperty("createdAt")] public DateTime? CreatedAt { get; set; }
}

public class CommunityAttachmentUploadResponseDto
{
    [JsonProperty("attachment")] public CommunityAttachmentDto Attachment { get; set; } = new();
}

public class CommunityAuthorDto
{
    [JsonProperty("id")] public string Id { get; set; } = string.Empty;
    [JsonProperty("username")] public string Username { get; set; } = string.Empty;
    [JsonProperty("avatar")] public string Avatar { get; set; } = string.Empty;
    [JsonProperty("role")] public string Role { get; set; } = "user";
    [JsonProperty("isPluginAuthor")] public bool IsPluginAuthor { get; set; }
}

public class CommunityTopicPermissionsDto
{
    [JsonProperty("canEdit")] public bool CanEdit { get; set; }
    [JsonProperty("canChangeStatus")] public bool CanChangeStatus { get; set; }
    [JsonProperty("canPin")] public bool CanPin { get; set; }
    [JsonProperty("canLock")] public bool CanLock { get; set; }
    [JsonProperty("canDelete")] public bool CanDelete { get; set; }
    [JsonProperty("canReply")] public bool CanReply { get; set; }
}

public class CommunityReplyPermissionsDto
{
    [JsonProperty("canEdit")] public bool CanEdit { get; set; }
    [JsonProperty("canDelete")] public bool CanDelete { get; set; }
}

public class CommunityTopicDto
{
    [JsonProperty("id")] public string Id { get; set; } = string.Empty;
    [JsonProperty("pluginGuid")] public Guid PluginGuid { get; set; }
    [JsonProperty("category")] public string Category { get; set; } = "bug";
    [JsonProperty("title")] public string Title { get; set; } = string.Empty;
    [JsonProperty("body")] public string Body { get; set; } = string.Empty;
    [JsonProperty("pluginVersion")] public string PluginVersion { get; set; } = string.Empty;
    [JsonProperty("status")] public string Status { get; set; } = "open";
    [JsonProperty("pinned")] public bool Pinned { get; set; }
    [JsonProperty("locked")] public bool Locked { get; set; }
    [JsonProperty("replyCount")] public int ReplyCount { get; set; }
    [JsonProperty("attachmentCount")] public int AttachmentCount { get; set; }
    [JsonProperty("author")] public CommunityAuthorDto Author { get; set; } = new();
    [JsonProperty("attachments")] public List<CommunityAttachmentDto> Attachments { get; set; } = [];
    [JsonProperty("permissions")] public CommunityTopicPermissionsDto Permissions { get; set; } = new();
    [JsonProperty("lastActivityAt")] public DateTime? LastActivityAt { get; set; }
    [JsonProperty("createdAt")] public DateTime? CreatedAt { get; set; }
    [JsonProperty("updatedAt")] public DateTime? UpdatedAt { get; set; }
}

public class CommunityTopicResponseDto
{
    [JsonProperty("topic")] public CommunityTopicDto Topic { get; set; } = new();
}

public class CommunityReplyDto
{
    [JsonProperty("id")] public string Id { get; set; } = string.Empty;
    [JsonProperty("topicId")] public string TopicId { get; set; } = string.Empty;
    [JsonProperty("body")] public string Body { get; set; } = string.Empty;
    [JsonProperty("author")] public CommunityAuthorDto Author { get; set; } = new();
    [JsonProperty("attachments")] public List<CommunityAttachmentDto> Attachments { get; set; } = [];
    [JsonProperty("permissions")] public CommunityReplyPermissionsDto Permissions { get; set; } = new();
    [JsonProperty("createdAt")] public DateTime? CreatedAt { get; set; }
    [JsonProperty("updatedAt")] public DateTime? UpdatedAt { get; set; }
}

public class CommunityReplyResponseDto
{
    [JsonProperty("reply")] public CommunityReplyDto Reply { get; set; } = new();
}

public class CommunityTopicCountsDto
{
    [JsonProperty("total")] public int Total { get; set; }
    [JsonProperty("open")] public int Open { get; set; }
    [JsonProperty("resolved")] public int Resolved { get; set; }
    [JsonProperty("closed")] public int Closed { get; set; }
}

public class CommunityTopicPageDto
{
    [JsonProperty("page")] public int Page { get; set; }
    [JsonProperty("pageSize")] public int PageSize { get; set; }
    [JsonProperty("total")] public int Total { get; set; }
    [JsonProperty("totalPages")] public int TotalPages { get; set; }
    [JsonProperty("counts")] public CommunityTopicCountsDto Counts { get; set; } = new();
    [JsonProperty("items")] public List<CommunityTopicDto> Items { get; set; } = [];
}

public class CommunityTopicDetailDto
{
    [JsonProperty("topic")] public CommunityTopicDto Topic { get; set; } = new();
    [JsonProperty("replies")] public List<CommunityReplyDto> Replies { get; set; } = [];
    [JsonProperty("viewerMuted")] public bool ViewerMuted { get; set; }
    [JsonProperty("viewerEmailNotifyCommunity")] public bool ViewerEmailNotifyCommunity { get; set; } = true;
}

public class CommunityCreateTopicRequest
{
    [JsonProperty("category")] public string Category { get; set; } = "bug";
    [JsonProperty("title")] public string Title { get; set; } = string.Empty;
    [JsonProperty("body")] public string Body { get; set; } = string.Empty;
    [JsonProperty("pluginVersion")] public string? PluginVersion { get; set; }
    [JsonProperty("attachmentIds")] public List<string>? AttachmentIds { get; set; }
}

public class CommunityUpdateTopicRequest
{
    [JsonProperty("title", NullValueHandling = NullValueHandling.Ignore)] public string? Title { get; set; }
    [JsonProperty("body", NullValueHandling = NullValueHandling.Ignore)] public string? Body { get; set; }
    [JsonProperty("category", NullValueHandling = NullValueHandling.Ignore)] public string? Category { get; set; }
    [JsonProperty("pluginVersion", NullValueHandling = NullValueHandling.Ignore)] public string? PluginVersion { get; set; }
    [JsonProperty("status", NullValueHandling = NullValueHandling.Ignore)] public string? Status { get; set; }
    [JsonProperty("pinned", NullValueHandling = NullValueHandling.Ignore)] public bool? Pinned { get; set; }
    [JsonProperty("locked", NullValueHandling = NullValueHandling.Ignore)] public bool? Locked { get; set; }
}

public class CommunityCreateReplyRequest
{
    [JsonProperty("body")] public string Body { get; set; } = string.Empty;
    [JsonProperty("attachmentIds")] public List<string>? AttachmentIds { get; set; }
}

public class CommunityUpdateReplyRequest
{
    [JsonProperty("body")] public string Body { get; set; } = string.Empty;
}

public class CommunityAuthMeDto
{
    [JsonProperty("id")] public string Id { get; set; } = string.Empty;
    [JsonProperty("username")] public string Username { get; set; } = string.Empty;
    [JsonProperty("email")] public string Email { get; set; } = string.Empty;
    [JsonProperty("email_verified")] public bool EmailVerified { get; set; }
    [JsonProperty("needs_email_binding")] public bool NeedsEmailBinding { get; set; }
    [JsonProperty("account_manage_url")] public string AccountManageUrl { get; set; } = string.Empty;
    [JsonProperty("avatar")] public string Avatar { get; set; } = string.Empty;
    [JsonProperty("role")] public string Role { get; set; } = "user";
}

public class CommunityErrorDto
{
    [JsonProperty("error")] public string? Error { get; set; }
}

public class PluginCommunityApiException(HttpStatusCode statusCode, string message) : Exception(message)
{
    public HttpStatusCode StatusCode { get; } = statusCode;
}
