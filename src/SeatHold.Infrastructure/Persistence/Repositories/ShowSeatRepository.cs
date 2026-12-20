using Microsoft.EntityFrameworkCore;
using SeatHold.Application.Shows;

namespace SeatHold.Infrastructure.Persistence.Repositories;

internal sealed class ShowSeatRepository(SeatHoldDbContext dbContext) : IShowSeatRepository
{
    public Task<bool> ShowExistsAsync(Guid showId, CancellationToken cancellationToken = default)
    {
        return dbContext.Shows.AnyAsync(s => s.Id == showId, cancellationToken);
    }

    public async Task<IReadOnlyList<ShowSeatInfo>> GetShowSeatsAsync(
        Guid showId,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.ShowSeats
            .AsNoTracking()
            .Where(ss => ss.ShowId == showId)
            .OrderBy(ss => ss.Seat!.RowLabel)
            .ThenBy(ss => ss.Seat!.SeatNumber)
            .Select(ss => new ShowSeatInfo(
                ss.SeatId,
                ss.Seat!.RowLabel,
                ss.Seat.SeatNumber,
                ss.Status))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ShowSeatInfo>> GetShowSeatsByIdsAsync(
        Guid showId,
        IReadOnlyList<Guid> seatIds,
        CancellationToken cancellationToken = default)
    {
        if (seatIds.Count == 0)
        {
            return Array.Empty<ShowSeatInfo>();
        }

        return await dbContext.ShowSeats
            .AsNoTracking()
            .Where(ss => ss.ShowId == showId && seatIds.Contains(ss.SeatId))
            .Select(ss => new ShowSeatInfo(
                ss.SeatId,
                ss.Seat!.RowLabel,
                ss.Seat.SeatNumber,
                ss.Status))
            .ToListAsync(cancellationToken);
    }
}
