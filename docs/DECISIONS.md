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
