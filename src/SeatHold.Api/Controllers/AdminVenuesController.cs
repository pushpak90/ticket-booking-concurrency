using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SeatHold.Application.Common;
using SeatHold.Application.Venues;

namespace SeatHold.Api.Controllers;

[ApiController]
[Route("api/v1/admin/venues")]
[Authorize(Roles = Roles.Admin)]
public sealed class AdminVenuesController(IVenueService venueService) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(CreateVenueResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<CreateVenueResponse>> Create(
        [FromBody] CreateVenueRequest request,
        CancellationToken cancellationToken)
    {
        var response = await venueService.CreateAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, response);
    }
}
