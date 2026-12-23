# Decisions Log

Record every non-trivial decision here before or as you implement it. Use this format:

## DXXX: Short title
- **Date:**
- **Context:** Why a decision was needed.
- **Options considered:** The alternatives.
- **Decision:** What was chosen.
- **Consequences:** Trade-offs accepted.

---

## D001: Holds in Redis, confirmed bookings in PostgreSQL
- **Context:** Holds are short-lived and need automatic expiry. Bookings must be durable.
- **Options considered:** (a) Holds in the database with an expiry column and a worker; (b) Holds in Redis with TTL; (c) Everything in the database with row locks.
- **Decision:** (b). Redis `SET NX EX` gives atomic acquisition and automatic expiry with no cleanup job.
- **Consequences:** Two stores to keep consistent. Mitigated because the database is the source of truth for bookings, and a unique constraint blocks double-booking even if Redis misbehaves.

## D002: Two layers of double-booking protection
- **Context:** Redis alone is not sufficient, because a hold can expire during checkout or Redis can be restarted.
- **Decision:** Redis hold check, then a conditional database update using `RowVersion`, plus a filtered unique index on confirmed `BookingSeat.ShowSeatId`.
- **Consequences:** Slightly more code. Guarantees hold even when one layer fails.

## D003: All-or-nothing multi-seat holds
- **Context:** A user selecting 4 seats should not end up holding 2 if the other 2 are taken.
- **Decision:** Acquire in sorted order, release everything acquired on any failure.
- **Consequences:** Brief window where a seat can appear held during a failed request. Acceptable for this scale.

## D004: Idempotency keys scoped per user
- **Context:** Two different users may send the same key value.
- **Decision:** Unique index on `(UserId, Key)`.
- **Consequences:** None significant.

## D005: Use SQL Server (MSSQL) instead of PostgreSQL
- **Date:** 2026-12-14
- **Context:** The developer requested SQL Server (MSSQL) as the relational database to align with target deployment options and team familiarity.
- **Options considered:** (a) PostgreSQL 16 with Npgsql; (b) SQL Server 2022 (`Microsoft.EntityFrameworkCore.SqlServer`).
- **Decision:** (b). Use SQL Server 2022 with EF Core 8 (`Microsoft.EntityFrameworkCore.SqlServer`), `mcr.microsoft.com/mssql/server:2022-latest` in Docker, and `Testcontainers.MsSql` in integration tests.
- **Consequences:** Native `rowversion` concurrency tokens work out of the box. SQL Server containers use more memory (~2 GB) and start slightly slower than PostgreSQL.

## D006: Redis holds when configured with automatic MSSQL fallback
- **Date:** 2026-12-14
- **Context:** Free cloud hosting environments may not provide a Redis instance. Locally (and when a free Redis tier is available in production), holds should use Redis; when Redis is not configured, holds should fall back to MSSQL without breaking the API.
- **Options considered:** (a) Require Redis everywhere; (b) Replace Redis with MSSQL everywhere; (c) Keep `IHoldService` in `SeatHold.Application`, use `RedisHoldService` when `ConnectionStrings:Redis` is configured, and fall back to `SqlServerHoldService` when it is empty/omitted.
- **Decision:** (c). Redis (`SET NX EX` + Lua script) remains the primary hold store when configured, and `SqlServerHoldService` provides an automatic fallback behind `IHoldService` when Redis is unconfigured.
- **Consequences:** Slightly more infrastructure code (implemented in M2), and `/health` reports Redis as `NotConfigured` (still `200 Healthy` overall if SQL Server is healthy) when running in MSSQL-only mode.

## D007: Custom ASP.NET Core health checks for SQL Server and Redis
- **Date:** 2026-12-14
- **Context:** `GET /health` must return `{ "status": ..., "database": ..., "redis": ... }` with `200` or `503` without introducing extra third-party health-check packages beyond the core stack.
- **Options considered:** (a) Add `AspNetCore.HealthChecks.SqlServer` and `AspNetCore.HealthChecks.Redis`; (b) Implement `IHealthCheck` directly using EF Core `Database.CanConnectAsync` and `StackExchange.Redis` `PingAsync`, with a custom JSON `ResponseWriter`.
- **Decision:** (b). Uses the exact EF Core and StackExchange.Redis packages already in the stack and gives exact control over the response contract and optional-Redis reporting.
- **Consequences:** Minimal custom code to maintain (~40 lines).

## D008: SQL Server cascade-delete paths for Venue, Seat, Show, and ShowSeat
- **Date:** 2026-12-14
- **Context:** `ShowSeat` references both `Show` and `Seat`, and both `Show` and `Seat` reference `Venue`. SQL Server rejects migrations when multiple cascade-delete paths converge on `ShowSeat`.
- **Options considered:** (a) Cascade everything (fails on SQL Server); (b) Use `DeleteBehavior.Restrict` on `Show -> Venue` and `ShowSeat -> Seat`, keeping `Cascade` on `Venue -> Seat` and `Show -> ShowSeat`.
- **Decision:** (b). Prevents accidental cascade deletion of shows/bookings when touching a venue and satisfies SQL Server's single-cascade-path constraint.
- **Consequences:** Deleting a venue with existing shows requires deleting shows first, which is safer for ticketing history.

