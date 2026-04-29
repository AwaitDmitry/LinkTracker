using LinkTracker.Bot.Extensions;
using LinkTracker.Bot.Services;
using LinkTracker.Shared.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace LinkTracker.Bot.Controllers;

[ApiController]
[Route("/updates")]
public class UpdatesController : ControllerBase
{
    private readonly IBotUpdateService _botUpdateService;

    public UpdatesController(IBotUpdateService botUpdateService)
    {
        _botUpdateService = botUpdateService;
    }

    [HttpPost]
    public async Task<ActionResult> Update(
        [FromBody] LinkUpdate update,
        CancellationToken ct)
    {
        var result = await _botUpdateService.ProcessUpdateAsync(update, ct);

        return result.IsSuccess
            ? Ok()
            : result.Error.ToResponse();
    }
}
