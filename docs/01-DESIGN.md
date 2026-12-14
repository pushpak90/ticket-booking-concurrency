# Design

This document defines the entities, the seat hold lifecycle, booking rules, concurrency control, idempotency, and Redis key conventions. Implement these exactly.

## 1. Domain Model

### Venue
| Field | Type | Notes |
|---|---|---|
| Id | Guid | Primary key |
| Name | string(120) | Required |
| CreatedAt | DateTime (UTC) | |

### Seat (physical seat in a venue)
| Field | Type | Notes |
|---|---|---|
| Id | Guid | Primary key |
| VenueId | Guid | FK to Venue |
| RowLabel | string(5) | e.g. "A" |
| SeatNumber | int | e.g. 12 |
| Unique | | (VenueId, RowLabel, SeatNumber) |

### Show
| Field | Type | Notes |
|---|---|---|
| Id | Guid | Primary key |
| VenueId | Guid | FK to Venue |
| Title | string(200) | Required |
| StartsAt | DateTime (UTC) | Must be in the future when created |
| Price | decimal(10,2) | Price per seat, same for all seats in v1 |
| CreatedAt | DateTime (UTC) | |

### ShowSeat (inventory: one row per seat per show)
| Field | Type | Notes |
|---|---|---|
| Id | Guid | Primary key |
| ShowId | Guid | FK to Show |
| SeatId | Guid | FK to Seat |
| Status | enum (string) | `Available` or `Booked` only. "Held" is stored in Redis, not here. |
| RowVersion | byte[] | Concurrency token. Mark with `[Timestamp]` or `IsRowVersion()` |
| Unique | | (ShowId, SeatId) |

### Booking
| Field | Type | Notes |
|---|---|---|
| Id | Guid | Primary key |
| UserId | string | Identity user id |
| ShowId | Guid | FK to Show |
| Status | enum (string) | `Confirmed` or `Cancelled` |
| TotalAmount | decimal(10,2) | Seats * Price at time of booking |
| CreatedAt | DateTime (UTC) | |
| CancelledAt | DateTime? | |

### BookingSeat
| Field | Type | Notes |
|---|---|---|
| BookingId | Guid | FK to Booking |
| ShowSeatId | Guid | FK to ShowSeat |
| Unique | | (ShowSeatId) where the booking seat is confirmed (`IsConfirmed = 1`). Enforced with a filtered unique index in SQL Server. |

The filtered unique index is the second safety net against double-booking. If the `Status` check in code is ever wrong, the database still rejects the second confirmed booking.

### IdempotencyRecord
| Field | Type | Notes |
|---|---|---|
| Id | Guid | Primary key |
| UserId | string | Scope keys per user |
| Key | string(100) | From the `Idempotency-Key` header |
| RequestHash | string(64) | SHA-256 of the normalized request body |
| Status | enum (string) | `InProgress` or `Completed` |
| ResponseStatusCode | int? | Stored once completed |
| ResponseBody | text? | Stored once completed |
| CreatedAt | DateTime (UTC) | |
| Unique | | (UserId, Key) |

## 2. Seat Hold Lifecycle

Holds are temporary and live in Redis when `ConnectionStrings:Redis` is configured, or fall back automatically to a SQL Server `SeatHolds` table when Redis is omitted.

```
Available --(POST /holds, Redis SET NX succeeds)--> Held (by user, TTL = HoldMinutes)
Held      --(POST /bookings, hold owned by user)-->  Booked (DB), Redis hold deleted
Held      --(DELETE /holds)-----------------------> Available (Redis hold deleted)
Held      --(TTL expires)-------------------------> Available (Redis removes key automatically)
Booked    --(POST /bookings/{id}/cancel)----------> Available (DB status updated, BookingSeat removed)
```

### Hold Rules
- A hold request contains 1 to `MaxSeatsPerRequest` seat IDs for a single show.
- The request is all-or-nothing. Acquire seats in a consistent sorted order (by seat ID) to avoid deadlocks in cases where multiple locks are involved.
- If any seat cannot be acquired, release every seat this request acquired, then return `409 Conflict` listing the unavailable seats.
- A seat cannot be held if its `ShowSeat.Status` is `Booked`. Check this before attempting the Redis lock, and return `409` if booked.
- A user can hold seats that are not yet held by anyone. A user cannot take a hold that belongs to another user.
- Holds expire automatically after `Booking:HoldMinutes`.

