using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SeatHold.Application.Holds;
using SeatHold.Infrastructure.Persistence;

namespace SeatHold.Infrastructure.Holds;

/// <summary>
/// SQL Server fallback hold store used automatically when Redis is not configured.
/// Relies on a unique index on (ShowId, SeatId) and explicit expiry checks.
/// </summary>
internal sealed class SqlServerHoldStore(
    SeatHoldDbContext dbContext,
    TimeProvider timeProvider) : IHoldStore
{
    public async Task<HoldAcquireResult> TryAcquireAsync(
        Guid showId,
        Guid seatId,
        string userId,
        TimeSpan ttl,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;

        await dbContext.SeatHolds
            .Where(h => h.ShowId == showId && h.SeatId == seatId && h.ExpiresAt <= nowUtc)
            .ExecuteDeleteAsync(cancellationToken);

        var entry = new SeatHoldEntry
        {
            Id = Guid.NewGuid(),
            ShowId = showId,
            SeatId = seatId,
            UserId = userId,
            ExpiresAt = nowUtc.Add(ttl)
        };

        await dbContext.SeatHolds.AddAsync(entry, cancellationToken);
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return HoldAcquireResult.Acquired;
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            dbContext.Entry(entry).State = EntityState.Detached;

            var existingOwner = await dbContext.SeatHolds
                .AsNoTracking()
                .Where(h => h.ShowId == showId && h.SeatId == seatId && h.ExpiresAt > nowUtc)
                .Select(h => h.UserId)
                .FirstOrDefaultAsync(cancellationToken);

            return string.Equals(existingOwner, userId, StringComparison.Ordinal)
                ? HoldAcquireResult.AlreadyHeldByCaller
                : HoldAcquireResult.HeldByOther;
        }
    }

    public async Task ReleaseIfOwnedAsync(
        Guid showId,
        Guid seatId,
        string userId,
        CancellationToken cancellationToken = default)
    {
        await dbContext.SeatHolds
            .Where(h => h.ShowId == showId && h.SeatId == seatId && h.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<Guid, ActiveHoldInfo>> GetActiveHoldsAsync(
        Guid showId,
        IReadOnlyList<Guid> seatIds,
        CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<Guid, ActiveHoldInfo>();
        if (seatIds.Count == 0)
        {
            return result;
        }

        var seatIdSet = seatIds.ToHashSet();
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var activeHolds = await dbContext.SeatHolds
            .AsNoTracking()
            .Where(h => h.ShowId == showId && h.ExpiresAt > nowUtc)
            .Select(h => new { h.SeatId, h.UserId, h.ExpiresAt })
            .ToListAsync(cancellationToken);

        foreach (var hold in activeHolds)
        {
            if (seatIdSet.Contains(hold.SeatId))
            {
                result[hold.SeatId] = new ActiveHoldInfo(
                    hold.UserId,
                    DateTime.SpecifyKind(hold.ExpiresAt, DateTimeKind.Utc));
            }
        }

        return result;
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
