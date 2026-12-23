using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using SeatHold.Application.Common.Exceptions;

namespace SeatHold.Api.Controllers;

internal static class ClaimsPrincipalExtensions
{
    public static string? GetOptionalUserId(this ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? user.FindFirstValue(JwtRegisteredClaimNames.Sub);

    public static string GetRequiredUserId(this ClaimsPrincipal user)
    {
        var userId = user.GetOptionalUserId();
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new UnauthorizedException("User identity claim is missing from token.");
        }

        return userId;
    }
}
