using System.Net;
using GalgameManager.Contracts.Services;
using GalgameManager.Enums;
using GalgameManager.Helpers;
using GalgameManager.Helpers.API.Market;
using GalgameManager.Models;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using Refit;

namespace GalgameManager.Services;

public sealed class PluginCommunityService : IPluginCommunityService
{
    public const int MaxAttachmentBytes = 5 * 1024 * 1024;

    private readonly ILocalSettingsService _settingsService;
    private readonly IPvnService _pvnService;
    private readonly IPluginMarketApi _api;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    public event EventHandler<PluginCommunityChangedEventArgs>? PluginCommunityChanged;

    [ActivatorUtilitiesConstructor]
    public PluginCommunityService(
        ILocalSettingsService settingsService,
        IPvnService pvnService)
        : this(settingsService, pvnService, PluginMarketApi.GetApi())
    {
    }

    /// 供单元测试注入自定义 HttpMessageHandler
    public PluginCommunityService(
        ILocalSettingsService settingsService,
        IPvnService pvnService,
        HttpMessageHandler httpMessageHandler)
        : this(settingsService, pvnService,
            PluginMarketApi.GetApi(new HttpClient(httpMessageHandler, disposeHandler: false)))
    {
    }

    private PluginCommunityService(
        ILocalSettingsService settingsService,
        IPvnService pvnService,
        IPluginMarketApi api)
    {
        _settingsService = settingsService;
        _pvnService = pvnService;
        _api = api;
    }

    public async Task<PluginCommunityAuthStatus> GetAuthStatusAsync()
    {
        PvnServerType serverType = await _settingsService.ReadSettingAsync<PvnServerType>(KeyValues.PvnServerType);
        if (serverType != PvnServerType.OfficialServer)
            return PluginCommunityAuthStatus.CustomServerUnsupported;
        PvnAccount? account = await _settingsService.ReadSettingAsync<PvnAccount>(KeyValues.PvnAccount);
        return account is { Token.Length: > 0 }
            ? PluginCommunityAuthStatus.OfficialLoggedIn
            : PluginCommunityAuthStatus.NotLoggedIn;
    }

