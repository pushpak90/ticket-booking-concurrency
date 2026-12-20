# SeatHold: Concurrent Ticket Booking API

A backend service that lets users browse shows, hold seats for a short time, and confirm bookings, while guaranteeing that no seat is ever sold twice, even under heavy concurrent load.

The project focuses on backend engineering problems: race conditions, distributed locks with expiry, idempotent requests, and load testing. A minimal frontend is optional.

## Highlights

- Seat holds with automatic expiry using Redis `SET NX` with TTL
- Double-booking prevention with a database unique constraint and optimistic concurrency (`RowVersion`)
- Idempotent booking requests using an `Idempotency-Key` header
- All-or-nothing multi-seat holds (no partial holds left behind)
- JWT authentication with role-based access (`Admin`, `Customer`)
- Background cleanup worker for stale idempotency records
- Unit and integration tests using Testcontainers (real SQL Server and Redis)
- k6 load test showing behavior with hundreds of concurrent users competing for the same seats
- Dockerized, with a GitHub Actions CI pipeline

## Tech Stack

| Area | Technology |
|---|---|
| Runtime | .NET 8 (LTS), ASP.NET Core Web API |
| Data access | Entity Framework Core 8, SQL Server 2022 |
| Holds and locks | Redis 7 (StackExchange.Redis) when configured, automatic MSSQL fallback |
| Auth | ASP.NET Core Identity (password hashing), JWT bearer tokens |
| Validation | FluentValidation |
| Errors | RFC 7807 ProblemDetails |
| Docs | Swagger / OpenAPI |
| Logging | Serilog (structured logs) |
| Tests | xUnit, FluentAssertions, Testcontainers |
| Load tests | k6 |
| Containers and CI | Docker, Docker Compose, GitHub Actions |

## Architecture

```
            +-----------------+
 Client --> |  ASP.NET Core   |  JWT auth, validation, ProblemDetails
            |  Web API        |
            +--------+--------+
                     |
          +----------+-----------+
          |                      |
   +------v------+        +------v------+
   |  Redis      |        | SQL Server  |
   |  seat holds |        | shows,seats,|
   |  (SET NX +  |        | bookings,   |
   |   TTL /     |        | idempotency,|
   |   MSSQL fb) |        | hold fb     |
   +-------------+        +-------------+
                                 ^
                                 |
                       +---------+---------+
                       | Cleanup worker    |
                       | (BackgroundService)|
                       +-------------------+
```

Clean layering: `Domain` (entities, rules) -> `Application` (use cases, interfaces) -> `Infrastructure` (EF Core, Redis) -> `Api` (controllers, middleware).

## Project Structure

```
SeatHold/
  src/
    SeatHold.Api/                 Controllers, middleware, Program.cs
    SeatHold.Application/         Use cases, DTOs, validators, interfaces
    SeatHold.Domain/              Entities, enums, domain rules
    SeatHold.Infrastructure/      EF Core, Redis, Identity, workers
  tests/
    SeatHold.UnitTests/
    SeatHold.IntegrationTests/    Testcontainers (SQL Server + Redis)
  loadtests/k6/                   k6 scripts and result notes
  frontend/                       React + TypeScript + Vite API explorer & demo UI
  docs/                           Design, API, milestones, decisions
  docker-compose.yml
  .github/workflows/ci.yml
  README.md
```

## Quick Start

Prerequisites: .NET 8 SDK, Docker Desktop.

```bash
# 1. Start SQL Server and Redis
docker compose up -d mssql redis

# 2. Apply database migrations
dotnet ef database update \
  --project src/SeatHold.Infrastructure \
  --startup-project src/SeatHold.Api

# 3. Run the API
dotnet run --project src/SeatHold.Api
```

Swagger UI: `http://localhost:5000/swagger`
Health check: `http://localhost:5000/health`

```bash
# 4. Run the frontend (optional UI for testing APIs)
cd frontend
npm install
npm run dev
```

Frontend UI: `http://localhost:5173`

Or run everything in containers:

```bash
docker compose up --build
```

## Configuration

Settings live in `appsettings.Development.json` (local) and environment variables (Docker/production).

| Key | Default | Purpose |
|---|---|---|
| `ConnectionStrings:SqlServer` | local SQL Server | EF Core connection |
| `ConnectionStrings:Redis` | `localhost:6379` (optional) | Seat holds (falls back to MSSQL if omitted) |
| `Jwt:Key`, `Jwt:Issuer`, `Jwt:Audience` | dev values | Token signing |
| `Booking:HoldMinutes` | `5` | How long a seat hold lasts |
| `Booking:MaxSeatsPerRequest` | `8` | Upper bound on seats per hold or booking |
| `Idempotency:RetentionHours` | `24` | How long idempotency records are kept |

Never commit real secrets. Use user secrets or environment variables for `Jwt:Key`.

## Testing

```bash
# Unit tests (no Docker needed)
dotnet test tests/SeatHold.UnitTests

# Integration tests (requires Docker for Testcontainers)
dotnet test tests/SeatHold.IntegrationTests

# Everything
dotnet test
```

The concurrency tests are the important ones. They fire many simultaneous requests at the same seat and assert that exactly one succeeds. See `docs/04-TESTING.md`.

## Load Testing

```bash
k6 run loadtests/k6/hold_contention.js
```

The script simulates hundreds of virtual users competing for the same seats. Results, including p95 latency, error rate, and the double-booking count (which must be zero), are recorded in `loadtests/k6/RESULTS.md`.

## Key Design Decisions

Full reasoning is in `docs/01-DESIGN.md` and `docs/DECISIONS.md`. Summary:

1. **Holds live in Redis when configured, with automatic MSSQL fallback; bookings live in SQL Server.** Holds are short-lived and need expiry; Redis TTL handles that naturally when available, and a SQL Server hold table provides a drop-in fallback when deploying to hosts without Redis. Confirmed bookings must be durable, so they always live in SQL Server.
2. **Two layers of protection against double-booking.** The hold layer prevents two holds on the same seat. The database unique constraint and `RowVersion` prevent a booking from succeeding if a seat is already booked, even if Redis fails or a hold expires mid-request.
3. **Idempotency is stored, not assumed.** A retried request with the same key returns the original response instead of creating a second booking.
4. **All-or-nothing holds.** If any seat in a multi-seat hold is taken, every seat acquired in that request is released.

## Roadmap

See `docs/03-MILESTONES.md`. Current status is tracked there.

## Limitations

- Payments are simulated. The checkout step confirms a booking without calling a real gateway.
- Single-region deployment only.
- Seat maps are generated per show from a simple venue layout.

## Disclaimer

Personal project built independently. Not affiliated with or derived from any employer's code.
