using LinkTracker.Scrapper.Application.Abstractions.Execution;
using LinkTracker.Scrapper.Extensions;
using LinkTracker.Shared.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace LinkTracker.Scrapper.Presenters.Controllers;

[ApiController]
[Route("/links")]
public class LinksController : ControllerBase
{
    private readonly ILinkService _linkService;

    public LinksController(ILinkService linkService)
    {
        _linkService = linkService;
    }

    [HttpGet]
    public async Task<ActionResult<ListLinksResponse>> GetLinks(
        [FromHeader(Name = "Tg-Chat-Id")] long chatId,
        CancellationToken ct)
    {
        var result = await _linkService.GetLinksAsync(chatId, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : result.Error.ToResponse();
    }

    [HttpPost]
    public async Task<ActionResult<LinkResponse>> AddLink(
        [FromHeader(Name = "Tg-Chat-Id")] long chatId,
        [FromBody] AddLinkRequest request,
        CancellationToken ct)
    {
        var result = await _linkService.AddLinkAsync(chatId, request, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : result.Error.ToResponse();
    }

    [HttpDelete]
    public async Task<ActionResult<LinkResponse>> RemoveLink(
        [FromHeader(Name = "Tg-Chat-Id")] long chatId,
        [FromBody] RemoveLinkRequest request,
        CancellationToken ct)
    {
        var result = await _linkService.RemoveLinkAsync(chatId, request, ct);

        return result.IsSuccess
            ? Ok(result.Value)
            : result.Error.ToResponse();
    }
}
