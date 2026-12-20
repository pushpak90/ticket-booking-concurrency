using FluentValidation;
using SeatHold.Application.Common;
using SeatHold.Application.Common.Exceptions;
using SeatHold.Application.Shows;
using SeatHold.Domain.Enums;

namespace SeatHold.Application.Holds;

public sealed record HoldSeatsRequest(IReadOnlyList<Guid> SeatIds);

public sealed record HoldSeatsResponse(
    Guid ShowId,
    IReadOnlyList<Guid> HeldSeatIds,
    DateTime ExpiresAt);

public sealed record ReleaseHoldsRequest(IReadOnlyList<Guid> SeatIds);

public interface IHoldService
{
    Task<HoldSeatsResponse> HoldAsync(
        Guid showId,
        string userId,
        HoldSeatsRequest request,
        CancellationToken cancellationToken = default);

    Task ReleaseAsync(
        Guid showId,
        string userId,
        ReleaseHoldsRequest request,
        CancellationToken cancellationToken = default);

    Task<SeatMapResponse> GetSeatMapAsync(
        Guid showId,
        string? currentUserId = null,
        CancellationToken cancellationToken = default);
}

internal static class SeatIdListValidationExtensions
{
    public static IRuleBuilderOptions<T, IReadOnlyList<Guid>> MustBeValidSeatIdList<T>(
        this IRuleBuilder<T, IReadOnlyList<Guid>> ruleBuilder,
        int maxSeats)
    {
        return ruleBuilder
            .NotEmpty()
            .Must(ids => ids is not null && ids.Count <= maxSeats)
            .WithMessage($"At most {maxSeats} seats can be specified in one request.")
            .Must(ids => ids is not null && ids.All(id => id != Guid.Empty))
            .WithMessage("SeatIds cannot contain empty GUIDs.")
            .Must(ids => ids is not null && ids.Distinct().Count() == ids.Count)
            .WithMessage("SeatIds cannot contain duplicates.");
    }
}

public sealed class HoldSeatsRequestValidator : AbstractValidator<HoldSeatsRequest>
{
    public HoldSeatsRequestValidator(BookingOptions bookingOptions)
    {
        RuleFor(x => x.SeatIds).MustBeValidSeatIdList(bookingOptions.MaxSeatsPerRequest);
    }
}

public sealed class ReleaseHoldsRequestValidator : AbstractValidator<ReleaseHoldsRequest>
{
    public ReleaseHoldsRequestValidator(BookingOptions bookingOptions)
    {
        RuleFor(x => x.SeatIds).MustBeValidSeatIdList(bookingOptions.MaxSeatsPerRequest);
    }
}

