using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SeatHold.Application.Common.Models;
using SeatHold.Application.Shows;

namespace SeatHold.Api.Controllers;

[ApiController]
[Route("api/v1/shows")]
public sealed class ShowsController(IShowService showService) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PagedResponse<ShowListItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PagedResponse<ShowListItemDto>>> GetShows(
        [FromQuery] int pageNumber = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var response = await showService.GetPagedAsync(pageNumber, pageSize, cancellationToken);
        return Ok(response);
    }
}
