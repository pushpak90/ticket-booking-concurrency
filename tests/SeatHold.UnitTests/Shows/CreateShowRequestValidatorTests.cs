using FluentAssertions;
using SeatHold.Application.Shows;

namespace SeatHold.UnitTests.Shows;

public sealed class CreateShowRequestValidatorTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly CreateShowRequestValidator _validator = new(new StubTimeProvider(FixedNow));

    [Fact]
    public void Validate_Passes_WhenRequestIsValid()
    {
        var request = new CreateShowRequest(
            Guid.NewGuid(),
            "Evening Concert",
            FixedNow.UtcDateTime.AddHours(2),
            25.00m);

        var result = _validator.Validate(request);

        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_Fails_WhenStartsAtIsInThePast()
    {
        var request = new CreateShowRequest(
            Guid.NewGuid(),
            "Past Concert",
            FixedNow.UtcDateTime.AddMinutes(-5),
            25.00m);

        var result = _validator.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateShowRequest.StartsAt));
    }

    [Fact]
    public void Validate_Fails_WhenStartsAtEqualsNow()
    {
        var request = new CreateShowRequest(
            Guid.NewGuid(),
            "Immediate Concert",
            FixedNow.UtcDateTime,
            25.00m);

        var result = _validator.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateShowRequest.StartsAt));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void Validate_Fails_WhenPriceIsNotPositive(decimal price)
    {
        var request = new CreateShowRequest(
            Guid.NewGuid(),
            "Evening Concert",
            FixedNow.UtcDateTime.AddHours(1),
            price);

        var result = _validator.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateShowRequest.Price));
    }

    [Fact]
    public void Validate_Fails_WhenTitleIsEmpty()
    {
        var request = new CreateShowRequest(
            Guid.NewGuid(),
            "",
            FixedNow.UtcDateTime.AddHours(1),
            25.00m);

        var result = _validator.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateShowRequest.Title));
    }

    [Fact]
    public void Validate_Fails_WhenVenueIdIsEmpty()
    {
        var request = new CreateShowRequest(
            Guid.Empty,
            "Evening Concert",
            FixedNow.UtcDateTime.AddHours(1),
            25.00m);

        var result = _validator.Validate(request);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == nameof(CreateShowRequest.VenueId));
    }

    private sealed class StubTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
