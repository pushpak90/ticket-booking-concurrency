using FluentAssertions;
using NSubstitute;
using SeatHold.Application.Common.Exceptions;
using SeatHold.Application.Holds;
using SeatHold.Application.Shows;
using SeatHold.Domain.Enums;

namespace SeatHold.UnitTests.Holds;

public sealed class HoldServiceTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly IShowSeatRepository _showSeatRepository = Substitute.For<IShowSeatRepository>();
    private readonly IHoldStore _holdStore = Substitute.For<IHoldStore>();
    private readonly BookingOptions _options = new() { HoldMinutes = 5, MaxSeatsPerRequest = 8 };

    private HoldService CreateSut() => new(
        _showSeatRepository,
        _holdStore,
        new HoldSeatsRequestValidator(_options),
        new ReleaseHoldsRequestValidator(_options),
        _options,
        new StubTimeProvider(FixedNow));

    [Fact]
    public async Task HoldAsync_AcquiresSeatsInSortedOrder_AndReturnsExpiresAt()
    {
        var showId = Guid.NewGuid();
        var ordered = CreateOrderedGuids(3);
        var reversedRequest = new HoldSeatsRequest([ordered[2], ordered[0], ordered[1]]);

        _showSeatRepository.ShowExistsAsync(showId, Arg.Any<CancellationToken>()).Returns(true);
        _showSeatRepository.GetShowSeatsByIdsAsync(showId, Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(ordered.Select((id, i) => new ShowSeatInfo(id, "A", i + 1, ShowSeatStatus.Available)).ToList());

        var acquisitionOrder = new List<Guid>();
        _holdStore.TryAcquireAsync(showId, Arg.Any<Guid>(), "user-1", TimeSpan.FromMinutes(5), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                acquisitionOrder.Add(call.ArgAt<Guid>(1));
                return HoldAcquireResult.Acquired;
            });

        var sut = CreateSut();
        var response = await sut.HoldAsync(showId, "user-1", reversedRequest);

        acquisitionOrder.Should().Equal(ordered);
        response.HeldSeatIds.Should().Equal(ordered);
        response.ExpiresAt.Should().Be(FixedNow.UtcDateTime.AddMinutes(5));
    }

    [Fact]
    public async Task HoldAsync_ReleasesOnlyNewlyAcquiredSeats_WhenPartialAcquisitionFails()
    {
        var showId = Guid.NewGuid();
        var ordered = CreateOrderedGuids(3);

        _showSeatRepository.ShowExistsAsync(showId, Arg.Any<CancellationToken>()).Returns(true);
        _showSeatRepository.GetShowSeatsByIdsAsync(showId, Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(ordered.Select((id, i) => new ShowSeatInfo(id, "A", i + 1, ShowSeatStatus.Available)).ToList());

        _holdStore.TryAcquireAsync(showId, ordered[0], "user-1", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(HoldAcquireResult.AlreadyHeldByCaller);
        _holdStore.TryAcquireAsync(showId, ordered[1], "user-1", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(HoldAcquireResult.Acquired);
        _holdStore.TryAcquireAsync(showId, ordered[2], "user-1", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(HoldAcquireResult.HeldByOther);

        var sut = CreateSut();
        var act = () => sut.HoldAsync(showId, "user-1", new HoldSeatsRequest(ordered));

        var ex = (await act.Should().ThrowAsync<ConflictException>()).Which;
        ex.UnavailableSeatIds.Should().BeEquivalentTo([ordered[2]]);

        // Pre-existing hold (ordered[0]) is preserved; newly acquired hold (ordered[1]) is rolled back.
        await _holdStore.DidNotReceive().ReleaseIfOwnedAsync(showId, ordered[0], "user-1", Arg.Any<CancellationToken>());
        await _holdStore.Received(1).ReleaseIfOwnedAsync(showId, ordered[1], "user-1", Arg.Any<CancellationToken>());
        await _holdStore.DidNotReceive().ReleaseIfOwnedAsync(showId, ordered[2], "user-1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HoldAsync_RejectsBookedSeats_BeforeTouchingHoldStore()
    {
        var showId = Guid.NewGuid();
        var ordered = CreateOrderedGuids(2);

        _showSeatRepository.ShowExistsAsync(showId, Arg.Any<CancellationToken>()).Returns(true);
        _showSeatRepository.GetShowSeatsByIdsAsync(showId, Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([
                new ShowSeatInfo(ordered[0], "A", 1, ShowSeatStatus.Available),
                new ShowSeatInfo(ordered[1], "A", 2, ShowSeatStatus.Booked)
            ]);

        var sut = CreateSut();
        var act = () => sut.HoldAsync(showId, "user-1", new HoldSeatsRequest(ordered));

        var ex = (await act.Should().ThrowAsync<ConflictException>()).Which;
        ex.UnavailableSeatIds.Should().BeEquivalentTo([ordered[1]]);

        await _holdStore.DidNotReceiveWithAnyArgs().TryAcquireAsync(
            default,
            default,
            default!,
            default,
            default);
    }

    [Fact]
    public async Task HoldAsync_ThrowsValidationException_WhenDuplicatesOrTooManySeats()
    {
        var showId = Guid.NewGuid();
        var seatId = Guid.NewGuid();
        var sut = CreateSut();

        var dupAct = () => sut.HoldAsync(showId, "user-1", new HoldSeatsRequest([seatId, seatId]));
        await dupAct.Should().ThrowAsync<AppValidationException>();

        var tooMany = Enumerable.Range(0, 9).Select(_ => Guid.NewGuid()).ToList();
        var maxAct = () => sut.HoldAsync(showId, "user-1", new HoldSeatsRequest(tooMany));
        await maxAct.Should().ThrowAsync<AppValidationException>();
    }

    [Fact]
    public async Task GetSeatMapAsync_MergesStatusesAndMarksHeldByMeOnlyForCaller()
    {
        var showId = Guid.NewGuid();
        var s1 = Guid.NewGuid();
        var s2 = Guid.NewGuid();
        var s3 = Guid.NewGuid();
        var s4 = Guid.NewGuid();
        var exp2 = FixedNow.UtcDateTime.AddMinutes(4);
        var exp4 = FixedNow.UtcDateTime.AddMinutes(3);

        _showSeatRepository.ShowExistsAsync(showId, Arg.Any<CancellationToken>()).Returns(true);
        _showSeatRepository.GetShowSeatsAsync(showId, Arg.Any<CancellationToken>())
            .Returns([
                new ShowSeatInfo(s1, "A", 1, ShowSeatStatus.Available),
                new ShowSeatInfo(s2, "A", 2, ShowSeatStatus.Available),
                new ShowSeatInfo(s3, "A", 3, ShowSeatStatus.Booked),
                new ShowSeatInfo(s4, "A", 4, ShowSeatStatus.Available)
            ]);

        _holdStore.GetActiveHoldsAsync(showId, Arg.Is<IReadOnlyList<Guid>>(ids => ids.Count == 3), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<Guid, ActiveHoldInfo>
            {
                [s2] = new("user-1", exp2),
                [s4] = new("user-9", exp4)
            });

        var sut = CreateSut();
        var map = await sut.GetSeatMapAsync(showId, currentUserId: "user-1");

        map.Seats.Should().BeEquivalentTo([
            new SeatMapItemDto(s1, "A", 1, "Available", false, null),
            new SeatMapItemDto(s2, "A", 2, "Held", true, exp2),
            new SeatMapItemDto(s3, "A", 3, "Booked", false, null),
            new SeatMapItemDto(s4, "A", 4, "Held", false, null)
        ]);
    }

    private static List<Guid> CreateOrderedGuids(int count) =>
        Enumerable.Range(0, count).Select(_ => Guid.NewGuid()).OrderBy(g => g).ToList();

    private sealed class StubTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
