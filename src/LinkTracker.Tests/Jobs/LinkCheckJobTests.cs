using LinkTracker.Scrapper.Application.Abstractions.Execution;
using LinkTracker.Scrapper.Application.Models;
using LinkTracker.Scrapper.BackgroundJobs;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Quartz;

namespace LinkTracker.Tests.Jobs;

public class LinkCheckJobTests
{
    private readonly ILinkCheckExecutionStrategy _executionStrategy = Substitute.For<ILinkCheckExecutionStrategy>();
    private readonly IJobExecutionContext _jobContext = Substitute.For<IJobExecutionContext>();

    public LinkCheckJobTests()
    {
        _jobContext.CancellationToken.Returns(CancellationToken.None);
    }

    [Fact]
    public async Task Execute_CallsExecutionStrategy()
    {
        var logger = NullLogger<LinkCheckJob>.Instance;
        var sut = CreateSut(logger);

        _executionStrategy.ExecuteAsync(Arg.Any<CancellationToken>())
            .Returns(new LinkCheckExecutionSummary(2, 1, 0, 0));

        await sut.Execute(_jobContext);

        await _executionStrategy.Received(1).ExecuteAsync(_jobContext.CancellationToken);
    }

    private LinkCheckJob CreateSut(ILogger<LinkCheckJob> logger)
    {
        return new LinkCheckJob(_executionStrategy, logger);
    }
}
