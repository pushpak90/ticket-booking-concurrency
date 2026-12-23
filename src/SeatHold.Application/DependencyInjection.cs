using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using SeatHold.Application.Bookings;
using SeatHold.Application.Holds;
using SeatHold.Application.Shows;
using SeatHold.Application.Venues;

namespace SeatHold.Application;

/// <summary>
/// Registers Application services, validators, and shared time abstractions.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddValidatorsFromAssemblyContaining<CreateShowRequestValidator>();
        services.AddScoped<IVenueService, VenueService>();
        services.AddScoped<IShowService, ShowService>();
        services.AddScoped<IHoldService, HoldService>();
        services.AddScoped<IBookingService, BookingService>();
        return services;
    }
}
