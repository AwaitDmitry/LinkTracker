using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Tests.Infrastructure;

namespace LinkTracker.Tests.Repositories;

public abstract class LinkRepositoryTestsBase : DatabaseTestBase
{
    protected LinkRepositoryTestsBase(PostgresFixture fixture) : base(fixture)
    {
    }

    protected abstract IChatRepository CreateChatRepo();
    protected abstract ILinkRepository CreateLinkRepo();
    protected abstract ITagRepository CreateTagRepo();

    protected virtual void ClearCache()
    {
    }

    private async Task<IReadOnlyList<long>> ResolveTagIds(params string[] names)
    {
        return await CreateTagRepo().ResolveTagIdsAsync(names.ToList());
    }

    [Fact]
    public async Task AddAsync_NewLink_ReturnsTrackedLink()
    {
        var chatRepo = CreateChatRepo();
        var linkRepo = CreateLinkRepo();
        await chatRepo.RegisterAsync(1);

        var tagIds = await ResolveTagIds("tag1");
        var result = await linkRepo.AddAsync(1, new Uri("https://github.com/test/repo"), tagIds);

        Assert.True(result.IsSuccess);
        Assert.Equal("https://github.com/test/repo", result.Value.Url.ToString());
        Assert.Contains("tag1", result.Value.Tags);
    }

    [Fact]
    public async Task AddAsync_DuplicateLink_ReturnsConflict()
    {
        var chatRepo = CreateChatRepo();
        var linkRepo = CreateLinkRepo();
        await chatRepo.RegisterAsync(2);

        await linkRepo.AddAsync(2, new Uri("https://github.com/test/dup"), []);
        var result = await linkRepo.AddAsync(2, new Uri("https://github.com/test/dup"), []);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task RemoveAsync_ExistingLink_ReturnsRemovedLink()
    {
        var chatRepo = CreateChatRepo();
        var linkRepo = CreateLinkRepo();
        await chatRepo.RegisterAsync(3);

        await linkRepo.AddAsync(3, new Uri("https://github.com/test/remove"), []);
        var result = await linkRepo.RemoveAsync(3, new Uri("https://github.com/test/remove"));

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task RemoveAsync_NonexistentLink_ReturnsNotFound()
    {
        var chatRepo = CreateChatRepo();
        var linkRepo = CreateLinkRepo();
        await chatRepo.RegisterAsync(4);

        var result = await linkRepo.RemoveAsync(4, new Uri("https://github.com/test/noexist"));

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsLinksForChat()
    {
        var chatRepo = CreateChatRepo();
        var linkRepo = CreateLinkRepo();
        await chatRepo.RegisterAsync(5);

        var tagIdsA = await ResolveTagIds("a");
        var tagIdsB = await ResolveTagIds("b");
        await linkRepo.AddAsync(5, new Uri("https://github.com/test/link1"), tagIdsA);
        await linkRepo.AddAsync(5, new Uri("https://github.com/test/link2"), tagIdsB);

        var result = await linkRepo.GetAllAsync(5);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Count);
    }

    [Fact]
    public async Task GetAllAsync_WithPagination_ReturnsCorrectPage()
    {
        var chatRepo = CreateChatRepo();
        var linkRepo = CreateLinkRepo();
        await chatRepo.RegisterAsync(6);

        await linkRepo.AddAsync(6, new Uri("https://github.com/test/p1"), []);
        await linkRepo.AddAsync(6, new Uri("https://github.com/test/p2"), []);
        await linkRepo.AddAsync(6, new Uri("https://github.com/test/p3"), []);

        var result = await linkRepo.GetAllAsync(6, 1, 1);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
    }

    [Fact]
    public async Task GetLinksToCheckAsync_ReturnsLinksWithChatIds()
    {
        var chatRepo = CreateChatRepo();
        var linkRepo = CreateLinkRepo();
        await chatRepo.RegisterAsync(7);

        await linkRepo.AddAsync(7, new Uri("https://github.com/test/check1"), []);

        var result = await linkRepo.GetLinksToCheckAsync(100);

        Assert.NotEmpty(result);
        Assert.Contains(result, r => r.ChatIds.Contains(7));
    }

    [Fact]
    public async Task UpdateLastCheckedAsync_UpdatesTimestamps()
    {
        var chatRepo = CreateChatRepo();
        var linkRepo = CreateLinkRepo();
        await chatRepo.RegisterAsync(8);

        var addResult = await linkRepo.AddAsync(8, new Uri("https://github.com/test/upd"), []);
        Assert.True(addResult.IsSuccess);

        var updatedAt = DateTime.UtcNow;
        await linkRepo.UpdateLastCheckedAsync(addResult.Value.Id, updatedAt);

        ClearCache();

        var result = await linkRepo.GetAllAsync(8);
        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value[0].LastUpdatedAt);
    }

    [Fact]
    public async Task RemoveAllByChatAsync_RemovesAllLinksForChat()
    {
        var chatRepo = CreateChatRepo();
        var linkRepo = CreateLinkRepo();
        await chatRepo.RegisterAsync(9);

        await linkRepo.AddAsync(9, new Uri("https://github.com/test/all1"), []);
        await linkRepo.AddAsync(9, new Uri("https://github.com/test/all2"), []);
        await linkRepo.RemoveAllByChatAsync(9);

        ClearCache();

        var result = await linkRepo.GetAllAsync(9);
        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task AddAsync_WithTags_StoresTags()
    {
        var chatRepo = CreateChatRepo();
        var linkRepo = CreateLinkRepo();
        await chatRepo.RegisterAsync(10);

        var tagIds = await ResolveTagIds("dev", "ci");
        var result = await linkRepo.AddAsync(10, new Uri("https://github.com/test/tags"), tagIds);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Tags.Count);
        Assert.Contains("dev", result.Value.Tags);
        Assert.Contains("ci", result.Value.Tags);
    }
}
