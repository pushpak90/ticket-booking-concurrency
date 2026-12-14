using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SeatHold.Domain.Entities;

namespace SeatHold.Infrastructure.Persistence.Configurations;

internal sealed class ShowConfiguration : IEntityTypeConfiguration<Show>
{
    public void Configure(EntityTypeBuilder<Show> builder)
    {
        builder.ToTable("Shows");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.Title)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(s => s.StartsAt)
            .IsRequired();

        builder.Property(s => s.Price)
            .HasPrecision(10, 2)
            .IsRequired();

        builder.Property(s => s.CreatedAt)
            .IsRequired();

        builder.HasIndex(s => s.StartsAt);

        builder.HasOne(s => s.Venue)
            .WithMany(v => v.Shows)
            .HasForeignKey(s => s.VenueId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
