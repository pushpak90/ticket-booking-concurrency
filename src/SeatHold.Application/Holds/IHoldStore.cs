namespace SeatHold.Application.Holds;

public enum HoldAcquireResult
{
    Acquired = 0,
    AlreadyHeldByCaller = 1,
    HeldByOther = 2
}

public sealed record ActiveHoldInfo(string UserId, DateTime? ExpiresAt);

/// <summary>
/// Low-level atomic hold storage primitive backed by Redis (primary) or SQL Server (fallback).
/// </summary>
public interface IHoldStore
{
    Task<HoldAcquireResult> TryAcquireAsync(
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

    Task<IReadOnlyDictionary<Guid, ActiveHoldInfo>> GetActiveHoldsAsync(
        Guid showId,
        IReadOnlyList<Guid> seatIds,
        CancellationToken cancellationToken = default);
}
