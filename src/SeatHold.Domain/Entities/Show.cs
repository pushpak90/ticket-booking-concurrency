namespace SeatHold.Domain.Entities;

/// <summary>
/// Scheduled event at a venue with uniform per-seat pricing in v1.
/// </summary>
public sealed class Show
{
    public Guid Id { get; private set; }
    public Guid VenueId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public DateTime StartsAt { get; private set; }
    public decimal Price { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public Venue? Venue { get; private set; }
    public ICollection<ShowSeat> ShowSeats { get; private set; } = new List<ShowSeat>();

    private Show() { }

    public static Show Create(
        Guid venueId,
        string title,
        DateTime startsAtUtc,
        decimal price,
        DateTime createdAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if (price <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(price), "Price must be greater than zero.");
        }

        return new Show
        {
            Id = Guid.NewGuid(),
            VenueId = venueId,
            Title = title.Trim(),
            StartsAt = DateTime.SpecifyKind(startsAtUtc, DateTimeKind.Utc),
            Price = price,
            CreatedAt = DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc)
        };
    }
}
