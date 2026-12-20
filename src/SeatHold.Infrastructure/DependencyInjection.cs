using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using SeatHold.Application.Auth;
using SeatHold.Application.Holds;
using SeatHold.Application.Shows;
using SeatHold.Application.Venues;
using SeatHold.Infrastructure.Holds;
using SeatHold.Infrastructure.Identity;
using SeatHold.Infrastructure.Persistence;
using SeatHold.Infrastructure.Persistence.Repositories;
using StackExchange.Redis;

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
        var sqlConnectionString = configuration.GetConnectionString("SqlServer");
        if (string.IsNullOrWhiteSpace(sqlConnectionString))
        {
            throw new InvalidOperationException("ConnectionStrings:SqlServer must be configured.");
        }

        services.AddDbContext<SeatHoldDbContext>(options =>
            options.UseSqlServer(sqlConnectionString));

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

        var jwtSection = configuration.GetSection(JwtOptions.SectionName);
        services.Configure<JwtOptions>(jwtSection);
        var jwtOptions = jwtSection.Get<JwtOptions>() ?? new JwtOptions();

        if (string.IsNullOrWhiteSpace(jwtOptions.Key) || jwtOptions.Key.Length < 32)
        {
            throw new InvalidOperationException("Jwt:Key must be configured with at least 32 characters.");
        }

        services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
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

        var bookingOptions = configuration.GetSection(BookingOptions.SectionName).Get<BookingOptions>()
            ?? new BookingOptions();
        services.AddSingleton(bookingOptions);

        var redisConnectionString = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redisConnectionString))
        {
            services.AddSingleton<IConnectionMultiplexer>(_ =>
                ConnectionMultiplexer.Connect(ParseRedisConfiguration(redisConnectionString)));
            services.AddScoped<IHoldStore, RedisHoldStore>();
        }
        else
        {
            services.AddScoped<IHoldStore, SqlServerHoldStore>();
        }

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IVenueRepository, VenueRepository>();
        services.AddScoped<IShowRepository, ShowRepository>();
        services.AddScoped<IShowSeatRepository, ShowSeatRepository>();

        return services;
    }

    private static ConfigurationOptions ParseRedisConfiguration(string connectionString)
    {
        var trimmed = connectionString.Trim();
        if ((trimmed.StartsWith("redis://", StringComparison.OrdinalIgnoreCase) ||
             trimmed.StartsWith("rediss://", StringComparison.OrdinalIgnoreCase)) &&
            Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
        {
            var isSsl = string.Equals(uri.Scheme, "rediss", StringComparison.OrdinalIgnoreCase);
            var port = uri.IsDefaultPort ? 6379 : uri.Port;

            var urlOptions = new ConfigurationOptions
            {
                EndPoints = { { uri.Host, port } },
                Ssl = isSsl,
                AbortOnConnectFail = false
            };

            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                var colonIndex = uri.UserInfo.IndexOf(':');
                if (colonIndex >= 0)
                {
                    var user = uri.UserInfo[..colonIndex];
                    var password = uri.UserInfo[(colonIndex + 1)..];
                    if (!string.IsNullOrEmpty(user))
                    {
                        urlOptions.User = Uri.UnescapeDataString(user);
                    }
                    if (!string.IsNullOrEmpty(password))
                    {
                        urlOptions.Password = Uri.UnescapeDataString(password);
                    }
                }
                else
                {
                    urlOptions.Password = Uri.UnescapeDataString(uri.UserInfo);
                }
            }

            var path = uri.AbsolutePath.Trim('/');
            if (int.TryParse(path, out var dbIndex) && dbIndex >= 0)
            {
                urlOptions.DefaultDatabase = dbIndex;
            }

            return urlOptions;
        }

        var options = ConfigurationOptions.Parse(trimmed);
        options.AbortOnConnectFail = false;
        return options;
    }
}
