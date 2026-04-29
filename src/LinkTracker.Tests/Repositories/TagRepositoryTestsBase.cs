using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Tests.Infrastructure;

namespace LinkTracker.Tests.Repositories;

public abstract class TagRepositoryTestsBase : DatabaseTestBase
{
    protected TagRepositoryTestsBase(PostgresFixture fixture) : base(fixture)
    {
    }

    protected abstract IChatRepository CreateChatRepo();
    protected abstract ILinkRepository CreateLinkRepo();
    protected abstract ITagRepository CreateTagRepo();

    private const long ChatId = 50;

    private async Task<long> SetupLinkAsync()
    {
        var chatRepo = CreateChatRepo();
        var linkRepo = CreateLinkRepo();
        await chatRepo.RegisterAsync(ChatId);
        var result = await linkRepo.AddAsync(ChatId, new Uri("https://github.com/test/tag-test"), []);
        return result.Value.Id;
    }

    [Fact]
    public async Task AddAsync_NewTag_ReturnsSuccess()
    {
        var linkId = await SetupLinkAsync();
        var repo = CreateTagRepo();

        var result = await repo.AddAsync(linkId, ChatId, "new-tag");

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task AddAsync_DuplicateTag_ReturnsConflict()
    {
        var linkId = await SetupLinkAsync();
        var repo = CreateTagRepo();

        await repo.AddAsync(linkId, ChatId, "dup-tag");
        var result = await repo.AddAsync(linkId, ChatId, "dup-tag");

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task GetByLinkIdAsync_ReturnsTagsForLink()
    {
        var linkId = await SetupLinkAsync();
        var repo = CreateTagRepo();

        await repo.AddAsync(linkId, ChatId, "alpha");
        await repo.AddAsync(linkId, ChatId, "beta");

        var tags = await repo.GetByLinkIdAsync(linkId, ChatId);

        Assert.Equal(2, tags.Count);
        Assert.Contains("alpha", tags);
        Assert.Contains("beta", tags);
    }

    [Fact]
    public async Task RemoveAsync_ExistingTag_ReturnsSuccess()
    {
        var linkId = await SetupLinkAsync();
        var repo = CreateTagRepo();

        await repo.AddAsync(linkId, ChatId, "remove-me");
        var result = await repo.RemoveAsync(linkId, ChatId, "remove-me");

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task RemoveAsync_NonexistentTag_ReturnsNotFound()
    {
        var linkId = await SetupLinkAsync();
        var repo = CreateTagRepo();

        var result = await repo.RemoveAsync(linkId, ChatId, "no-exist");

        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsAllTags()
    {
        var linkId = await SetupLinkAsync();
        var repo = CreateTagRepo();

        await repo.AddAsync(linkId, ChatId, "global1");
        await repo.AddAsync(linkId, ChatId, "global2");

        var tags = await repo.GetAllAsync();

        Assert.Contains("global1", tags);
        Assert.Contains("global2", tags);
    }
}
