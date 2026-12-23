using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SeatHold.Application.Bookings;
using SeatHold.Application.Common.Exceptions;
using SeatHold.Application.Common.Models;
using SeatHold.Domain.Entities;
using SeatHold.Domain.Enums;

namespace SeatHold.Infrastructure.Persistence.Repositories;

internal sealed class BookingRepository(SeatHoldDbContext dbContext) : IBookingRepository
{
    public Task<ShowBookingMeta?> GetShowMetaAsync(
        Guid showId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Shows
            .AsNoTracking()
            .Where(s => s.Id == showId)
            .Select(s => new ShowBookingMeta(s.Id, s.Price))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<BookingSeatLookup>> GetShowSeatLookupsAsync(
        Guid showId,
        IReadOnlyList<Guid> seatIds,
        CancellationToken cancellationToken = default)
    {
        if (seatIds.Count == 0)
        {
            return Array.Empty<BookingSeatLookup>();
        }

        return await dbContext.ShowSeats
            .AsNoTracking()
            .Where(ss => ss.ShowId == showId && seatIds.Contains(ss.SeatId))
            .Select(ss => new BookingSeatLookup(
                ss.Id,
                ss.SeatId,
                ss.Seat!.RowLabel,
                ss.Seat.SeatNumber,
                ss.Status))
            .ToListAsync(cancellationToken);
    }

    public async Task<BookingResponse> ConfirmBookingAsync(
        string userId,
        Guid showId,
        decimal unitPrice,
        IReadOnlyList<Guid> sortedSeatIds,
        DateTime createdAtUtc,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var showSeats = await dbContext.ShowSeats
            .Include(ss => ss.Seat)
            .Where(ss => ss.ShowId == showId && sortedSeatIds.Contains(ss.SeatId))
            .OrderBy(ss => ss.SeatId)
            .ToListAsync(cancellationToken);

        if (showSeats.Count != sortedSeatIds.Count)
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new BadRequestException("Unknown seat", "One or more seats do not exist for this show.");
        }

        var unavailableSeatIds = showSeats
            .Where(ss => ss.Status != ShowSeatStatus.Available)
            .Select(ss => ss.SeatId)
            .ToList();

        if (unavailableSeatIds.Count > 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new ConflictException(
                "Seats unavailable",
                "One or more seats are already booked.",
                unavailableSeatIds);
        }

        var booking = Booking.CreateConfirmed(
            userId,
            showId,
            unitPrice * showSeats.Count,
            createdAtUtc);

        await dbContext.Bookings.AddAsync(booking, cancellationToken);

        foreach (var showSeat in showSeats)
        {
            showSeat.MarkBooked();
            var bookingSeat = BookingSeat.CreateConfirmed(booking.Id, showSeat.Id);
            await dbContext.BookingSeats.AddAsync(bookingSeat, cancellationToken);
        }

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new ConflictException(
                "Seats unavailable",
                "One or more seats were booked by another request.",
                sortedSeatIds);
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new ConflictException(
                "Seats unavailable",
                "One or more seats are already booked.",
                sortedSeatIds);
        }

        var seats = showSeats
            .OrderBy(ss => ss.Seat!.RowLabel)
            .ThenBy(ss => ss.Seat!.SeatNumber)
            .Select(ss => new BookingSeatDto(ss.SeatId, ss.Seat!.RowLabel, ss.Seat.SeatNumber))
            .ToList();

