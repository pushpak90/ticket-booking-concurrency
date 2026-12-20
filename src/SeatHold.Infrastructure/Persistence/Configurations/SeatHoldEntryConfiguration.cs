using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SeatHold.Infrastructure.Holds;

namespace SeatHold.Infrastructure.Persistence.Configurations;

internal sealed class SeatHoldEntryConfiguration : IEntityTypeConfiguration<SeatHoldEntry>
{
    public void Configure(EntityTypeBuilder<SeatHoldEntry> builder)
    {
        builder.ToTable("SeatHolds");

        builder.HasKey(h => h.Id);

        builder.Property(h => h.UserId)
            .HasMaxLength(450)
            .IsRequired();

        builder.Property(h => h.ExpiresAt)
            .IsRequired();

        builder.HasIndex(h => new { h.ShowId, h.SeatId })
            .IsUnique();

        builder.HasIndex(h => h.ExpiresAt);
    }
}
