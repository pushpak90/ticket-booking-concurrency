using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SeatHold.Application.Common;
using SeatHold.Application.Shows;

namespace SeatHold.Api.Controllers;

[ApiController]
[Route("api/v1/admin/shows")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminShowsController(IShowService showService) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(CreateShowResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<CreateShowResponse>> Create(
        [FromBody] CreateShowRequest request,
        CancellationToken cancellationToken)
    {
        var response = await showService.CreateAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }
}
