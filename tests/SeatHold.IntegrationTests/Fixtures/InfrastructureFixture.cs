using Microsoft.EntityFrameworkCore;
using SeatHold.Infrastructure.Persistence;
using Testcontainers.MsSql;
using Testcontainers.Redis;

namespace SeatHold.IntegrationTests.Fixtures;

/// <summary>
/// Shared SQL Server and Redis containers for the integration test collection.
/// </summary>
public sealed class InfrastructureFixture : IAsyncLifetime
{
    public MsSqlContainer MsSql { get; } = new MsSqlBuilder()
        .WithImage("mcr.microsoft.com/mssql/server:2022-latest")
        .Build();

    public RedisContainer Redis { get; } = new RedisBuilder()
        .WithImage("redis:7-alpine")
        .Build();

    public string SqlServerConnectionString => MsSql.GetConnectionString();
    public string RedisConnectionString => Redis.GetConnectionString();

    public async Task InitializeAsync()
    {
        await Task.WhenAll(MsSql.StartAsync(), Redis.StartAsync());

        var options = new DbContextOptionsBuilder<SeatHoldDbContext>()
            .UseSqlServer(SqlServerConnectionString)
            .Options;

        await using var dbContext = new SeatHoldDbContext(options);
        await dbContext.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await Task.WhenAll(MsSql.DisposeAsync().AsTask(), Redis.DisposeAsync().AsTask());
    }
}

[CollectionDefinition(Name)]
public sealed class IntegrationTestCollection : ICollectionFixture<InfrastructureFixture>
{
    public const string Name = "Integration";
}
