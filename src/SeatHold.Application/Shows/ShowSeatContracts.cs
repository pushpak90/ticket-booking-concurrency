using SeatHold.Domain.Enums;

namespace SeatHold.Application.Shows;

public sealed record ShowSeatInfo(
    Guid SeatId,
    string RowLabel,
    int SeatNumber,
    ShowSeatStatus Status);

public sealed record SeatMapItemDto(
    Guid SeatId,
    string Row,
    int Number,
    string Status,
    bool HeldByMe = false,
    DateTime? HoldExpiresAt = null);

public sealed record SeatMapResponse(
    Guid ShowId,
    IReadOnlyList<SeatMapItemDto> Seats);

public interface IShowSeatRepository
{
    Task<bool> ShowExistsAsync(Guid showId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ShowSeatInfo>> GetShowSeatsAsync(
        Guid showId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ShowSeatInfo>> GetShowSeatsByIdsAsync(
        Guid showId,
        IReadOnlyList<Guid> seatIds,
        CancellationToken cancellationToken = default);
}
