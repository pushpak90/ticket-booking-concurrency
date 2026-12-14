using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SeatHold.Domain.Entities;

namespace SeatHold.Infrastructure.Persistence.Configurations;

internal sealed class ShowSeatConfiguration : IEntityTypeConfiguration<ShowSeat>
{
    public void Configure(EntityTypeBuilder<ShowSeat> builder)
    {
        builder.ToTable("ShowSeats");

        builder.HasKey(ss => ss.Id);

        builder.Property(ss => ss.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(ss => ss.RowVersion)
            .IsRowVersion()
            .IsRequired();

        builder.HasIndex(ss => new { ss.ShowId, ss.SeatId })
            .IsUnique();

        builder.HasOne(ss => ss.Show)
            .WithMany(s => s.ShowSeats)
            .HasForeignKey(ss => ss.ShowId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(ss => ss.Seat)
            .WithMany()
            .HasForeignKey(ss => ss.SeatId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
