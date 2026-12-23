using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SeatHold.Application.Auth;
using SeatHold.Application.Bookings;
using SeatHold.Application.Holds;
using SeatHold.Application.Shows;
using SeatHold.Application.Venues;
using SeatHold.Infrastructure.Holds;
using SeatHold.Infrastructure.Identity;
using SeatHold.Infrastructure.Persistence;
using SeatHold.Infrastructure.Persistence.Repositories;

namespace SeatHold.Infrastructure;

/// <summary>
/// Dependency injection registration for infrastructure services.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDbContext<SeatHoldDbContext>((sp, options) =>
        {
            var config = sp.GetRequiredService<IConfiguration>();
            var sqlConnectionString = config.GetConnectionString("SqlServer");
            if (string.IsNullOrWhiteSpace(sqlConnectionString))
            {
                throw new InvalidOperationException("ConnectionStrings:SqlServer must be configured.");
            }

            options.UseSqlServer(sqlConnectionString);
        });

        services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<SeatHoldDbContext>();

        services.AddOptions<JwtOptions>()
            .Configure<IConfiguration>((opts, config) =>
                config.GetSection(JwtOptions.SectionName).Bind(opts));

        services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((jwtBearerOptions, jwtOptsAccessor) =>
            {
                var jwtOptions = jwtOptsAccessor.Value;
                if (string.IsNullOrWhiteSpace(jwtOptions.Key) || jwtOptions.Key.Length < 32)
                {
                    throw new InvalidOperationException("Jwt:Key must be configured with at least 32 characters.");
                }

                jwtBearerOptions.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidAudience = jwtOptions.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key)),
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });

        services.AddAuthorization();

        services.AddScoped(sp =>
            sp.GetRequiredService<IConfiguration>()
                .GetSection(BookingOptions.SectionName)
                .Get<BookingOptions>()
            ?? new BookingOptions());

        services.AddSingleton<IRedisConnectionAccessor, RedisConnectionAccessor>();
        services.AddScoped<IHoldStore>(sp =>
        {
            var redis = sp.GetRequiredService<IRedisConnectionAccessor>().Connection;
            return redis is not null
                ? new RedisHoldStore(redis, sp.GetRequiredService<TimeProvider>())
                : ActivatorUtilities.CreateInstance<SqlServerHoldStore>(sp);
        });

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IVenueRepository, VenueRepository>();
        services.AddScoped<IShowRepository, ShowRepository>();
        services.AddScoped<IShowSeatRepository, ShowSeatRepository>();
        services.AddScoped<IBookingRepository, BookingRepository>();

        return services;
    }
}
