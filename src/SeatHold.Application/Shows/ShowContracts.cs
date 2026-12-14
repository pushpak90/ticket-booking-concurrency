using FluentValidation;
using SeatHold.Application.Common;
using SeatHold.Application.Common.Exceptions;
using SeatHold.Application.Common.Models;
using SeatHold.Application.Venues;
using SeatHold.Domain.Entities;

namespace SeatHold.Application.Shows;

public sealed record CreateShowRequest(Guid VenueId, string Title, DateTime StartsAt, decimal Price);

public sealed record CreateShowResponse(Guid Id, string Title, int SeatCount);

public sealed record ShowListItemDto(Guid Id, string Title, DateTime StartsAt, decimal Price, string VenueName);

public interface IShowRepository
{
    Task AddWithSeatsAsync(Show show, IReadOnlyList<ShowSeat> showSeats, CancellationToken cancellationToken = default);
    Task<PagedResponse<ShowListItemDto>> GetPagedAsync(int pageNumber, int pageSize, CancellationToken cancellationToken = default);
}

public interface IShowService
{
    Task<CreateShowResponse> CreateAsync(CreateShowRequest request, CancellationToken cancellationToken = default);
    Task<PagedResponse<ShowListItemDto>> GetPagedAsync(int pageNumber, int pageSize, CancellationToken cancellationToken = default);
}

public sealed class CreateShowRequestValidator : AbstractValidator<CreateShowRequest>
{
    public CreateShowRequestValidator(TimeProvider timeProvider)
    {
        RuleFor(x => x.VenueId)
            .NotEmpty();

        RuleFor(x => x.Title)
            .NotEmpty()
            .MaximumLength(200);

        RuleFor(x => x.StartsAt)
            .Must(startsAt => startsAt.ToUniversalTime() > timeProvider.GetUtcNow().UtcDateTime)
            .WithMessage("StartsAt must be in the future.");

        RuleFor(x => x.Price)
            .GreaterThan(0);
    }
}

internal sealed class ShowService(
    IVenueRepository venueRepository,
    IShowRepository showRepository,
    IValidator<CreateShowRequest> validator,
    TimeProvider timeProvider) : IShowService
{
    private const int MaxPageSize = 100;

    public async Task<CreateShowResponse> CreateAsync(
        CreateShowRequest request,
        CancellationToken cancellationToken = default)
    {
        await validator.ValidateAndThrowAppAsync(request, cancellationToken);

        var venueExists = await venueRepository.ExistsAsync(request.VenueId, cancellationToken);
        if (!venueExists)
        {
            throw new BadRequestException("Venue not found", $"Venue '{request.VenueId}' does not exist.");
        }

        var seats = await venueRepository.GetSeatsByVenueIdAsync(request.VenueId, cancellationToken);
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var show = Show.Create(request.VenueId, request.Title, request.StartsAt.ToUniversalTime(), request.Price, nowUtc);
        var showSeats = seats.Select(seat => ShowSeat.CreateAvailable(show.Id, seat.Id)).ToList();

        await showRepository.AddWithSeatsAsync(show, showSeats, cancellationToken);

        return new CreateShowResponse(show.Id, show.Title, showSeats.Count);
    }

    public Task<PagedResponse<ShowListItemDto>> GetPagedAsync(
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var normalizedPage = pageNumber < 1 ? 1 : pageNumber;
        var normalizedSize = pageSize < 1 ? 20 : Math.Min(pageSize, MaxPageSize);
        return showRepository.GetPagedAsync(normalizedPage, normalizedSize, cancellationToken);
    }
}
