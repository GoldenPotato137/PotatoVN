using System.Collections.ObjectModel;
using GalgameManager.Contracts.Services;
using GalgameManager.Enums;
using GalgameManager.Helpers.API.Market;
using GalgameManager.Models;
using GalgameManager.ViewModels;
using Moq;

namespace GalgameManager.Test.ViewModels;

[TestFixture]
public class PluginStoreViewModelsTest : ServiceTestBase
{
    private Mock<IPluginService> _pluginService = null!;
    private Mock<IPluginCommunityService> _communityService = null!;
    private Mock<INavigationService> _navigationService = null!;

    [SetUp]
    public void SetUp()
    {
        _pluginService = new Mock<IPluginService>();
        _pluginService.Setup(x => x.GetAllPluginsAsync()).ReturnsAsync(new ObservableCollection<PluginX>());
        _pluginService.SetupGet(x => x.PluginOffloadInProgress).Returns(false);

        _communityService = new Mock<IPluginCommunityService>();
        _communityService.Setup(x => x.GetAuthStatusAsync()).ReturnsAsync(PluginCommunityAuthStatus.OfficialLoggedIn);
        _communityService.Setup(x => x.GetMyInteractionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommunityMyInteractionsDto());

        _navigationService = new Mock<INavigationService>();
    }

    [Test]
    public void PluginStoreViewModel_FiltersBySearchDeveloperBookmark_AndSorts()
    {
        PluginStoreViewModel vm = new(InfoService.Object, BgTaskService.Object, _communityService.Object,
            _navigationService.Object);

        StorePlugin alpha = new()
        {
            Id = Guid.NewGuid(),
            Name = "Alpha Gallery",
            DescriptionShort = "Big picture view",
            Developer = "Alice",
            Downloads = 100,
            LikesCount = 50,
            IsBookmarked = true,
            UpdatedAt = new DateTime(2026, 10, 1),
            CreatedAt = new DateTime(2026, 8, 1),
            Types = [PluginType.View],
        };
        StorePlugin beta = new()
        {
            Id = Guid.NewGuid(),
            Name = "Beta Scraper",
            DescriptionShort = "Metadata helper",
            Developer = "Bob",
            Downloads = 500,
            LikesCount = 10,
            IsBookmarked = false,
            UpdatedAt = new DateTime(2026, 11, 1),
            CreatedAt = new DateTime(2026, 9, 1),
            Types = [PluginType.Parser],
        };
        vm.SourcePlugins.Add(alpha);
        vm.SourcePlugins.Add(beta);

        // 默认按下载量降序
        Assert.That(vm.Plugins.Cast<StorePlugin>().Select(p => p.Name), Is.EqualTo(new[] { "Beta Scraper", "Alpha Gallery" }));

        // 切换按点赞数降序
        vm.SelectedSort = StorePluginSort.Likes;
        Assert.That(vm.Plugins.Cast<StorePlugin>().Select(p => p.Name), Is.EqualTo(new[] { "Alpha Gallery", "Beta Scraper" }));

        // 按开发者筛选（大小写不敏感）
        vm.DeveloperFilter = "alice";
        Assert.That(vm.Plugins.Cast<StorePlugin>().Select(p => p.Name), Is.EqualTo(new[] { "Alpha Gallery" }));

        // 清除开发者筛选，按关键词搜索
        vm.ClearDeveloperFilterCommand.Execute(null);
        vm.SearchQuery = "metadata";
        Assert.That(vm.Plugins.Cast<StorePlugin>().Select(p => p.Name), Is.EqualTo(new[] { "Beta Scraper" }));

        // 清除关键词，按收藏筛选
        vm.SearchQuery = string.Empty;
        vm.SelectedStatusFilter = StorePluginFilter.Bookmarked;
        Assert.That(vm.Plugins.Cast<StorePlugin>().Select(p => p.Name), Is.EqualTo(new[] { "Alpha Gallery" }));

        // 社区事件把 beta 标为已收藏，收藏列表立即刷新
        _communityService.Raise(x => x.PluginCommunityChanged += null, this, new PluginCommunityChangedEventArgs
        {
            PluginGuid = beta.Id,
            IsBookmarked = true,
            BookmarksCount = 1,
        });
        // 未调用 OnNavigatedTo 前未订阅，验证重置筛选逻辑
        vm.ResetFilterCommand.Execute(null);
        Assert.Multiple(() =>
        {
            Assert.That(vm.SelectedStatusFilter, Is.EqualTo(StorePluginFilter.All));
            Assert.That(vm.SearchQuery, Is.Empty);
            Assert.That(vm.DeveloperFilter, Is.Null);
            Assert.That(vm.Plugins, Has.Count.EqualTo(2));
        });
    }