        return new BookingResponse(
            booking.Id,
            booking.ShowId,
            booking.Status.ToString(),
            booking.TotalAmount,
            seats,
            booking.CreatedAt);
    }

    public async Task<PagedResponse<BookingResponse>> GetByUserPagedAsync(
        string userId,
        int pageNumber,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Bookings
            .AsNoTracking()
            .Where(b => b.UserId == userId)
            .OrderByDescending(b => b.CreatedAt)
            .ThenByDescending(b => b.Id);

        var totalCount = await query.CountAsync(cancellationToken);
        var totalPages = totalCount == 0
            ? 0
            : (int)Math.Ceiling(totalCount / (double)pageSize);

        var rows = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Select(b => new
            {
                b.Id,
                b.ShowId,
                b.Status,
                b.TotalAmount,
                b.CreatedAt,
                Seats = b.BookingSeats
                    .OrderBy(bs => bs.ShowSeat!.Seat!.RowLabel)
                    .ThenBy(bs => bs.ShowSeat!.Seat!.SeatNumber)
                    .Select(bs => new BookingSeatDto(
                        bs.ShowSeat!.SeatId,
                        bs.ShowSeat.Seat!.RowLabel,
                        bs.ShowSeat.Seat.SeatNumber))
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(b => new BookingResponse(
                b.Id,
                b.ShowId,
                b.Status.ToString(),
                b.TotalAmount,
                b.Seats,
                b.CreatedAt))
            .ToList();

        return new PagedResponse<BookingResponse>(items, totalCount, pageNumber, pageSize, totalPages);
    }

    public async Task<BookingResponse?> GetByIdForUserAsync(
        string userId,
        Guid bookingId,
        CancellationToken cancellationToken = default)
    {
        var row = await dbContext.Bookings
            .AsNoTracking()
            .Where(b => b.Id == bookingId && b.UserId == userId)
            .Select(b => new
            {
                b.Id,
                b.ShowId,
                b.Status,
                b.TotalAmount,
                b.CreatedAt,
                Seats = b.BookingSeats
                    .OrderBy(bs => bs.ShowSeat!.Seat!.RowLabel)
                    .ThenBy(bs => bs.ShowSeat!.Seat!.SeatNumber)
                    .Select(bs => new BookingSeatDto(
                        bs.ShowSeat!.SeatId,
                        bs.ShowSeat.Seat!.RowLabel,
                        bs.ShowSeat.Seat.SeatNumber))
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        return row is null
            ? null
            : new BookingResponse(
                row.Id,
                row.ShowId,
                row.Status.ToString(),
                row.TotalAmount,
                row.Seats,
                row.CreatedAt);
    }

    public async Task<BookingResponse> CancelForUserAsync(
        string userId,
        Guid bookingId,
        DateTime cancelledAtUtc,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var booking = await dbContext.Bookings
            .Include(b => b.BookingSeats)
                .ThenInclude(bs => bs.ShowSeat)
                    .ThenInclude(ss => ss!.Seat)
            .FirstOrDefaultAsync(b => b.Id == bookingId && b.UserId == userId, cancellationToken);

        if (booking is null)
        {
            throw new NotFoundException($"Booking '{bookingId}' was not found.");
        }

        if (booking.Status == BookingStatus.Cancelled)
        {
            throw new ConflictException(
                "Booking already cancelled",
                $"Booking '{bookingId}' has already been cancelled.");
        }

        var freedSeats = booking.BookingSeats
            .OrderBy(bs => bs.ShowSeat!.Seat!.RowLabel)
            .ThenBy(bs => bs.ShowSeat!.Seat!.SeatNumber)
            .Select(bs => new BookingSeatDto(
                bs.ShowSeat!.SeatId,
                bs.ShowSeat.Seat!.RowLabel,
                bs.ShowSeat.Seat.SeatNumber))
            .ToList();

        booking.Cancel(cancelledAtUtc);

        foreach (var bookingSeat in booking.BookingSeats)
        {
            bookingSeat.ShowSeat!.MarkAvailable();
        }

        dbContext.BookingSeats.RemoveRange(booking.BookingSeats);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new ConflictException(
                "Booking conflict",
                "The booking state changed concurrently. Please retry.");
        }

        return new BookingResponse(
            booking.Id,
            booking.ShowId,
            booking.Status.ToString(),
            booking.TotalAmount,
            freedSeats,
            booking.CreatedAt);
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException exception) =>
        exception.InnerException is SqlException { Number: 2601 or 2627 };
}