### Hold Confirmation Rules
- A booking can only include seats the caller currently holds in Redis.
- If a hold has expired, the booking fails with `409` and the seats are listed.

## 3. Redis Conventions

| Purpose | Key pattern | Value | TTL |
|---|---|---|---|
| Seat hold | `hold:{showId}:{seatId}` | `{userId}` | `HoldMinutes` |

- Acquire with `SET key value NX EX seconds`.
- Release only if the caller owns the hold. Use a Lua script to compare-and-delete atomically, so one user cannot release another user's hold:

```lua
if redis.call("GET", KEYS[1]) == ARGV[1] then
  return redis.call("DEL", KEYS[1])
else
  return 0
end
```

- Do not store any other data in Redis for v1.

## 4. Booking Flow (Concurrency-Safe)

When `POST /bookings` is called with a valid `Idempotency-Key`:

1. Check idempotency (Section 5). If a completed record matches, return the stored response.
2. Verify the caller holds every requested seat in Redis (`GET hold:{showId}:{seatId}` equals the caller's user ID). If any check fails, return `409`.
3. Start a database transaction.
4. Insert the `Booking` with status `Confirmed` and compute `TotalAmount`.
5. For each seat, run a conditional update:
   ```sql
   UPDATE ShowSeats SET Status = 'Booked'
   WHERE ShowId = @showId AND SeatId = @seatId AND Status = 'Available' AND RowVersion = @rv
   ```
   In EF Core, set `Status = Booked` on a tracked entity loaded with its `RowVersion`. A `DbUpdateConcurrencyException` or zero rows affected means another request won the race. Roll back and return `409`.
6. Insert one `BookingSeat` row per seat.
7. Commit. If the unique index on `BookingSeat.ShowSeatId` is violated, treat it as a conflict and return `409`.
8. After commit, delete the Redis holds (best effort). If this fails, the TTL will clean up. The database is the source of truth for bookings, so no double-booking can occur.
9. Mark the idempotency record `Completed` and store the response.

### Why Both Redis and the Database?
- Redis prevents two users from holding the same seat at the same moment.
- The database guarantees that only one booking can succeed, even if a hold expired and was re-acquired between steps 2 and 5.

## 5. Idempotency

Applies to `POST /bookings`. The header `Idempotency-Key` is required, 1 to 100 characters.

| Situation | Behavior |
|---|---|
| No record for (UserId, Key) | Insert record with `InProgress` and the request hash. Process the request. |
| Record `Completed`, same hash | Return the stored status code and body. Do not reprocess. |
| Record `Completed`, different hash | `422 Unprocessable Entity`: key reused with a different request. |
| Record `InProgress`, younger than 60 seconds | `409 Conflict`: request already in progress. |
| Record `InProgress`, older than 60 seconds | Treat as abandoned. Delete it and process as new. |

- The request hash is the SHA-256 of the JSON body with properties in a fixed order.
- Records are kept for `Idempotency:RetentionHours`, then deleted by the cleanup worker.
- Idempotency only covers `POST /bookings`. Hold requests are naturally idempotent for the same user.

## 6. Authorization

| Endpoint group | Roles |
|---|---|
| Register, login | Anonymous |
| Browse shows, seat map | Anonymous or any authenticated user |
| Holds, bookings | `Customer` |
| Create venues and shows | `Admin` |

- Customers can only view and cancel their own bookings. Return `404` (not `403`) for other users' bookings, so IDs are not leaked.
- Seed one admin account and one customer account in development.

## 7. Cleanup Worker

A `BackgroundService` runs every 10 minutes and:

1. Deletes `IdempotencyRecord` rows older than `Idempotency:RetentionHours`.
2. Deletes `InProgress` idempotency records older than 60 seconds (abandoned requests).
3. Logs the number of rows removed.

Holds are not cleaned by the worker. Redis TTL handles them.

## 8. Error Handling

- All errors use ProblemDetails (`application/problem+json`).
- Validation errors return `400` with an `errors` dictionary.
- Conflicts return `409` with an extension field `unavailableSeatIds` when relevant.
- Unexpected errors return `500` with no internal details in the response. Log the full exception with Serilog.

## 9. Logging

Use Serilog with structured fields. Always include `UserId`, `ShowId`, and `BookingId` where relevant. Never log passwords, tokens, or full request bodies.
