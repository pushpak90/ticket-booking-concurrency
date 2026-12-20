using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using SeatHold.Application.Auth;
using SeatHold.Application.Holds;
using SeatHold.Application.Shows;
using SeatHold.Application.Venues;
using SeatHold.IntegrationTests.Fixtures;

namespace SeatHold.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public sealed class M2HoldsTests(InfrastructureFixture fixture)
{
    [Fact]
    public async Task HoldLifecycle_WithRedis_HandlesHoldConflictReleaseAndExpiry()
    {
        await using var factory = new SeatHoldApiFactory(
            fixture.SqlServerConnectionString,
            fixture.RedisConnectionString,
            holdSeconds: 2);

        await RunHoldLifecycleScenarioAsync(factory);
    }

    [Fact]
    public async Task HoldLifecycle_WithSqlServerFallback_HandlesHoldConflictReleaseAndExpiry()
    {
        await using var factory = new SeatHoldApiFactory(
            fixture.SqlServerConnectionString,
            redisConnectionString: null,
            holdSeconds: 2);

        await RunHoldLifecycleScenarioAsync(factory);
    }

    private static async Task RunHoldLifecycleScenarioAsync(SeatHoldApiFactory factory)
    {
        using var adminClient = factory.CreateClient();
        using var userAClient = factory.CreateClient();
        using var userBClient = factory.CreateClient();

        // Admin creates a venue (4 seats) and a show
        var adminToken = await LoginAsync(adminClient, "admin@seathold.local", "Admin@12345");
        adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var venueRes = await adminClient.PostAsJsonAsync(
            "/api/v1/admin/venues",
            new CreateVenueRequest($"HoldHall-{Guid.NewGuid():N}"[..20], ["A"], 4));
        venueRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var venue = (await venueRes.Content.ReadFromJsonAsync<CreateVenueResponse>())!;

        var showRes = await adminClient.PostAsJsonAsync(
            "/api/v1/admin/shows",
            new CreateShowRequest(venue.Id, "Hold Test Show", DateTime.UtcNow.AddDays(3), 30.00m));
        showRes.StatusCode.Should().Be(HttpStatusCode.Created);
        var show = (await showRes.Content.ReadFromJsonAsync<CreateShowResponse>())!;

        // Register and login two customers
        var tokenA = await RegisterAndLoginCustomerAsync(userAClient);
        var tokenB = await RegisterAndLoginCustomerAsync(userBClient);
        userAClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenA);
        userBClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenB);

        var seatMap = await adminClient.GetFromJsonAsync<SeatMapResponse>($"/api/v1/shows/{show.Id}/seats");
        seatMap!.Seats.Should().HaveCount(4);
        var seatIds = seatMap.Seats.Select(s => s.SeatId).ToList();

        // 1. User A holds seats 0 and 1
        var holdA = await userAClient.PostAsJsonAsync(
            $"/api/v1/shows/{show.Id}/holds",
            new HoldSeatsRequest([seatIds[0], seatIds[1]]));
        holdA.StatusCode.Should().Be(HttpStatusCode.OK);

        // User A sees heldByMe = true with expiry; User B sees heldByMe = false
        var mapForA = await userAClient.GetFromJsonAsync<SeatMapResponse>($"/api/v1/shows/{show.Id}/seats");
        mapForA!.Seats.Single(s => s.SeatId == seatIds[0]).HeldByMe.Should().BeTrue();
        mapForA.Seats.Single(s => s.SeatId == seatIds[0]).HoldExpiresAt.Should().NotBeNull();

        var mapForB = await userBClient.GetFromJsonAsync<SeatMapResponse>($"/api/v1/shows/{show.Id}/seats");
        mapForB!.Seats.Single(s => s.SeatId == seatIds[0]).Status.Should().Be("Held");
        mapForB.Seats.Single(s => s.SeatId == seatIds[0]).HeldByMe.Should().BeFalse();
        mapForB.Seats.Single(s => s.SeatId == seatIds[0]).HoldExpiresAt.Should().BeNull();

        // 2. User B tries overlapping [seat 1, seat 2] -> 409 and seat 2 must NOT remain held
        var holdBConflict = await userBClient.PostAsJsonAsync(
            $"/api/v1/shows/{show.Id}/holds",
            new HoldSeatsRequest([seatIds[1], seatIds[2]]));
        holdBConflict.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var conflictJson = await holdBConflict.Content.ReadFromJsonAsync<JsonElement>();
        conflictJson.GetProperty("unavailableSeatIds").EnumerateArray()
            .Select(e => e.GetGuid())
            .Should().Contain(seatIds[1]);

        var mapAfterConflict = await adminClient.GetFromJsonAsync<SeatMapResponse>($"/api/v1/shows/{show.Id}/seats");
        mapAfterConflict!.Seats.Single(s => s.SeatId == seatIds[2]).Status.Should().Be("Available");

        // 3. User B cannot release User A's hold on seat 0
        await DeleteWithBodyAsync(userBClient, $"/api/v1/shows/{show.Id}/holds", new ReleaseHoldsRequest([seatIds[0]]));
        var mapAfterUnauthorizedRelease = await adminClient.GetFromJsonAsync<SeatMapResponse>($"/api/v1/shows/{show.Id}/seats");
        mapAfterUnauthorizedRelease!.Seats.Single(s => s.SeatId == seatIds[0]).Status.Should().Be("Held");

        // 4. User A can release seat 0
        await DeleteWithBodyAsync(userAClient, $"/api/v1/shows/{show.Id}/holds", new ReleaseHoldsRequest([seatIds[0]]));
        var mapAfterOwnerRelease = await adminClient.GetFromJsonAsync<SeatMapResponse>($"/api/v1/shows/{show.Id}/seats");
        mapAfterOwnerRelease!.Seats.Single(s => s.SeatId == seatIds[0]).Status.Should().Be("Available");
        mapAfterOwnerRelease.Seats.Single(s => s.SeatId == seatIds[1]).Status.Should().Be("Held");

        // 5. Wait past 2s TTL -> seat 1 expires and User B can hold it
        await Task.Delay(TimeSpan.FromSeconds(3));
        var holdBAfterExpiry = await userBClient.PostAsJsonAsync(
            $"/api/v1/shows/{show.Id}/holds",
            new HoldSeatsRequest([seatIds[1]]));
        holdBAfterExpiry.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static async Task DeleteWithBodyAsync<T>(HttpClient client, string url, T body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, url)
        {
            Content = JsonContent.Create(body)
        };
        var response = await client.SendAsync(request);
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private static async Task<string> RegisterAndLoginCustomerAsync(HttpClient client)
    {
        var email = $"cust-{Guid.NewGuid():N}@example.com";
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
