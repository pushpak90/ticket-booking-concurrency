using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SeatHold.Domain.Entities;

namespace SeatHold.Infrastructure.Persistence.Configurations;

internal sealed class SeatConfiguration : IEntityTypeConfiguration<Seat>
{
    public void Configure(EntityTypeBuilder<Seat> builder)
    {
        builder.ToTable("Seats");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.RowLabel)
            .HasMaxLength(5)
            .IsRequired();

        builder.Property(s => s.SeatNumber)
            .IsRequired();

        builder.HasIndex(s => new { s.VenueId, s.RowLabel, s.SeatNumber })
            .IsUnique();

        builder.HasOne(s => s.Venue)
            .WithMany(v => v.Seats)
            .HasForeignKey(s => s.VenueId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
