using System.Net;
using System.Text;
using GalgameManager.Contracts.Services;
using GalgameManager.Enums;
using GalgameManager.Helpers.API.Market;
using GalgameManager.Models;
using GalgameManager.Services;
using Moq;

namespace GalgameManager.Test.Services;

[TestFixture]
public class PluginCommunityServiceTest : ServiceTestBase
{
    private Mock<IPvnService> _pvnService = null!;

    [SetUp]
    public void SetUp()
    {
        _pvnService = new Mock<IPvnService>();
    }

    private async Task SetOfficialAccountAsync(string token)
    {
        await Settings.SaveSettingAsync(KeyValues.PvnServerType, PvnServerType.OfficialServer);
        await Settings.SaveSettingAsync(KeyValues.PvnAccount, new PvnAccount
        {
            Id = 42,
            Token = token,
            UserName = "tester",
            UserDisplayName = "Tester",
            ExpireTimestamp = DateTimeOffset.UtcNow.AddDays(30).ToUnixTimeSeconds(),
            LoginMethod = PvnAccount.LoginMethodEnum.Default,
            TotalSpace = 100,
            UsedSpace = 0,
        });
    }

    private PluginCommunityService CreateService(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler)
    {
        return new PluginCommunityService(Settings, _pvnService.Object, new StubHttpMessageHandler(handler));
    }

    [Test]
    public void ResolveUrl_HandlesRelativeAbsoluteAndRejectsUnsafeSchemes()
    {
        PluginCommunityService svc = CreateService(_ => Task.FromResult(Json(HttpStatusCode.OK, "{}")));

        Assert.Multiple(() =>
        {
            Assert.That(svc.ResolveUrl("/api/users/u1/avatar?v=abc"),
                Is.EqualTo("https://plugin.potatovn.net/api/users/u1/avatar?v=abc"));
            Assert.That(svc.ResolveUrl("/api/community/attachments/att1"),
                Is.EqualTo("https://plugin.potatovn.net/api/community/attachments/att1"));
            Assert.That(svc.ResolveUrl("https://cdn.example.com/a.png"),
                Is.EqualTo("https://cdn.example.com/a.png"));
            Assert.That(svc.ResolveUrl("javascript:alert(1)"), Is.Null);
            Assert.That(svc.ResolveUrl("//evil.example.com/x"), Is.Null);
            Assert.That(svc.ResolveUrl(""), Is.Null);
        });
    }

    [Test]
    public async Task GetAuthStatus_DetectsLoggedOutOfficialAndCustomServer()
    {
        PluginCommunityService svc = CreateService(_ => Task.FromResult(Json(HttpStatusCode.OK, "{}")));

        Assert.That(await svc.GetAuthStatusAsync(), Is.EqualTo(PluginCommunityAuthStatus.NotLoggedIn));

        await SetOfficialAccountAsync("tok-1");
        Assert.That(await svc.GetAuthStatusAsync(), Is.EqualTo(PluginCommunityAuthStatus.OfficialLoggedIn));

        await Settings.SaveSettingAsync(KeyValues.PvnServerType, PvnServerType.CustomServer);
        Assert.That(await svc.GetAuthStatusAsync(), Is.EqualTo(PluginCommunityAuthStatus.CustomServerUnsupported));
    }

