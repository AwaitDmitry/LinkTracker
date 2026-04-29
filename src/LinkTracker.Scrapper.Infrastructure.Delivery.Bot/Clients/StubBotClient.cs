using CSharpFunctionalExtensions;
using LinkTracker.Shared.Contracts;
using LinkTracker.Shared.Errors;
using Microsoft.Extensions.Logging;

namespace LinkTracker.Scrapper.Infrastructure.Delivery.Bot.Clients;

public class StubBotClient : IBotClient
{
    private readonly ILogger<StubBotClient> _logger;

    public StubBotClient(ILogger<StubBotClient> logger)
    {
        _logger = logger;
    }

    public Task<UnitResult<Failure>> SendUpdateAsync(LinkUpdate update, CancellationToken ct = default)
    {
        _logger.LogInformation("[Stub] SendUpdateAsync: Id={Id}, Url={Url}, ChatIds={ChatIds}",
            update.Id, update.Url, string.Join(", ", update.TgChatIds));

        return Task.FromResult(UnitResult.Success<Failure>());
    }
}
