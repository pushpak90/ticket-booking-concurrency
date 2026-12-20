using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SeatHold.Application.Common.Models;
using SeatHold.Application.Holds;
using SeatHold.Application.Shows;

namespace SeatHold.Api.Controllers;

[ApiController]
[Route("api/v1/shows")]
public sealed class ShowsController(
    IShowService showService,
    IHoldService holdService) : ControllerBase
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

    [HttpGet("{showId:guid}/seats")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(SeatMapResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SeatMapResponse>> GetSeats(
        [FromRoute] Guid showId,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);

        var response = await holdService.GetSeatMapAsync(showId, currentUserId, cancellationToken);
        return Ok(response);
    }
}
