using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SeatHold.Domain.Entities;

namespace SeatHold.Infrastructure.Persistence.Configurations;

internal sealed class BookingSeatConfiguration : IEntityTypeConfiguration<BookingSeat>
{
    public void Configure(EntityTypeBuilder<BookingSeat> builder)
    {
        builder.ToTable("BookingSeats");

        builder.HasKey(bs => new { bs.BookingId, bs.ShowSeatId });

        builder.Property(bs => bs.IsConfirmed)
            .IsRequired();

        builder.HasIndex(bs => bs.ShowSeatId)
            .IsUnique()
            .HasFilter("[IsConfirmed] = 1")
            .HasDatabaseName("IX_BookingSeats_ShowSeatId_Confirmed");

        builder.HasOne(bs => bs.Booking)
            .WithMany(b => b.BookingSeats)
            .HasForeignKey(bs => bs.BookingId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(bs => bs.ShowSeat)
            .WithMany()
            .HasForeignKey(bs => bs.ShowSeatId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