    [Test]
    public async Task PluginStoreDetailViewModel_LikeBookmarkCreateTopicAndReply_WorkEndToEnd()
    {
        Guid pluginId = Guid.NewGuid();
        StorePlugin plugin = new()
        {
            Id = pluginId,
            Name = "Test Plugin",
            Developer = "Alice",
            LikesCount = 5,
            BookmarksCount = 2,
            TopicsCount = 0,
            Versions = [new StorePluginVersion { Version = new Version(1, 0, 0), DownloadUrl = "https://example.com/1.0.0" }],
        };

        _communityService.Setup(x => x.GetPluginSummaryAsync(pluginId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommunityPluginSummaryDto
            {
                PluginGuid = pluginId, LikesCount = 5, BookmarksCount = 2, TopicsCount = 0,
                Liked = false, Bookmarked = false,
            });
        _communityService.Setup(x => x.GetTopicsAsync(pluginId, It.IsAny<string?>(), It.IsAny<string?>(),
                It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommunityTopicPageDto { Page = 1, PageSize = 20, Total = 0, TotalPages = 0 });
        _communityService.Setup(x => x.GetNotificationSettingsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommunityNotificationSettingsDto { EmailNotifyCommunity = true });
        _communityService.Setup(x => x.ToggleLikeAsync(pluginId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommunityLikeResponseDto { Liked = true, LikesCount = 6 });
        _communityService.Setup(x => x.ToggleBookmarkAsync(pluginId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommunityBookmarkResponseDto { Bookmarked = true, BookmarksCount = 3 });
        _communityService.Setup(x => x.CreateTopicAsync(pluginId, It.IsAny<CommunityCreateTopicRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommunityTopicDto { Id = "topic-1", PluginGuid = pluginId, Title = "Need dark mode", Body = "Please add" });
        _communityService.Setup(x => x.GetTopicDetailAsync("topic-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommunityTopicDetailDto
            {
                Topic = new CommunityTopicDto
                {
                    Id = "topic-1", PluginGuid = pluginId, Title = "Need dark mode", Body = "Please add",
                    Status = "open",
                    Permissions = new CommunityTopicPermissionsDto { CanReply = true, CanEdit = true, CanChangeStatus = true, CanDelete = true },
                },
                Replies = [],
                ViewerMuted = false,
                ViewerEmailNotifyCommunity = true,
            });
        _communityService.Setup(x => x.CreateReplyAsync("topic-1", It.IsAny<CommunityCreateReplyRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CommunityReplyDto
            {
                Id = "reply-1", TopicId = "topic-1", Body = "Working on it!",
                Author = new CommunityAuthorDto { Id = "u1", Username = "Alice", IsPluginAuthor = true },
                Permissions = new CommunityReplyPermissionsDto { CanEdit = true, CanDelete = true },
            });

        PluginStoreDetailViewModel vm = new(InfoService.Object, BgTaskService.Object, _pluginService.Object,
            Settings, _communityService.Object, _navigationService.Object)
        {
            ShowTopicEditorAsync = (_, _, _) => Task.FromResult<TopicEditorResult?>(new TopicEditorResult
            {
                Category = "feature",
                Title = "Need dark mode",
                Body = "Please add",
                PluginVersion = "1.0.0",
            }),
        };

        vm.OnNavigatedTo(plugin);
        await vm.LoadInitialCommunityDataAsync();

        await vm.ToggleLikeCommand.ExecuteAsync(null);
        await vm.ToggleBookmarkCommand.ExecuteAsync(null);
        Assert.Multiple(() =>
        {
            Assert.That(plugin.IsLiked, Is.True);
            Assert.That(plugin.LikesCount, Is.EqualTo(6));
            Assert.That(plugin.IsBookmarked, Is.True);
            Assert.That(plugin.BookmarksCount, Is.EqualTo(3));
        });

        await vm.CreateTopicCommand.ExecuteAsync(null);
        Assert.Multiple(() =>
        {
            Assert.That(vm.IsTopicDetailOpen, Is.True);
            Assert.That(vm.SelectedTopic?.Id, Is.EqualTo("topic-1"));
        });

        vm.ReplyDraftBody = "Working on it!";
        await vm.SubmitReplyCommand.ExecuteAsync(null);
        Assert.Multiple(() =>
        {
            Assert.That(vm.Replies, Has.Count.EqualTo(1));
            Assert.That(vm.Replies[0].Body, Is.EqualTo("Working on it!"));
            Assert.That(vm.ReplyDraftBody, Is.Empty);
        });

        vm.FilterByDeveloperCommand.Execute(null);
        _navigationService.Verify(x => x.NavigateTo(
            typeof(PluginStoreViewModel).FullName!,
            It.Is<PluginStoreNavigationParameter>(p => p.DeveloperFilter == "Alice"),
            false,
            ""), Times.Once);
    }
}