    [Test]
    public async Task CustomServer_NeverSendsBearerToken_AndBlocksMutations()
    {
        await SetOfficialAccountAsync("custom-secret-token");
        await Settings.SaveSettingAsync(KeyValues.PvnServerType, PvnServerType.CustomServer);

        string? capturedAuth = null;
        Uri? requestedUri = null;
        PluginCommunityService svc = CreateService(req =>
        {
            capturedAuth = req.Headers.Authorization?.ToString();
            requestedUri = req.RequestUri;
            return Task.FromResult(Json(HttpStatusCode.OK,
                """{"pluginGuid":"a4cca4e3-c297-42af-a3eb-4d7a46aa3dbf","likesCount":3,"bookmarksCount":1,"topicsCount":2,"openTopicsCount":1,"liked":false,"bookmarked":false}"""));
        });

        Guid guid = Guid.Parse("a4cca4e3-c297-42af-a3eb-4d7a46aa3dbf");
        CommunityPluginSummaryDto summary = await svc.GetPluginSummaryAsync(guid);

        Assert.Multiple(() =>
        {
            Assert.That(requestedUri?.ToString(),
                Is.EqualTo("https://plugin.potatovn.net/api/community/plugins/a4cca4e3-c297-42af-a3eb-4d7a46aa3dbf/summary"));
            Assert.That(capturedAuth, Is.Null, "自定义服务器 token 绝不能发往官方插件市场");
            Assert.That(summary.LikesCount, Is.EqualTo(3));
        });

        PluginCommunityApiException? ex = Assert.ThrowsAsync<PluginCommunityApiException>(
            () => svc.ToggleLikeAsync(guid));
        Assert.That(ex!.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task ToggleLike_RefreshesTokenOnceOn401_AndRaisesChangeEvent()
    {
        await SetOfficialAccountAsync("expired-token");
        _pvnService.Setup(x => x.RefreshTokenAsync()).ReturnsAsync(new PvnAccount
        {
            Id = 42,
            Token = "fresh-token",
            UserName = "tester",
            UserDisplayName = "Tester",
            ExpireTimestamp = DateTimeOffset.UtcNow.AddDays(30).ToUnixTimeSeconds(),
            LoginMethod = PvnAccount.LoginMethodEnum.Default,
            TotalSpace = 100,
            UsedSpace = 0,
        });

        List<string?> seenTokens = [];
        PluginCommunityService svc = CreateService(req =>
        {
            seenTokens.Add(req.Headers.Authorization?.Parameter);
            if (req.Headers.Authorization?.Parameter == "expired-token")
                return Task.FromResult(Json(HttpStatusCode.Unauthorized, """{"error":"Unauthorized"}"""));
            return Task.FromResult(Json(HttpStatusCode.OK, """{"liked":true,"likesCount":11}"""));
        });

        PluginCommunityChangedEventArgs? changed = null;
        svc.PluginCommunityChanged += (_, args) => changed = args;

        Guid guid = Guid.NewGuid();
        CommunityLikeResponseDto res = await svc.ToggleLikeAsync(guid);

        Assert.Multiple(() =>
        {
            Assert.That(seenTokens, Is.EqualTo(new[] { "expired-token", "fresh-token" }));
            Assert.That(res.Liked, Is.True);
            Assert.That(res.LikesCount, Is.EqualTo(11));
            Assert.That(changed, Is.Not.Null);
            Assert.That(changed!.PluginGuid, Is.EqualTo(guid));
            Assert.That(changed.IsLiked, Is.True);
            Assert.That(changed.LikesCount, Is.EqualTo(11));
        });
        _pvnService.Verify(x => x.RefreshTokenAsync(), Times.Once);
    }

    [Test]
    public async Task UploadAttachment_RejectsOversizedBeforeNetwork_AndRetriesMultipartOn401()
    {
        await SetOfficialAccountAsync("old-tok");
        _pvnService.Setup(x => x.RefreshTokenAsync()).ReturnsAsync(new PvnAccount
        {
            Id = 42,
            Token = "new-tok",
            UserName = "tester",
            UserDisplayName = "Tester",
            ExpireTimestamp = DateTimeOffset.UtcNow.AddDays(30).ToUnixTimeSeconds(),
            LoginMethod = PvnAccount.LoginMethodEnum.Default,
            TotalSpace = 100,
            UsedSpace = 0,
        });

        var calls = 0;
        PluginCommunityService svc = CreateService(async req =>
        {
            calls++;
            var bodyBytes = await req.Content!.ReadAsByteArrayAsync();
            Assert.That(bodyBytes.Length, Is.GreaterThan(0), "重试时 multipart 请求体应仍完整可读");
            if (calls == 1)
                return Json(HttpStatusCode.Unauthorized, """{"error":"Unauthorized"}""");
            return Json(HttpStatusCode.Created,
                """{"attachment":{"id":"att-1","filename":"shot.png","contentType":"image/png","size":16,"url":"/api/community/attachments/att-1"}}""");
        });

        Guid guid = Guid.NewGuid();
        PluginCommunityApiException? tooBig = Assert.ThrowsAsync<PluginCommunityApiException>(() =>
            svc.UploadAttachmentAsync(guid, new byte[PluginCommunityService.MaxAttachmentBytes + 1], "big.png", "image/png"));
        Assert.That(tooBig!.StatusCode, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge));
        Assert.That(calls, Is.EqualTo(0));

        CommunityAttachmentDto uploaded = await svc.UploadAttachmentAsync(guid, [1, 2, 3, 4], "shot.png", "image/png");
        Assert.Multiple(() =>
        {
            Assert.That(calls, Is.EqualTo(2));
            Assert.That(uploaded.Id, Is.EqualTo("att-1"));
            Assert.That(uploaded.Url, Is.EqualTo("https://plugin.potatovn.net/api/community/attachments/att-1"));
        });
    }

    [Test]
    public async Task GetTopicDetail_NormalizesRelativeAvatarAndAttachmentUrls()
    {
        PluginCommunityService svc = CreateService(_ => Task.FromResult(Json(HttpStatusCode.OK, """
            {
              "topic": {
                "id": "t-1",
                "pluginGuid": "a4cca4e3-c297-42af-a3eb-4d7a46aa3dbf",
                "category": "bug",
                "title": "Crash on startup",
                "body": "Steps...",
                "status": "open",
                "author": { "id": "u1", "username": "Alice", "avatar": "/api/users/u1/avatar?v=123", "isPluginAuthor": false },
                "attachments": [{ "id": "a1", "filename": "s.png", "contentType": "image/png", "size": 100, "url": "/api/community/attachments/a1" }],
                "permissions": { "canEdit": true, "canChangeStatus": true, "canPin": false, "canLock": false, "canDelete": true, "canReply": true }
              },
              "replies": [{
                "id": "r-1",
                "topicId": "t-1",
                "body": "Fixed",
                "author": { "id": "u2", "username": "Dev", "avatar": "/api/users/u2/avatar?v=456", "isPluginAuthor": true },
                "attachments": [{ "id": "a2", "filename": "fix.png", "contentType": "image/png", "size": 200, "url": "/api/community/attachments/a2" }],
                "permissions": { "canEdit": false, "canDelete": false }
              }],
              "viewerMuted": true,
              "viewerEmailNotifyCommunity": false
            }
            """)));

        CommunityTopicDetailDto detail = await svc.GetTopicDetailAsync("t-1");

        Assert.Multiple(() =>
        {
            Assert.That(detail.Topic.Author.Avatar, Is.EqualTo("https://plugin.potatovn.net/api/users/u1/avatar?v=123"));
            Assert.That(detail.Topic.Attachments[0].Url, Is.EqualTo("https://plugin.potatovn.net/api/community/attachments/a1"));
            Assert.That(detail.Replies[0].Author.Avatar, Is.EqualTo("https://plugin.potatovn.net/api/users/u2/avatar?v=456"));
            Assert.That(detail.Replies[0].Attachments[0].Url, Is.EqualTo("https://plugin.potatovn.net/api/community/attachments/a2"));
            Assert.That(detail.ViewerMuted, Is.True);
            Assert.That(detail.ViewerEmailNotifyCommunity, Is.False);
        });
    }

    [Test]
    public async Task GetCurrentUser_CallsPortalAuthMeAtOriginAndNormalizesAvatar()
    {
        await SetOfficialAccountAsync("tok-me");
        Uri? requestedUri = null;
        string? authHeader = null;
        PluginCommunityService svc = CreateService(req =>
        {
            requestedUri = req.RequestUri;
            authHeader = req.Headers.Authorization?.ToString();
            return Task.FromResult(Json(HttpStatusCode.OK,
                """{"id":"u-1","username":"Alice","email":"a@potatovn.net","email_verified":true,"needs_email_binding":false,"account_manage_url":"https://account.potatovn.net/account","avatar":"/api/users/u-1/avatar?v=xyz","role":"user"}"""));
        });

        CommunityAuthMeDto? me = await svc.GetCurrentUserAsync();

        Assert.Multiple(() =>
        {
            Assert.That(requestedUri?.ToString(), Is.EqualTo("https://plugin.potatovn.net/api/auth/me"));
            Assert.That(authHeader, Is.EqualTo("Bearer tok-me"));
            Assert.That(me, Is.Not.Null);
            Assert.That(me!.Avatar, Is.EqualTo("https://plugin.potatovn.net/api/users/u-1/avatar?v=xyz"));
        });
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json) => new(status)
    {
        Content = new StringContent(json, Encoding.UTF8, "application/json"),
    };

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> handler)
        : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            HttpResponseMessage response = await handler(request);
            response.RequestMessage ??= request;
            return response;
        }
    }
}
