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
    public async Task GetSwaggerIndex_Returns200_AndRootRedirectsToSwagger_InDevelopment()
    {
        await using var factory = new SeatHoldApiFactory(
            fixture.SqlServerConnectionString,
            fixture.RedisConnectionString);
        using var client = factory.CreateClient(new() { AllowAutoRedirect = false });

        var rootResponse = await client.GetAsync("/");
        rootResponse.StatusCode.Should().Be(HttpStatusCode.Redirect);
        rootResponse.Headers.Location?.ToString().Should().Be("/swagger/index.html");

        var swaggerUiResponse = await client.GetAsync("/swagger/index.html");
        swaggerUiResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var swaggerJsonResponse = await client.GetAsync("/swagger/v1/swagger.json");
        swaggerJsonResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private sealed record HealthResponse(string Status, string Database, string Redis);
}
