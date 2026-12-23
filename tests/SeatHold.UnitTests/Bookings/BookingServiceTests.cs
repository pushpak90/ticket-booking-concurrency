using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SeatHold.Application.Bookings;
using SeatHold.Application.Common.Exceptions;
using SeatHold.Application.Holds;
using SeatHold.Domain.Enums;

namespace SeatHold.UnitTests.Bookings;

public sealed class BookingServiceTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly IBookingRepository _bookingRepository = Substitute.For<IBookingRepository>();
    private readonly IHoldStore _holdStore = Substitute.For<IHoldStore>();
    private readonly BookingOptions _options = new() { HoldMinutes = 5, MaxSeatsPerRequest = 8 };

    private BookingService CreateSut() => new(
        _bookingRepository,
        _holdStore,
        new CreateBookingRequestValidator(_options),
        new StubTimeProvider(FixedNow),
        NullLogger<BookingService>.Instance);

    [Fact]
    public async Task CreateAsync_ThrowsConflict_WhenCallerDoesNotHoldAllSeats()
    {
        var showId = Guid.NewGuid();
        var s1 = Guid.NewGuid();
        var s2 = Guid.NewGuid();

        _bookingRepository.GetShowMetaAsync(showId, Arg.Any<CancellationToken>())
            .Returns(new ShowBookingMeta(showId, 25m));
        _bookingRepository.GetShowSeatLookupsAsync(showId, Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([
                new BookingSeatLookup(Guid.NewGuid(), s1, "A", 1, ShowSeatStatus.Available),
                new BookingSeatLookup(Guid.NewGuid(), s2, "A", 2, ShowSeatStatus.Available)
            ]);

        _holdStore.GetActiveHoldsAsync(showId, Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, ActiveHoldInfo>
            {
                [s1] = new("user-1", FixedNow.UtcDateTime.AddMinutes(4)),
                [s2] = new("user-2", FixedNow.UtcDateTime.AddMinutes(4))
            });

        var sut = CreateSut();
        var act = () => sut.CreateAsync("user-1", new CreateBookingRequest(showId, [s1, s2]));

        var ex = (await act.Should().ThrowAsync<ConflictException>()).Which;
        ex.UnavailableSeatIds.Should().BeEquivalentTo([s2]);

        await _bookingRepository.DidNotReceiveWithAnyArgs().ConfirmBookingAsync(
            default!,
            default,
            default,
            default!,
            default,
            default);
    }

    [Fact]
    public async Task CreateAsync_ReturnsBooking_EvenIfBestEffortHoldReleaseFails()
    {
        var showId = Guid.NewGuid();
        var seatId = Guid.NewGuid();
        var expected = new BookingResponse(
            Guid.NewGuid(),
            showId,
            "Confirmed",
            25m,
            [new BookingSeatDto(seatId, "A", 1)],
            FixedNow.UtcDateTime);

        _bookingRepository.GetShowMetaAsync(showId, Arg.Any<CancellationToken>())
            .Returns(new ShowBookingMeta(showId, 25m));
        _bookingRepository.GetShowSeatLookupsAsync(showId, Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([new BookingSeatLookup(Guid.NewGuid(), seatId, "A", 1, ShowSeatStatus.Available)]);
        _holdStore.GetActiveHoldsAsync(showId, Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, ActiveHoldInfo>
            {
                [seatId] = new("user-1", FixedNow.UtcDateTime.AddMinutes(5))
            });
        _bookingRepository.ConfirmBookingAsync(
                "user-1",
                showId,
                25m,
                Arg.Any<IReadOnlyList<Guid>>(),
                FixedNow.UtcDateTime,
                Arg.Any<CancellationToken>())
            .Returns(expected);

        _holdStore.ReleaseIfOwnedAsync(showId, seatId, "user-1", Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Redis blip"));

        var sut = CreateSut();
        var response = await sut.CreateAsync("user-1", new CreateBookingRequest(showId, [seatId]));

        response.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public async Task CreateAsync_ThrowsBadRequest_WhenAnySeatIsUnknown()
    {
        var showId = Guid.NewGuid();
        var knownSeat = Guid.NewGuid();
        var unknownSeat = Guid.NewGuid();

        _bookingRepository.GetShowMetaAsync(showId, Arg.Any<CancellationToken>())
            .Returns(new ShowBookingMeta(showId, 25m));
        _bookingRepository.GetShowSeatLookupsAsync(showId, Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([new BookingSeatLookup(Guid.NewGuid(), knownSeat, "A", 1, ShowSeatStatus.Available)]);

        var sut = CreateSut();
        var act = () => sut.CreateAsync("user-1", new CreateBookingRequest(showId, [knownSeat, unknownSeat]));

        await act.Should().ThrowAsync<BadRequestException>();
    }

    private sealed class StubTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
