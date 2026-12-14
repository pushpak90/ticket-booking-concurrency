namespace SeatHold.Domain.Entities;

/// <summary>
/// Physical seat inside a venue.
/// </summary>
public sealed class Seat
{
    public Guid Id { get; private set; }
    public Guid VenueId { get; private set; }
    public string RowLabel { get; private set; } = string.Empty;
    public int SeatNumber { get; private set; }

    public Venue? Venue { get; private set; }

    private Seat() { }

    internal static Seat Create(Guid venueId, string rowLabel, int seatNumber)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rowLabel);
        if (seatNumber <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(seatNumber), "Seat number must be positive.");
        }

        return new Seat
        {
            Id = Guid.NewGuid(),
            VenueId = venueId,
            RowLabel = rowLabel,
            SeatNumber = seatNumber
        };
    }
}
