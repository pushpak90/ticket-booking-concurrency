namespace SeatHold.Domain.Entities;

/// <summary>
/// Physical venue with a fixed seat layout.
/// </summary>
public sealed class Venue
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; }

    public ICollection<Seat> Seats { get; private set; } = new List<Seat>();
    public ICollection<Show> Shows { get; private set; } = new List<Show>();

    private Venue() { }

    public static Venue Create(string name, IReadOnlyList<string> rows, int seatsPerRow, DateTime createdAtUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (rows.Count == 0)
        {
            throw new ArgumentException("At least one row is required.", nameof(rows));
        }

        if (seatsPerRow <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(seatsPerRow), "Seats per row must be positive.");
        }

        var venue = new Venue
        {
            Id = Guid.NewGuid(),
            Name = name.Trim(),
            CreatedAt = createdAtUtc
        };

        foreach (var row in rows)
        {
            var normalizedRow = row.Trim();
            for (var number = 1; number <= seatsPerRow; number++)
            {
                venue.Seats.Add(Seat.Create(venue.Id, normalizedRow, number));
            }
        }

        return venue;
    }
}
