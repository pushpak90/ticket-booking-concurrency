namespace SeatHold.Infrastructure.Holds;

/// <summary>
/// SQL Server persistence entity used for seat holds when Redis is not configured.
/// </summary>
public sealed class SeatHoldEntry
{
    public Guid Id { get; set; }
    public Guid ShowId { get; set; }
    public Guid SeatId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
}
