using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using SeatHold.IntegrationTests.Fixtures;

namespace SeatHold.IntegrationTests;

[Collection(IntegrationTestCollection.Name)]
public sealed class HealthEndpointTests(InfrastructureFixture fixture)
{
    [Fact]
    public async Task GetHealth_Returns200AndHealthy_WhenDependenciesAreUp()
    {
        await using var factory = new SeatHoldApiFactory(
            fixture.SqlServerConnectionString,
            fixture.RedisConnectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<HealthResponse>();
        body.Should().NotBeNull();
        body!.Status.Should().Be("Healthy");
        body.Database.Should().Be("Healthy");
        body.Redis.Should().Be("Healthy");
    }

    [Fact]
    public async Task GetHealth_Returns200WithNotConfiguredRedis_WhenRedisIsOmitted()
    {
        await using var factory = new SeatHoldApiFactory(
            fixture.SqlServerConnectionString,
            redisConnectionString: null);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<HealthResponse>();
        body.Should().NotBeNull();
        body!.Status.Should().Be("Healthy");
        body.Database.Should().Be("Healthy");
        body.Redis.Should().Be("NotConfigured");
    }

    [Fact]
    public async Task GetSwaggerJson_Returns200_InDevelopment()
    {
        await using var factory = new SeatHoldApiFactory(
            fixture.SqlServerConnectionString,
            fixture.RedisConnectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/swagger/v1/swagger.json");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private sealed record HealthResponse(string Status, string Database, string Redis);
}
