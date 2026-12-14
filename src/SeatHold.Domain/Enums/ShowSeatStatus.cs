namespace SeatHold.Domain.Enums;

/// <summary>
/// Persisted availability state of a seat for a specific show.
/// Temporary holds live in Redis (or the hold fallback), not in this enum.
/// </summary>
public enum ShowSeatStatus
{
    Available = 0,
    Booked = 1
}
