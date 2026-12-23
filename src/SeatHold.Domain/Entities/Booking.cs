using SeatHold.Domain.Enums;

namespace SeatHold.Domain.Entities;

/// <summary>
/// Durable seat booking belonging to a customer for a single show.
/// </summary>
public sealed class Booking
{
    public Guid Id { get; private set; }
    public string UserId { get; private set; } = string.Empty;
    public Guid ShowId { get; private set; }
    public BookingStatus Status { get; private set; }
    public decimal TotalAmount { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? CancelledAt { get; private set; }

    public Show? Show { get; private set; }
    public ICollection<BookingSeat> BookingSeats { get; private set; } = new List<BookingSeat>();

    private Booking() { }

    public static Booking CreateConfirmed(
        string userId,
        Guid showId,
        decimal totalAmount,
        DateTime createdAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        if (totalAmount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(totalAmount), "Total amount must be positive.");
        }

        return new Booking
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ShowId = showId,
            Status = BookingStatus.Confirmed,
            TotalAmount = totalAmount,
            CreatedAt = DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc)
        };
    }

    public void Cancel(DateTime cancelledAtUtc)
    {
        Status = BookingStatus.Cancelled;
        CancelledAt = DateTime.SpecifyKind(cancelledAtUtc, DateTimeKind.Utc);
    }
}
