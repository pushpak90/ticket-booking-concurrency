namespace SeatHold.Application.Holds;

/// <summary>
/// Configurable booking and seat-hold limits.
/// </summary>
public sealed class BookingOptions
{
    public const string SectionName = "Booking";

    public int HoldMinutes { get; set; } = 5;
    public int? HoldSeconds { get; set; }
    public int MaxSeatsPerRequest { get; set; } = 8;

    public TimeSpan GetHoldDuration() =>
        HoldSeconds is > 0
            ? TimeSpan.FromSeconds(HoldSeconds.Value)
            : TimeSpan.FromMinutes(HoldMinutes);
}