internal sealed class HoldService(
    IShowSeatRepository showSeatRepository,
    IHoldStore holdStore,
    IValidator<HoldSeatsRequest> holdValidator,
    IValidator<ReleaseHoldsRequest> releaseValidator,
    BookingOptions bookingOptions,
    TimeProvider timeProvider) : IHoldService
{
    public async Task<HoldSeatsResponse> HoldAsync(
        Guid showId,
        string userId,
        HoldSeatsRequest request,
        CancellationToken cancellationToken = default)
    {
        await holdValidator.ValidateAndThrowAppAsync(request, cancellationToken);

        if (!await showSeatRepository.ShowExistsAsync(showId, cancellationToken))
        {
            throw new NotFoundException($"Show '{showId}' was not found.");
        }

        var sortedSeatIds = request.SeatIds.OrderBy(id => id).ToList();
        var showSeats = await showSeatRepository.GetShowSeatsByIdsAsync(showId, sortedSeatIds, cancellationToken);

        if (showSeats.Count != sortedSeatIds.Count)
        {
            var foundIds = showSeats.Select(s => s.SeatId).ToHashSet();
            var unknownIds = sortedSeatIds.Where(id => !foundIds.Contains(id));
            throw new BadRequestException(
                "Unknown seat",
                $"One or more seats do not belong to show '{showId}': {string.Join(", ", unknownIds)}.");
        }

        // Reject booked seats before touching Redis / hold store.
        var bookedSeatIds = showSeats
            .Where(s => s.Status == ShowSeatStatus.Booked)
            .Select(s => s.SeatId)
            .ToList();

        if (bookedSeatIds.Count > 0)
        {
            throw new ConflictException(
                "Seats unavailable",
                "One or more requested seats are already booked.",
                bookedSeatIds);
        }

        var holdDuration = bookingOptions.GetHoldDuration();
        var newlyAcquiredSeatIds = new List<Guid>(sortedSeatIds.Count);

        foreach (var seatId in sortedSeatIds)
        {
            var result = await holdStore.TryAcquireAsync(
                showId,
                seatId,
                userId,
                holdDuration,
                cancellationToken);

            if (result == HoldAcquireResult.Acquired)
            {
                newlyAcquiredSeatIds.Add(seatId);
                continue;
            }

            if (result == HoldAcquireResult.AlreadyHeldByCaller)
            {
                continue;
            }

            // All-or-nothing: release every seat newly acquired by this request.
            foreach (var acquiredSeatId in newlyAcquiredSeatIds)
            {
                await holdStore.ReleaseIfOwnedAsync(showId, acquiredSeatId, userId, cancellationToken);
            }

            throw new ConflictException(
                "Seats unavailable",
                "One or more seats are booked or held by another user.",
                [seatId]);
        }

        var expiresAt = timeProvider.GetUtcNow().UtcDateTime.Add(holdDuration);
        return new HoldSeatsResponse(showId, sortedSeatIds, expiresAt);
    }

    public async Task ReleaseAsync(
        Guid showId,
        string userId,
        ReleaseHoldsRequest request,
        CancellationToken cancellationToken = default)
    {
        await releaseValidator.ValidateAndThrowAppAsync(request, cancellationToken);

        if (!await showSeatRepository.ShowExistsAsync(showId, cancellationToken))
        {
            throw new NotFoundException($"Show '{showId}' was not found.");
        }

        foreach (var seatId in request.SeatIds.OrderBy(id => id))
        {
            await holdStore.ReleaseIfOwnedAsync(showId, seatId, userId, cancellationToken);
        }
    }

    public async Task<SeatMapResponse> GetSeatMapAsync(
        Guid showId,
        string? currentUserId = null,
        CancellationToken cancellationToken = default)
    {
        if (!await showSeatRepository.ShowExistsAsync(showId, cancellationToken))
        {
            throw new NotFoundException($"Show '{showId}' was not found.");
        }

        var showSeats = await showSeatRepository.GetShowSeatsAsync(showId, cancellationToken);
        var availableSeatIds = showSeats
            .Where(s => s.Status == ShowSeatStatus.Available)
            .Select(s => s.SeatId)
            .ToList();

        var holds = availableSeatIds.Count > 0
            ? await holdStore.GetActiveHoldsAsync(showId, availableSeatIds, cancellationToken)
            : new Dictionary<Guid, ActiveHoldInfo>();

        var items = showSeats.Select(seat =>
        {
            if (seat.Status == ShowSeatStatus.Booked)
            {
                return new SeatMapItemDto(seat.SeatId, seat.RowLabel, seat.SeatNumber, "Booked");
            }

            if (holds.TryGetValue(seat.SeatId, out var hold) && !string.IsNullOrEmpty(hold.UserId))
            {
                var heldByMe = !string.IsNullOrEmpty(currentUserId)
                    && string.Equals(hold.UserId, currentUserId, StringComparison.Ordinal);

                return new SeatMapItemDto(
                    seat.SeatId,
                    seat.RowLabel,
                    seat.SeatNumber,
                    "Held",
                    heldByMe,
                    heldByMe ? hold.ExpiresAt : null);
            }

            return new SeatMapItemDto(seat.SeatId, seat.RowLabel, seat.SeatNumber, "Available");
        }).ToList();

        return new SeatMapResponse(showId, items);
    }
}
