using FluentValidation;
using SeatHold.Application.Common;
using SeatHold.Domain.Entities;

namespace SeatHold.Application.Venues;

public sealed record CreateVenueRequest(string Name, IReadOnlyList<string> Rows, int SeatsPerRow);

public sealed record CreateVenueResponse(Guid Id, string Name, int SeatCount);

public interface IVenueRepository
{
    Task AddAsync(Venue venue, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(Guid venueId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Seat>> GetSeatsByVenueIdAsync(Guid venueId, CancellationToken cancellationToken = default);
}

public interface IVenueService
{
    Task<CreateVenueResponse> CreateAsync(CreateVenueRequest request, CancellationToken cancellationToken = default);
}

public sealed class CreateVenueRequestValidator : AbstractValidator<CreateVenueRequest>
{
    public CreateVenueRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(120);

        RuleFor(x => x.Rows)
            .NotEmpty()
            .Must(rows => rows is not null && rows.All(r => !string.IsNullOrWhiteSpace(r) && r.Trim().Length <= 5))
            .WithMessage("Each row label must be 1 to 5 non-whitespace characters.")
            .Must(rows => rows is not null && rows.Select(r => r.Trim().ToUpperInvariant()).Distinct().Count() == rows.Count)
            .WithMessage("Row labels must be unique.");

        RuleFor(x => x.SeatsPerRow)
            .GreaterThan(0)
            .LessThanOrEqualTo(200);
    }
}

internal sealed class VenueService(
    IVenueRepository venueRepository,
    IValidator<CreateVenueRequest> validator,
    TimeProvider timeProvider) : IVenueService
{
    public async Task<CreateVenueResponse> CreateAsync(
        CreateVenueRequest request,
        CancellationToken cancellationToken = default)
    {
        await validator.ValidateAndThrowAppAsync(request, cancellationToken);

        var venue = Venue.Create(
            request.Name,
            request.Rows,
            request.SeatsPerRow,
            timeProvider.GetUtcNow().UtcDateTime);

        await venueRepository.AddAsync(venue, cancellationToken);

        return new CreateVenueResponse(venue.Id, venue.Name, venue.Seats.Count);
    }
}