    public string? ResolveUrl(string? relativeOrAbsoluteUrl)
    {
        if (string.IsNullOrWhiteSpace(relativeOrAbsoluteUrl)) return null;
        var trimmed = relativeOrAbsoluteUrl.Trim();
        if (trimmed.StartsWith('/') && !trimmed.StartsWith("//", StringComparison.Ordinal))
            return new Uri(PluginMarketApi.BaseUri, trimmed).ToString();

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri) &&
            (uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
             uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)))
        {
            return uri.ToString();
        }

        return null;
    }

    public async Task<CommunityAuthMeDto?> GetCurrentUserAsync(CancellationToken ct = default)
    {
        if (await GetAuthStatusAsync() != PluginCommunityAuthStatus.OfficialLoggedIn)
            return null;
        try
        {
            CommunityAuthMeDto user = await ExecuteAsync(
                (auth, token) => _api.GetMeAsync(auth, token),
                requireAuth: true, ct: ct);
            user.Avatar = ResolveUrl(user.Avatar) ?? string.Empty;
            return user;
        }
        catch (PluginCommunityApiException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
        {
            return null;
        }
    }

    public async Task<CommunityMyInteractionsDto> GetMyInteractionsAsync(CancellationToken ct = default)
    {
        if (await GetAuthStatusAsync() != PluginCommunityAuthStatus.OfficialLoggedIn)
            return new CommunityMyInteractionsDto();

        return await ExecuteAsync(
            (auth, token) => _api.GetMyInteractionsAsync(auth, token),
            requireAuth: false, ct: ct);
    }

    public async Task<CommunityPluginSummaryDto> GetPluginSummaryAsync(Guid pluginGuid, CancellationToken ct = default)
    {
        CommunityPluginSummaryDto summary = await ExecuteAsync(
            (auth, token) => _api.GetPluginSummaryAsync(pluginGuid, auth, token),
            requireAuth: false, ct: ct);
        RaiseChanged(new PluginCommunityChangedEventArgs
        {
            PluginGuid = pluginGuid,
            LikesCount = summary.LikesCount,
            BookmarksCount = summary.BookmarksCount,
            TopicsCount = summary.TopicsCount,
            OpenTopicsCount = summary.OpenTopicsCount,
            IsLiked = summary.Liked,
            IsBookmarked = summary.Bookmarked,
        });
        return summary;
    }

    public async Task<CommunityLikeResponseDto> ToggleLikeAsync(Guid pluginGuid, CancellationToken ct = default)
    {
        CommunityLikeResponseDto result = await ExecuteAsync(
            (auth, token) => _api.ToggleLikeAsync(pluginGuid, auth, token),
            requireAuth: true, ct: ct);
        RaiseChanged(new PluginCommunityChangedEventArgs
        {
            PluginGuid = pluginGuid,
            LikesCount = result.LikesCount,
            IsLiked = result.Liked,
        });
        return result;
    }

    public async Task<CommunityBookmarkResponseDto> ToggleBookmarkAsync(Guid pluginGuid, CancellationToken ct = default)
    {
        CommunityBookmarkResponseDto result = await ExecuteAsync(
            (auth, token) => _api.ToggleBookmarkAsync(pluginGuid, auth, token),
            requireAuth: true, ct: ct);
        RaiseChanged(new PluginCommunityChangedEventArgs
        {
            PluginGuid = pluginGuid,
            BookmarksCount = result.BookmarksCount,
            IsBookmarked = result.Bookmarked,
        });
        return result;
    }

    public async Task<CommunityAttachmentDto> UploadAttachmentAsync(Guid pluginGuid, byte[] fileBytes, string fileName,
        string contentType, CancellationToken ct = default)
    {
        if (fileBytes.Length == 0)
            throw new ArgumentException("Attachment file cannot be empty.", nameof(fileBytes));
        if (fileBytes.Length > MaxAttachmentBytes)
            throw new PluginCommunityApiException(HttpStatusCode.RequestEntityTooLarge,
                "PluginCommunity_AttachmentTooLarge".GetLocalized());

        var safeFileName = string.IsNullOrWhiteSpace(fileName) ? "screenshot.png" : Path.GetFileName(fileName);
        var safeContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType;

        CommunityAttachmentUploadResponseDto res = await ExecuteAsync(
            (auth, token) => _api.UploadAttachmentAsync(
                pluginGuid,
                new ByteArrayPart(fileBytes, safeFileName, safeContentType),
                auth,
                token),
            requireAuth: true, ct: ct);

        NormalizeAttachment(res.Attachment);
        return res.Attachment;
    }

    public async Task<CommunityTopicPageDto> GetTopicsAsync(Guid pluginGuid, string? category = null,
        string? status = null, string? query = null, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        var effectiveCategory = !string.IsNullOrWhiteSpace(category) &&
                                !category.Equals("all", StringComparison.OrdinalIgnoreCase)
            ? category
            : null;
        var effectiveStatus = !string.IsNullOrWhiteSpace(status) &&
                              !status.Equals("all", StringComparison.OrdinalIgnoreCase)
            ? status
            : null;
        var effectiveQuery = string.IsNullOrWhiteSpace(query) ? null : query.Trim();

        CommunityTopicPageDto pageResult = await ExecuteAsync(
            (auth, token) => _api.GetTopicsAsync(
                pluginGuid,
                category: effectiveCategory,
                status: effectiveStatus,
                query: effectiveQuery,
                page: Math.Max(1, page),
                pageSize: Math.Clamp(pageSize, 1, 50),
                authorization: auth,
                ct: token),
            requireAuth: false, ct: ct);

        foreach (CommunityTopicDto item in pageResult.Items)
            NormalizeTopic(item);
        return pageResult;
    }

    public async Task<CommunityTopicDto> CreateTopicAsync(Guid pluginGuid, CommunityCreateTopicRequest request,
        CancellationToken ct = default)
    {
        CommunityTopicResponseDto res = await ExecuteAsync(
            (auth, token) => _api.CreateTopicAsync(pluginGuid, request, auth, token),
            requireAuth: true, ct: ct);
        NormalizeTopic(res.Topic);
        return res.Topic;
    }

    public async Task<CommunityTopicDetailDto> GetTopicDetailAsync(string topicId, CancellationToken ct = default)
    {
        CommunityTopicDetailDto detail = await ExecuteAsync(
            (auth, token) => _api.GetTopicDetailAsync(topicId, auth, token),
            requireAuth: false, ct: ct);
        NormalizeTopic(detail.Topic);
        foreach (CommunityReplyDto reply in detail.Replies)
            NormalizeReply(reply);
        return detail;
    }

    public async Task<CommunityTopicDto> UpdateTopicAsync(string topicId, CommunityUpdateTopicRequest request,
        CancellationToken ct = default)
    {
        CommunityTopicResponseDto res = await ExecuteAsync(
            (auth, token) => _api.UpdateTopicAsync(topicId, request, auth, token),
            requireAuth: true, ct: ct);
        NormalizeTopic(res.Topic);
        return res.Topic;
    }

    public Task DeleteTopicAsync(string topicId, CancellationToken ct = default)
    {
        return ExecuteNoContentAsync(
            (auth, token) => _api.DeleteTopicAsync(topicId, auth, token),
            requireAuth: true, ct: ct);
    }

    public async Task<CommunityReplyDto> CreateReplyAsync(string topicId, CommunityCreateReplyRequest request,
        CancellationToken ct = default)
    {
        CommunityReplyResponseDto res = await ExecuteAsync(
            (auth, token) => _api.CreateReplyAsync(topicId, request, auth, token),
            requireAuth: true, ct: ct);
        NormalizeReply(res.Reply);
        return res.Reply;
    }

    public async Task<CommunityReplyDto> UpdateReplyAsync(string replyId, string body, CancellationToken ct = default)
    {
        CommunityReplyResponseDto res = await ExecuteAsync(
            (auth, token) => _api.UpdateReplyAsync(replyId, new CommunityUpdateReplyRequest { Body = body },
                auth, token),
            requireAuth: true, ct: ct);
        NormalizeReply(res.Reply);
        return res.Reply;
    }

    public Task DeleteReplyAsync(string replyId, CancellationToken ct = default)
    {
        return ExecuteNoContentAsync(
            (auth, token) => _api.DeleteReplyAsync(replyId, auth, token),
            requireAuth: true, ct: ct);
    }

    public Task<CommunityMuteResponseDto> ToggleTopicMuteAsync(string topicId, CancellationToken ct = default)
    {
        return ExecuteAsync(
            (auth, token) => _api.ToggleTopicMuteAsync(topicId, auth, token),
            requireAuth: true, ct: ct);
    }

    public Task<CommunityNotificationSettingsDto> GetNotificationSettingsAsync(CancellationToken ct = default)
    {
        return ExecuteAsync(
            (auth, token) => _api.GetNotificationSettingsAsync(auth, token),
            requireAuth: true, ct: ct);
    }

    public Task<CommunityNotificationSettingsDto> SetNotificationSettingsAsync(bool emailNotifyCommunity,
        CancellationToken ct = default)
    {
        return ExecuteAsync(
            (auth, token) => _api.SetNotificationSettingsAsync(
                new CommunityNotificationSettingsDto { EmailNotifyCommunity = emailNotifyCommunity }, auth, token),
            requireAuth: true, ct: ct);
    }

    private async Task<T> ExecuteAsync<T>(
        Func<string?, CancellationToken, Task<IApiResponse<T>>> call,
        bool requireAuth,
        CancellationToken ct)
    {
        var token = await GetOfficialBearerTokenAsync(requireAuth);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var authHeader = string.IsNullOrEmpty(token) ? null : $"Bearer {token}";
            using IApiResponse<T> resp = await call(authHeader, ct);

            if (resp.StatusCode == HttpStatusCode.Unauthorized && attempt == 0 && !string.IsNullOrEmpty(token))
            {
                var refreshed = await TryRefreshOfficialTokenAsync(token);
                if (!string.IsNullOrEmpty(refreshed) && refreshed != token)
                {
                    token = refreshed;
                    continue;
                }
            }

            if (!resp.IsSuccessStatusCode)
                throw CreateApiException(resp);

            if (resp.Content is null)
                throw new PluginCommunityApiException(resp.StatusCode, "Empty response payload.");

            return resp.Content;
        }

        throw new PluginCommunityApiException(HttpStatusCode.Unauthorized,
            "PluginCommunity_LoginRequired".GetLocalized());
    }

    private async Task ExecuteNoContentAsync(
        Func<string?, CancellationToken, Task<IApiResponse>> call,
        bool requireAuth,
        CancellationToken ct)
    {
        var token = await GetOfficialBearerTokenAsync(requireAuth);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var authHeader = string.IsNullOrEmpty(token) ? null : $"Bearer {token}";
            using IApiResponse resp = await call(authHeader, ct);

            if (resp.StatusCode == HttpStatusCode.Unauthorized && attempt == 0 && !string.IsNullOrEmpty(token))
            {
                var refreshed = await TryRefreshOfficialTokenAsync(token);
                if (!string.IsNullOrEmpty(refreshed) && refreshed != token)
                {
                    token = refreshed;
                    continue;
                }
            }

            if (!resp.IsSuccessStatusCode)
                throw CreateApiException(resp);

            return;
        }

        throw new PluginCommunityApiException(HttpStatusCode.Unauthorized,
            "PluginCommunity_LoginRequired".GetLocalized());
    }

    private static PluginCommunityApiException CreateApiException(IApiResponse resp)
    {
        var msg = TryExtractErrorMessage(resp.Error?.Content) ?? $"HTTP {(int)resp.StatusCode}";
        return new PluginCommunityApiException(resp.StatusCode, msg);
    }

    private async Task<string?> GetOfficialBearerTokenAsync(bool requireAuth)
    {
        PvnServerType serverType = await _settingsService.ReadSettingAsync<PvnServerType>(KeyValues.PvnServerType);
        if (serverType != PvnServerType.OfficialServer)
        {
            if (requireAuth)
                throw new PluginCommunityApiException(HttpStatusCode.Unauthorized,
                    "PluginCommunity_CustomServerNotSupported".GetLocalized());
            return null;
        }

        PvnAccount? account = await _settingsService.ReadSettingAsync<PvnAccount>(KeyValues.PvnAccount);
        if (account is not { Token.Length: > 0 })
        {
            if (requireAuth)
                throw new PluginCommunityApiException(HttpStatusCode.Unauthorized,
                    "PluginCommunity_LoginRequired".GetLocalized());
            return null;
        }

        return account.Token;
    }

    private async Task<string?> TryRefreshOfficialTokenAsync(string staleToken)
    {
        await _refreshLock.WaitAsync();
        try
        {
            PvnAccount? current = await _settingsService.ReadSettingAsync<PvnAccount>(KeyValues.PvnAccount);
            if (current is { Token.Length: > 0 } && current.Token != staleToken)
                return current.Token;

            PvnAccount? refreshed = await _pvnService.RefreshTokenAsync();
            return refreshed?.Token;
        }
        catch
        {
            return null;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private static string? TryExtractErrorMessage(string? body)
    {
        if (string.IsNullOrWhiteSpace(body)) return null;
        try
        {
            CommunityErrorDto? err = JsonConvert.DeserializeObject<CommunityErrorDto>(body);
            if (!string.IsNullOrWhiteSpace(err?.Error)) return err.Error;
        }
        catch
        {
            // ignore non-JSON error body
        }
        return null;
    }

    private void NormalizeTopic(CommunityTopicDto topic)
    {
        if (topic.Author is not null)
            topic.Author.Avatar = ResolveUrl(topic.Author.Avatar) ?? string.Empty;
        foreach (CommunityAttachmentDto att in topic.Attachments)
            NormalizeAttachment(att);
    }

    private void NormalizeReply(CommunityReplyDto reply)
    {
        if (reply.Author is not null)
            reply.Author.Avatar = ResolveUrl(reply.Author.Avatar) ?? string.Empty;
        foreach (CommunityAttachmentDto att in reply.Attachments)
            NormalizeAttachment(att);
    }

    private void NormalizeAttachment(CommunityAttachmentDto attachment)
    {
        attachment.Url = ResolveUrl(attachment.Url) ?? string.Empty;
    }

    private void RaiseChanged(PluginCommunityChangedEventArgs args)
    {
        PluginCommunityChanged?.Invoke(this, args);
    }
}
