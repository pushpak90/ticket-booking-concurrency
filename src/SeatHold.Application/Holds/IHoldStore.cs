namespace SeatHold.Application.Holds;

/// <summary>
/// Low-level atomic hold storage primitive backed by Redis (primary) or SQL Server (fallback).
/// </summary>
public interface IHoldStore
{
    Task<bool> TryAcquireAsync(
        Guid showId,
        Guid seatId,
        string userId,
        TimeSpan ttl,
        CancellationToken cancellationToken = default);

    Task ReleaseIfOwnedAsync(
        Guid showId,
        Guid seatId,
        string userId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<Guid, string?>> GetHoldOwnersAsync(
        Guid showId,
        IReadOnlyList<Guid> seatIds,
        CancellationToken cancellationToken = default);
}
