using FluentValidation;
using Microsoft.Extensions.Logging;
using SeatHold.Application.Common;
using SeatHold.Application.Common.Exceptions;
using SeatHold.Application.Common.Models;
using SeatHold.Application.Holds;
using SeatHold.Domain.Enums;

namespace SeatHold.Application.Bookings;

public sealed record CreateBookingRequest(Guid ShowId, IReadOnlyList<Guid> SeatIds);

public sealed record BookingSeatDto(Guid SeatId, string Row, int Number);

public sealed record BookingResponse(
    Guid Id,
    Guid ShowId,
    string Status,
    decimal TotalAmount,
    IReadOnlyList<BookingSeatDto> Seats,
    DateTime CreatedAt);

public sealed record ShowBookingMeta(Guid Id, decimal Price);

public sealed record BookingSeatLookup(
    Guid ShowSeatId,
    Guid SeatId,
    string RowLabel,
    int SeatNumber,
    ShowSeatStatus Status);

public interface IBookingRepository
{
    Task<ShowBookingMeta?> GetShowMetaAsync(Guid showId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BookingSeatLookup>> GetShowSeatLookupsAsync(
        Guid showId,
        IReadOnlyList<Guid> seatIds,
        CancellationToken cancellationToken = default);

    Task<BookingResponse> ConfirmBookingAsync(
        string userId,
        Guid showId,
        decimal unitPrice,
        IReadOnlyList<Guid> sortedSeatIds,
        DateTime createdAtUtc,
        CancellationToken cancellationToken = default);

    Task<PagedResponse<BookingResponse>> GetByUserPagedAsync(
        string userId,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<BookingResponse?> GetByIdForUserAsync(
        string userId,
        Guid bookingId,
        CancellationToken cancellationToken = default);

    Task<BookingResponse> CancelForUserAsync(
        string userId,
        Guid bookingId,
        DateTime cancelledAtUtc,
        CancellationToken cancellationToken = default);
}

public interface IBookingService
{
    Task<BookingResponse> CreateAsync(
        string userId,
        CreateBookingRequest request,
        CancellationToken cancellationToken = default);

    Task<PagedResponse<BookingResponse>> GetMyAsync(
        string userId,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<BookingResponse> GetByIdAsync(
        string userId,
        Guid bookingId,
        CancellationToken cancellationToken = default);

    Task<BookingResponse> CancelAsync(
        string userId,
        Guid bookingId,
        CancellationToken cancellationToken = default);
}

public sealed class CreateBookingRequestValidator : AbstractValidator<CreateBookingRequest>
{
    public CreateBookingRequestValidator(BookingOptions bookingOptions)
    {
        RuleFor(x => x.ShowId).NotEmpty();
        RuleFor(x => x.SeatIds).MustBeValidSeatIdList(bookingOptions.MaxSeatsPerRequest);
    }
}

internal sealed class BookingService(
    IBookingRepository bookingRepository,
    IHoldStore holdStore,
    IValidator<CreateBookingRequest> validator,
    TimeProvider timeProvider,
    ILogger<BookingService> logger) : IBookingService
{
    private const int MaxPageSize = 100;

    public async Task<BookingResponse> CreateAsync(
        string userId,
        CreateBookingRequest request,
        CancellationToken cancellationToken = default)
    {
        await validator.ValidateAndThrowAppAsync(request, cancellationToken);

        var showMeta = await bookingRepository.GetShowMetaAsync(request.ShowId, cancellationToken)
            ?? throw new NotFoundException($"Show '{request.ShowId}' was not found.");

        var sortedSeatIds = request.SeatIds.OrderBy(id => id).ToList();
        var seatLookups = await bookingRepository.GetShowSeatLookupsAsync(
            request.ShowId,
            sortedSeatIds,
            cancellationToken);

        if (seatLookups.Count != sortedSeatIds.Count)
        {
            var foundIds = seatLookups.Select(s => s.SeatId).ToHashSet();
            var unknownIds = sortedSeatIds.Where(id => !foundIds.Contains(id));
            throw new BadRequestException(
                "Unknown seat",
                $"One or more seats do not belong to show '{request.ShowId}': {string.Join(", ", unknownIds)}.");
        }

        // Verify caller holds every requested seat before writing to the database.
        var activeHolds = await holdStore.GetActiveHoldsAsync(request.ShowId, sortedSeatIds, cancellationToken);
        var missingHoldSeatIds = sortedSeatIds
            .Where(seatId =>
                !activeHolds.TryGetValue(seatId, out var hold) ||
                !string.Equals(hold.UserId, userId, StringComparison.Ordinal))
            .ToList();

        if (missingHoldSeatIds.Count > 0)
        {
            throw new ConflictException(
                "Hold required",
                "One or more seats are not currently held by you or your hold has expired.",
                missingHoldSeatIds);
        }

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var booking = await bookingRepository.ConfirmBookingAsync(
            userId,
            request.ShowId,
            showMeta.Price,
            sortedSeatIds,
            nowUtc,
            cancellationToken);

        logger.LogInformation(
            "Confirmed booking {BookingId} for {UserId} on {ShowId} ({SeatCount} seats)",
            booking.Id,
            userId,
            request.ShowId,
            booking.Seats.Count);

        // Best-effort release holds after commit; TTL cleans up if this fails.
        foreach (var seatId in sortedSeatIds)
        {
            try
            {
                await holdStore.ReleaseIfOwnedAsync(request.ShowId, seatId, userId, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(
                    ex,
                    "Best-effort hold release failed after booking {BookingId} for seat {SeatId} on {ShowId}",
                    booking.Id,
                    seatId,
                    request.ShowId);
            }
        }

        return booking;
    }

    public Task<PagedResponse<BookingResponse>> GetMyAsync(
        string userId,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var normalizedPage = pageNumber < 1 ? 1 : pageNumber;
        var normalizedSize = pageSize < 1 ? 20 : Math.Min(pageSize, MaxPageSize);
        return bookingRepository.GetByUserPagedAsync(userId, normalizedPage, normalizedSize, cancellationToken);
    }

    public async Task<BookingResponse> GetByIdAsync(
        string userId,
        Guid bookingId,
        CancellationToken cancellationToken = default)
    {
        return await bookingRepository.GetByIdForUserAsync(userId, bookingId, cancellationToken)
            ?? throw new NotFoundException($"Booking '{bookingId}' was not found.");
    }

    public async Task<BookingResponse> CancelAsync(
        string userId,
        Guid bookingId,
        CancellationToken cancellationToken = default)
    {
        var cancelled = await bookingRepository.CancelForUserAsync(
            userId,
            bookingId,
            timeProvider.GetUtcNow().UtcDateTime,
            cancellationToken);

        logger.LogInformation(
            "Cancelled booking {BookingId} for {UserId} on {ShowId}",
            cancelled.Id,
            userId,
            cancelled.ShowId);

        return cancelled;
    }
}
