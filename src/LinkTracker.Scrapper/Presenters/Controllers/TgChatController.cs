using LinkTracker.Scrapper.Application.Abstractions.Execution;
using LinkTracker.Scrapper.Extensions;
using Microsoft.AspNetCore.Mvc;

namespace LinkTracker.Scrapper.Presenters.Controllers;

[ApiController]
[Route("/tg-chat")]
public class TgChatController : ControllerBase
{
    private readonly ILinkService _linkService;

    public TgChatController(ILinkService linkService)
    {
        _linkService = linkService;
    }

    [HttpPost("{id:long}")]
    public async Task<ActionResult> Register(long id, CancellationToken ct)
    {
        var result = await _linkService.RegisterChatAsync(id, ct);

        return result.IsSuccess
            ? Ok()
            : result.Error.ToResponse();
    }

    [HttpDelete("{id:long}")]
    public async Task<ActionResult> Delete(long id, CancellationToken ct)
    {
        var result = await _linkService.DeleteChatAsync(id, ct);

        return result.IsSuccess
            ? Ok()
            : result.Error.ToResponse();
    }
}
