using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SeatHold.Application.Common;
using SeatHold.Application.Common.Exceptions;
using SeatHold.Application.Holds;

namespace SeatHold.Api.Controllers;

[ApiController]
[Route("api/v1/shows/{showId:guid}/holds")]
[Authorize(Roles = Roles.Customer)]
public sealed class HoldsController(IHoldService holdService) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(HoldSeatsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<HoldSeatsResponse>> Hold(
        [FromRoute] Guid showId,
        [FromBody] HoldSeatsRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        var response = await holdService.HoldAsync(showId, userId, request, cancellationToken);
        return Ok(response);
    }

    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Release(
        [FromRoute] Guid showId,
        [FromBody] ReleaseHoldsRequest request,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        await holdService.ReleaseAsync(showId, userId, request, cancellationToken);
        return NoContent();
    }

    private string GetUserId()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);

        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new UnauthorizedException("User identity claim is missing from token.");
        }

        return userId;
    }
}
