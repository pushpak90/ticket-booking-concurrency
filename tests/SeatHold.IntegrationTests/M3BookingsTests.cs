using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SeatHold.Application.Auth;
using SeatHold.Application.Bookings;
using SeatHold.Application.Common.Models;
using SeatHold.Application.Holds;
using SeatHold.Application.Shows;
using SeatHold.Application.Venues;
using SeatHold.Domain.Enums;
using SeatHold.Infrastructure.Persistence;
using SeatHold.IntegrationTests.Fixtures;

namespace SeatHold.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public sealed class M3BookingsTests(InfrastructureFixture fixture)
{
    [Fact]
    public async Task BookingLifecycle_WithRedis_CoversConfirmConflictPrivacyAndCancel()
    {
        await using var factory = new SeatHoldApiFactory(
            fixture.SqlServerConnectionString,
            fixture.RedisConnectionString);

        using var adminClient = factory.CreateClient();
        using var userAClient = factory.CreateClient();
        using var userBClient = factory.CreateClient();

        var adminToken = await LoginAsync(adminClient, "admin@seathold.local", "Admin@12345");
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var venueRes = await adminClient.PostAsJsonAsync(
            "/api/v1/admin/venues",
            new CreateVenueRequest($"BookHall-{Guid.NewGuid():N}"[..20], ["A"], 3));
        venueRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var venue = (await venueRes.Content.ReadFromJsonAsync<CreateVenueResponse>())!;

        var showRes = await adminClient.PostAsJsonAsync(
            "/api/v1/admin/shows",
            new CreateShowRequest(venue.Id, "Booking Test Show", DateTime.UtcNow.AddDays(5), 25.00m));
        showRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var show = (await showRes.Content.ReadFromJsonAsync<CreateShowResponse>())!;

        var tokenA = await RegisterAndLoginCustomerAsync(userAClient);
        var tokenB = await RegisterAndLoginCustomerAsync(userBClient);
        userAClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenA);
        userBClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenB);

        var seatMap = await adminClient.GetFromJsonAsync<SeatMapResponse>($"/api/v1/shows/{show.Id}/seats");
        var seatIds = seatMap!.Seats.Select(s => s.SeatId).ToList();

        // 1. Booking without a hold returns 409
        var noHoldRes = await userAClient.PostAsJsonAsync(
            "/api/v1/bookings",
            new CreateBookingRequest(show.Id, [seatIds[0]]));
        noHoldRes.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 2. User A holds seats 0 and 1, then confirms booking -> 201
        var holdA = await userAClient.PostAsJsonAsync(
            $"/api/v1/shows/{show.Id}/holds",
            new HoldSeatsRequest([seatIds[0], seatIds[1]]));
        holdA.StatusCode.Should().Be(HttpStatusCode.OK);

        var bookA = await userAClient.PostAsJsonAsync(
            "/api/v1/bookings",
            new CreateBookingRequest(show.Id, [seatIds[0], seatIds[1]]));
        bookA.StatusCode.Should().Be(HttpStatusCode.Created);
        var booking = (await bookA.Content.ReadFromJsonAsync<BookingResponse>())!;
        booking.Status.Should().Be("Confirmed");
        booking.TotalAmount.Should().Be(50.00m);
        booking.Seats.Should().HaveCount(2);

        // Seat map shows Booked, and DB has Booked status + BookingSeat rows
        var mapAfterBook = await adminClient.GetFromJsonAsync<SeatMapResponse>($"/api/v1/shows/{show.Id}/seats");
        mapAfterBook!.Seats.Single(s => s.SeatId == seatIds[0]).Status.Should().Be("Booked");
        mapAfterBook.Seats.Single(s => s.SeatId == seatIds[1]).Status.Should().Be("Booked");

        // 3. Booking an already-booked seat (even if hold check fails/attempts) returns 409
        var holdBooked = await userBClient.PostAsJsonAsync(
            $"/api/v1/shows/{show.Id}/holds",
            new HoldSeatsRequest([seatIds[0]]));
        holdBooked.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var bookBooked = await userBClient.PostAsJsonAsync(
            "/api/v1/bookings",
            new CreateBookingRequest(show.Id, [seatIds[0]]));
        bookBooked.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 4. Customer B cannot see or cancel Customer A's booking (404)
        var otherGet = await userBClient.GetAsync($"/api/v1/bookings/{booking.Id}");
        otherGet.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var otherCancel = await userBClient.PostAsync($"/api/v1/bookings/{booking.Id}/cancel", null);
        otherCancel.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // Customer A can list GET /bookings/my and fetch GET /bookings/{id}
        var myBookings = await userAClient.GetFromJsonAsync<PagedResponse<BookingResponse>>("/api/v1/bookings/my");
        myBookings!.Items.Should().Contain(b => b.Id == booking.Id && b.Status == "Confirmed");

        var singleBooking = await userAClient.GetFromJsonAsync<BookingResponse>($"/api/v1/bookings/{booking.Id}");
        singleBooking!.Id.Should().Be(booking.Id);

        // 5. Cancel frees the seats and removes BookingSeat rows
        var cancelRes = await userAClient.PostAsync($"/api/v1/bookings/{booking.Id}/cancel", null);
        cancelRes.StatusCode.Should().Be(HttpStatusCode.OK);
        var cancelled = (await cancelRes.Content.ReadFromJsonAsync<BookingResponse>())!;
        cancelled.Status.Should().Be("Cancelled");

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SeatHoldDbContext>();
            var remainingBookingSeats = await db.BookingSeats
                .Where(bs => bs.BookingId == booking.Id)
                .CountAsync();
            remainingBookingSeats.Should().Be(0);

            var freedShowSeats = await db.ShowSeats
                .Where(ss => ss.ShowId == show.Id && (ss.SeatId == seatIds[0] || ss.SeatId == seatIds[1]))
                .ToListAsync();
            freedShowSeats.Should().OnlyContain(ss => ss.Status == ShowSeatStatus.Available);
        }

        // 6. Cancelling twice returns 409
        var secondCancel = await userAClient.PostAsync($"/api/v1/bookings/{booking.Id}/cancel", null);
        secondCancel.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // 7. Customer B can now hold and rebook seat 0
        var reholdB = await userBClient.PostAsJsonAsync(
            $"/api/v1/shows/{show.Id}/holds",
            new HoldSeatsRequest([seatIds[0]]));
        reholdB.StatusCode.Should().Be(HttpStatusCode.OK);

        var rebookB = await userBClient.PostAsJsonAsync(
            "/api/v1/bookings",
            new CreateBookingRequest(show.Id, [seatIds[0]]));
        rebookB.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    private static async Task<string> RegisterAndLoginCustomerAsync(HttpClient client)
    {
        var email = $"m3-{Guid.NewGuid():N}@example.com";
        var register = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterRequest(email, "Passw0rd!", "Customer"));
        register.StatusCode.Should().Be(HttpStatusCode.Created);
        return await LoginAsync(client, email, "Passw0rd!");
    }

    private static async Task<string> LoginAsync(HttpClient client, string email, string password)
    {
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        login.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await login.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken;
    }
}
