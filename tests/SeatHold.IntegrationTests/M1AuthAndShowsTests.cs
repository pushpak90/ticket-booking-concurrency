using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SeatHold.Application.Auth;
using SeatHold.Application.Common.Models;
using SeatHold.Application.Shows;
using SeatHold.Application.Venues;
using SeatHold.Domain.Enums;
using SeatHold.Infrastructure.Persistence;
using SeatHold.IntegrationTests.Fixtures;

namespace SeatHold.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public sealed class M1AuthAndShowsTests(InfrastructureFixture fixture)
{
    [Fact]
    public async Task Register_CreatesCustomer_AndReturns201()
    {
        await using var factory = new SeatHoldApiFactory(
            fixture.SqlServerConnectionString,
            fixture.RedisConnectionString);
        using var client = factory.CreateClient();

        var email = $"user-{Guid.NewGuid():N}@example.com";
        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterRequest(email, "Passw0rd!", "Ana"));

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var body = await response.Content.ReadFromJsonAsync<RegisterResponse>();
        body.Should().NotBeNull();
        body!.Email.Should().Be(email);
        body.UserId.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Register_WithDuplicateEmail_Returns409()
    {
        await using var factory = new SeatHoldApiFactory(
            fixture.SqlServerConnectionString,
            fixture.RedisConnectionString);
        using var client = factory.CreateClient();

        var email = $"dup-{Guid.NewGuid():N}@example.com";
        var first = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterRequest(email, "Passw0rd!", "Ana"));
        first.StatusCode.Should().Be(HttpStatusCode.Created);

        var second = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterRequest(email, "Passw0rd!", "Ana"));

        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Login_WithValidAndInvalidCredentials_Returns200And401()
    {
        await using var factory = new SeatHoldApiFactory(
            fixture.SqlServerConnectionString,
            fixture.RedisConnectionString);
        using var client = factory.CreateClient();

        var email = $"login-{Guid.NewGuid():N}@example.com";
        await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterRequest(email, "Passw0rd!", "Ana"));

        var valid = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest(email, "Passw0rd!"));

        valid.StatusCode.Should().Be(HttpStatusCode.OK);
        var loginBody = await valid.Content.ReadFromJsonAsync<LoginResponse>();
        loginBody.Should().NotBeNull();
        loginBody!.AccessToken.Should().NotBeNullOrWhiteSpace();

        var wrongPassword = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest(email, "WrongPass1!"));

        wrongPassword.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CreateShow_AsAdmin_CreatesShowWithAvailableSeats_AndCustomerGets403()
    {
        await using var factory = new SeatHoldApiFactory(
            fixture.SqlServerConnectionString,
            fixture.RedisConnectionString);
        using var client = factory.CreateClient();

        var adminLogin = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("admin@seathold.local", "Admin@12345"));
        adminLogin.StatusCode.Should().Be(HttpStatusCode.OK);
        var adminToken = (await adminLogin.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken;

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var venueResponse = await client.PostAsJsonAsync(
            "/api/v1/admin/venues",
            new CreateVenueRequest($"Hall-{Guid.NewGuid():N}"[..20], ["A", "B", "C"], 10));
        venueResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var venue = (await venueResponse.Content.ReadFromJsonAsync<CreateVenueResponse>())!;
        venue.SeatCount.Should().Be(30);

        var showResponse = await client.PostAsJsonAsync(
            "/api/v1/admin/shows",
            new CreateShowRequest(venue.Id, "Evening Concert", DateTime.UtcNow.AddDays(7), 25.00m));
        showResponse.StatusCode.Should().Be(HttpStatusCode.Created);
        var show = (await showResponse.Content.ReadFromJsonAsync<CreateShowResponse>())!;
        show.SeatCount.Should().Be(30);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<SeatHoldDbContext>();
            var showSeats = await db.ShowSeats
                .Where(ss => ss.ShowId == show.Id)
                .ToListAsync();
            showSeats.Should().HaveCount(30);
            showSeats.Should().OnlyContain(ss => ss.Status == ShowSeatStatus.Available);
        }

        // Verify anonymous GET /shows returns the created show
        client.DefaultRequestHeaders.Authorization = null;
        var listResponse = await client.GetAsync("/api/v1/shows?pageNumber=1&pageSize=20");
        listResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var paged = (await listResponse.Content.ReadFromJsonAsync<PagedResponse<ShowListItemDto>>())!;
        paged.Items.Should().Contain(s => s.Id == show.Id);

        // Verify customer gets 403 on admin show creation
        var customerLogin = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("customer@seathold.local", "Customer@12345"));
        customerLogin.StatusCode.Should().Be(HttpStatusCode.OK);
        var customerToken = (await customerLogin.Content.ReadFromJsonAsync<LoginResponse>())!.AccessToken;

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", customerToken);
        var forbidden = await client.PostAsJsonAsync(
            "/api/v1/admin/shows",
            new CreateShowRequest(venue.Id, "Unauthorized Show", DateTime.UtcNow.AddDays(7), 25.00m));
        forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
