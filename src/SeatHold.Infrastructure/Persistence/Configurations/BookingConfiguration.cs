using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SeatHold.Domain.Entities;

namespace SeatHold.Infrastructure.Persistence.Configurations;

internal sealed class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> builder)
    {
        builder.ToTable("Bookings");

        builder.HasKey(b => b.Id);

        builder.Property(b => b.UserId)
            .HasMaxLength(450)
            .IsRequired();

        builder.Property(b => b.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(b => b.TotalAmount)
            .HasPrecision(10, 2)
            .IsRequired();

        builder.Property(b => b.CreatedAt)
            .IsRequired();

        builder.HasIndex(b => new { b.UserId, b.CreatedAt });

        builder.HasOne(b => b.Show)
            .WithMany()
            .HasForeignKey(b => b.ShowId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
