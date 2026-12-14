using SeatHold.Domain.Enums;

namespace SeatHold.Domain.Entities;

/// <summary>
/// Per-show seat inventory row protected by optimistic concurrency (RowVersion).
/// </summary>
public sealed class ShowSeat
{
    public Guid Id { get; private set; }
    public Guid ShowId { get; private set; }
    public Guid SeatId { get; private set; }
    public ShowSeatStatus Status { get; private set; }
    public byte[] RowVersion { get; private set; } = Array.Empty<byte>();

    public Show? Show { get; private set; }
    public Seat? Seat { get; private set; }

    private ShowSeat() { }

    public static ShowSeat CreateAvailable(Guid showId, Guid seatId)
    {
        return new ShowSeat
        {
            Id = Guid.NewGuid(),
            ShowId = showId,
            SeatId = seatId,
            Status = ShowSeatStatus.Available
        };
    }

    public void MarkBooked() => Status = ShowSeatStatus.Booked;

    public void MarkAvailable() => Status = ShowSeatStatus.Available;
}
