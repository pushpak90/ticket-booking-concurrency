namespace SeatHold.Application.Common.Models;

/// <summary>
/// Standard paged response envelope for list endpoints.
/// </summary>
public sealed record PagedResponse<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int PageNumber,
    int PageSize,
    int TotalPages);