## D009: Keep ApplicationUser in Infrastructure to preserve pure Domain
- **Date:** 2026-12-14
- **Context:** ASP.NET Core Identity requires `ApplicationUser` to inherit `IdentityUser`, which depends on `Microsoft.Extensions.Identity.Stores`. `00-AGENT-INSTRUCTIONS.md` requires `SeatHold.Domain` to have zero framework dependencies.
- **Options considered:** (a) Reference Identity from `SeatHold.Domain`; (b) Place `ApplicationUser` in `SeatHold.Infrastructure` and expose auth operations via `IAuthService` in `SeatHold.Application`.
- **Decision:** (b). Keeps `SeatHold.Domain` 100% framework-free while using standard ASP.NET Core Identity in `Infrastructure`.
- **Consequences:** User references in Domain (`Booking.UserId`, `IdempotencyRecord.UserId`) remain plain `string` IDs as specified in `01-DESIGN.md`.

## D010: Centralized ProblemDetails exception handling and service-level validation
- **Date:** 2026-12-14
- **Context:** Error responses across Auth, Admin, Holds, and Bookings must follow RFC 7807 `ProblemDetails` (`400` with `errors`, `401`, `404`, `409` with `unavailableSeatIds`, `422`, `500`).
- **Options considered:** (a) Map errors manually in every controller action; (b) Throw typed `Application` exceptions (`AppValidationException`, `UnauthorizedException`, `NotFoundException`, `ConflictException`, `UnprocessableEntityException`) and translate them in one `ProblemDetails` middleware.
- **Decision:** (b). Keeps controllers thin and guarantees consistent RFC 7807 formatting across all endpoints.
- **Consequences:** Exception types are explicit in `SeatHold.Application/Common/Exceptions` and mapped in one place in `SeatHold.Api`.

## D011: Scaffold React + TypeScript + Vite frontend alongside backend milestones
- **Date:** 2026-12-20
- **Context:** Originally scheduled as M8 after M0–M7, the developer requested building a basic React + TypeScript + Vite frontend right after M1 so all APIs can be exercised interactively in a browser as each milestone is completed.
- **Options considered:** (a) Defer frontend until M8; (b) Scaffold `frontend/` now covering all M0/M1 APIs (Health, Register, Login, Create Venue, Create Show, Browse Shows) and expand it incrementally in M2–M4.
- **Decision:** (b). Scaffold `frontend/` (React + TypeScript + Vite) now with typed API client, ProblemDetails error display, JWT role decoding, and clean panels for every existing endpoint.
- **Consequences:** Requires updating `frontend/` as M2 (seat map/holds) and M3–M4 (bookings/idempotency) endpoints are added.

## D012: Separate IHoldService orchestration from IHoldStore (Redis / MSSQL fallback)
- **Date:** 2026-12-20
- **Context:** M2 requires both a Redis hold store (`SET NX EX`, Lua compare-and-delete, `MGET`), an automatic SQL Server fallback (`SeatHolds` table) when Redis is unconfigured, and unit tests for all-or-nothing hold orchestration with a mocked hold store.
- **Options considered:** (a) Put validation, DB checks, and Redis calls together in one class; (b) Define `IHoldStore` in `SeatHold.Application` for atomic store operations (`TryAcquireAsync`, `ReleaseIfOwnedAsync`, `GetHoldOwnersAsync`) and keep `HoldService` in `SeatHold.Application` for validation, `ShowSeat.Status == Booked` pre-checks, sorted-order acquisition, and rollback.
- **Decision:** (b). `HoldService` is shared across both `RedisHoldStore` and `SqlServerHoldStore`, and can be unit-tested cleanly by mocking `IHoldStore`.
- **Consequences:** Adds one clean internal abstraction (`IHoldStore`). Also supports an optional `Booking:HoldSeconds` config setting alongside `Booking:HoldMinutes` so integration tests can verify TTL expiry in ~3 seconds.

## D013: Return heldByMe and holdExpiresAt on GET /shows/{showId}/seats
- **Date:** 2026-12-20
- **Context:** When a customer holds seats, logs out, and logs back in within the hold TTL window, the UI could not distinguish the customer's own holds from another user's holds because `GET /shows/{showId}/seats` only returned `"status": "Held"`.
- **Options considered:** (a) Store held seat IDs in browser `localStorage` only; (b) Have `GET /shows/{showId}/seats` compare the optional JWT caller's `UserId` against each Redis/MSSQL hold owner and return `heldByMe` (plus `holdExpiresAt` when `heldByMe` is true).
- **Decision:** (b). Keeps the backend (Redis/SQL Server) as the single source of truth across logouts, refreshes, and devices, without ever exposing another user's ID.
- **Consequences:** `SeatMapItemDto` gains two additive fields (`heldByMe`, `holdExpiresAt`). Also makes `HoldAsync` idempotent when the same user already holds a requested seat (`01-DESIGN.md` Section 5).

## D014: BookingSeat composite PK and IsConfirmed filtered unique index
- **Date:** 2026-12-23
- **Context:** `01-DESIGN.md` specifies a filtered unique index on `BookingSeat(ShowSeatId)` where the parent booking is `Confirmed`, while SQL Server filtered indexes cannot subquery `Bookings`. `03-MILESTONES.md` also specifies removing `BookingSeat` rows on cancellation.
- **Options considered:** (a) Plain unique index on `BookingSeat(ShowSeatId)` relying solely on row deletion; (b) Composite PK `(BookingId, ShowSeatId)` with an `IsConfirmed` bit column (always `true` on insert) and a SQL Server filtered unique index `WHERE [IsConfirmed] = 1`, while still deleting `BookingSeat` rows on cancel.
- **Decision:** (b). Satisfies both the filtered unique index requirement in `01-DESIGN.md` and row removal on cancellation in `03-MILESTONES.md`, with `DeleteBehavior.Restrict` on `Booking -> Show` and `BookingSeat -> ShowSeat` for SQL Server cascade safety.
- **Consequences:** Adds one boolean column `IsConfirmed` on `BookingSeats` (no extra domain complexity).
