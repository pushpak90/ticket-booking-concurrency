namespace SeatHold.Domain.Entities;

/// <summary>
/// Join row linking a confirmed booking to a show seat.
/// </summary>
public sealed class BookingSeat
{
    public Guid BookingId { get; private set; }
    public Guid ShowSeatId { get; private set; }
    public bool IsConfirmed { get; private set; }

    public Booking? Booking { get; private set; }
    public ShowSeat? ShowSeat { get; private set; }

    private BookingSeat() { }

    public static BookingSeat CreateConfirmed(Guid bookingId, Guid showSeatId)
    {
        return new BookingSeat
        {
            BookingId = bookingId,
            ShowSeatId = showSeatId,
            IsConfirmed = true
        };
    }
}
