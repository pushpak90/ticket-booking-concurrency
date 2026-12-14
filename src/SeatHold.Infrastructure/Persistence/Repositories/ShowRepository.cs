using Microsoft.EntityFrameworkCore;
using SeatHold.Application.Common.Models;
using SeatHold.Application.Shows;
using SeatHold.Domain.Entities;

namespace SeatHold.Infrastructure.Persistence.Repositories;

internal sealed class ShowRepository(SeatHoldDbContext dbContext) : IShowRepository
{
    public async Task AddWithSeatsAsync(
        Show show,
        IReadOnlyList<ShowSeat> showSeats,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        await dbContext.Shows.AddAsync(show, cancellationToken);
        await dbContext.ShowSeats.AddRangeAsync(showSeats, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<PagedResponse<ShowListItemDto>> GetPagedAsync(
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Shows
            .AsNoTracking()
            .OrderBy(s => s.StartsAt)
            .ThenBy(s => s.Id);

        var totalCount = await query.CountAsync(cancellationToken);
        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)pageSize);

        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new ShowListItemDto(
                s.Id,
                s.Title,
                s.StartsAt,
                s.Price,
                s.Venue!.Name))
            .ToListAsync(cancellationToken);

        return new PagedResponse<ShowListItemDto>(
            items,
            totalCount,
            pageNumber,
            pageSize,
            totalPages);
    }
}
