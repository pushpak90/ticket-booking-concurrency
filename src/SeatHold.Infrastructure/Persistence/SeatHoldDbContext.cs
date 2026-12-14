using Microsoft.EntityFrameworkCore;

namespace SeatHold.Infrastructure.Persistence;

/// <summary>
/// Entity Framework Core database context for SeatHold.
/// </summary>
public sealed class SeatHoldDbContext(DbContextOptions<SeatHoldDbContext> options) : DbContext(options)
{
}
