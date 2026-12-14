using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SeatHold.Infrastructure.Persistence;

/// <summary>
/// Design-time factory used by EF Core tooling (<c>dotnet ef</c>) without booting the API host.
/// </summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<SeatHoldDbContext>
{
    public SeatHoldDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<SeatHoldDbContext>();
        optionsBuilder.UseSqlServer(
            "Server=localhost,1433;Database=SeatHold;User Id=sa;Password=SeatHold_Dev123!;TrustServerCertificate=True");

        return new SeatHoldDbContext(optionsBuilder.Options);
    }
}
