using Microsoft.EntityFrameworkCore;
using SeatHold.Application.Venues;
using SeatHold.Domain.Entities;

namespace SeatHold.Infrastructure.Persistence.Repositories;

internal sealed class VenueRepository(SeatHoldDbContext dbContext) : IVenueRepository
{
    public async Task AddAsync(Venue venue, CancellationToken cancellationToken = default)
    {
        await dbContext.Venues.AddAsync(venue, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task<bool> ExistsAsync(Guid venueId, CancellationToken cancellationToken = default)
    {
        return dbContext.Venues.AnyAsync(v => v.Id == venueId, cancellationToken);
    }

    public async Task<IReadOnlyList<Seat>> GetSeatsByVenueIdAsync(
        Guid venueId,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.Seats
            .AsNoTracking()
            .Where(s => s.VenueId == venueId)
            .OrderBy(s => s.RowLabel)
            .ThenBy(s => s.SeatNumber)
            .ToListAsync(cancellationToken);
    }
}
