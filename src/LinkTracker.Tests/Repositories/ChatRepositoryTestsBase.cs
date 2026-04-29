using LinkTracker.Scrapper.Application.Abstractions.Repositories;
using LinkTracker.Tests.Infrastructure;

namespace LinkTracker.Tests.Repositories;

public abstract class ChatRepositoryTestsBase : DatabaseTestBase
{
    protected ChatRepositoryTestsBase(PostgresFixture fixture) : base(fixture)
    {
    }

    protected abstract IChatRepository CreateRepository();

    [Fact]
    public async Task RegisterAsync_NewChat_ReturnsSuccess()
    {
        var repo = CreateRepository();
        var result = await repo.RegisterAsync(100);
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task RegisterAsync_DuplicateChat_ReturnsConflict()
    {
        var repo = CreateRepository();
        await repo.RegisterAsync(200);
        var result = await repo.RegisterAsync(200);
        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task ExistsAsync_RegisteredChat_ReturnsTrue()
    {
        var repo = CreateRepository();
        await repo.RegisterAsync(300);
        var exists = await repo.ExistsAsync(300);
        Assert.True(exists);
    }

    [Fact]
    public async Task ExistsAsync_UnregisteredChat_ReturnsFalse()
    {
        var repo = CreateRepository();
        var exists = await repo.ExistsAsync(999);
        Assert.False(exists);
    }

    [Fact]
    public async Task DeleteAsync_ExistingChat_ReturnsSuccess()
    {
        var repo = CreateRepository();
        await repo.RegisterAsync(400);
        var result = await repo.DeleteAsync(400);
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task DeleteAsync_NonexistentChat_ReturnsNotFound()
    {
        var repo = CreateRepository();
        var result = await repo.DeleteAsync(888);
        Assert.True(result.IsFailure);
    }

    [Fact]
    public async Task GetAllChatIdsAsync_ReturnsAllRegistered()
    {
        var repo = CreateRepository();
        await repo.RegisterAsync(500);
        await repo.RegisterAsync(501);
        var ids = await repo.GetAllChatIdsAsync();
        Assert.Contains(500, ids);
        Assert.Contains(501, ids);
    }
}
