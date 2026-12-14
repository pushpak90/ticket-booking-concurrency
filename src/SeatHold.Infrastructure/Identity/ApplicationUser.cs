using Microsoft.AspNetCore.Identity;

namespace SeatHold.Infrastructure.Identity;

/// <summary>
/// ASP.NET Core Identity user entity for SeatHold.
/// </summary>
public sealed class ApplicationUser : IdentityUser
{
    public string DisplayName { get; set; } = string.Empty;
}
