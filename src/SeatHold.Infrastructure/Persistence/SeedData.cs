using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SeatHold.Application.Common;
using SeatHold.Infrastructure.Identity;

namespace SeatHold.Infrastructure.Persistence;

/// <summary>
/// Seeds required identity roles and optional Development demo accounts.
/// </summary>
public static class SeedData
{
    public static async Task InitializeAsync(
        IServiceProvider serviceProvider,
        bool isDevelopment,
        CancellationToken cancellationToken = default)
    {
        using var scope = serviceProvider.CreateScope();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
            .CreateLogger("SeatHold.SeedData");

        await EnsureRoleAsync(roleManager, Roles.Admin);
        await EnsureRoleAsync(roleManager, Roles.Customer);

        if (!isDevelopment)
        {
            return;
        }

        var adminEmail = configuration["Seed:AdminEmail"] ?? "admin@seathold.local";
        var adminPassword = configuration["Seed:AdminPassword"] ?? "Admin@12345";
        await EnsureUserAsync(userManager, adminEmail, adminPassword, "Seed Admin", Roles.Admin, logger);

        var customerEmail = configuration["Seed:CustomerEmail"] ?? "customer@seathold.local";
        var customerPassword = configuration["Seed:CustomerPassword"] ?? "Customer@12345";
        await EnsureUserAsync(userManager, customerEmail, customerPassword, "Seed Customer", Roles.Customer, logger);
    }

    private static async Task EnsureRoleAsync(RoleManager<IdentityRole> roleManager, string roleName)
    {
        if (!await roleManager.RoleExistsAsync(roleName))
        {
            var result = await roleManager.CreateAsync(new IdentityRole(roleName));
            if (!result.Succeeded)
            {
                var errors = string.Join("; ", result.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to create role '{roleName}': {errors}");
            }
        }
    }

    private static async Task EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string password,
        string displayName,
        string role,
        ILogger logger)
    {
        var existing = await userManager.FindByEmailAsync(email);
        if (existing is not null)
        {
            if (!await userManager.IsInRoleAsync(existing, role))
            {
                await userManager.AddToRoleAsync(existing, role);
            }
            return;
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            DisplayName = displayName,
            EmailConfirmed = true
        };

        var createResult = await userManager.CreateAsync(user, password);
        if (!createResult.Succeeded)
        {
            var errors = string.Join("; ", createResult.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to seed user '{email}': {errors}");
        }

        var roleResult = await userManager.AddToRoleAsync(user, role);
        if (!roleResult.Succeeded)
        {
            var errors = string.Join("; ", roleResult.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to assign role '{role}' to '{email}': {errors}");
        }

        logger.LogInformation("Seeded development {Role} account for {UserId}", role, user.Id);
    }
}
