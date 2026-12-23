using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SeatHold.Domain.Entities;
using SeatHold.Infrastructure.Holds;
using SeatHold.Infrastructure.Identity;

namespace SeatHold.Infrastructure.Persistence;

/// <summary>
/// Entity Framework Core database context for SeatHold, including ASP.NET Core Identity tables.
/// </summary>
public sealed class SeatHoldDbContext(DbContextOptions<SeatHoldDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Venue> Venues => Set<Venue>();
    public DbSet<Seat> Seats => Set<Seat>();
    public DbSet<Show> Shows => Set<Show>();
    public DbSet<ShowSeat> ShowSeats => Set<ShowSeat>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<BookingSeat> BookingSeats => Set<BookingSeat>();
    public DbSet<SeatHoldEntry> SeatHolds => Set<SeatHoldEntry>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(user =>
        {
            user.Property(u => u.DisplayName)
                .HasMaxLength(120)
                .IsRequired();
        });

        builder.ApplyConfigurationsFromAssembly(typeof(SeatHoldDbContext).Assembly);
    }
}
