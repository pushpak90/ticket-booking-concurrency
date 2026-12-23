# Milestones

Complete one milestone at a time. Check the boxes as you go. Each milestone ends with the Definition of Done from `00-AGENT-INSTRUCTIONS.md`.

## M0: Project Setup
**Goal:** A running, empty API with infrastructure and CI.

Tasks:
- [x] Create the solution with the folder structure in the README (`Api`, `Application`, `Domain`, `Infrastructure`, `UnitTests`, `IntegrationTests`)
- [x] Add project references that match the layering (Api -> Application, Infrastructure; Infrastructure -> Application; Application -> Domain)
- [x] Add `docker-compose.yml` with SQL Server 2022 and Redis 7, with health checks
- [x] Add Serilog console logging
- [x] Add `/health` with database and Redis checks
- [x] Add Swagger
- [x] Add `.gitignore` for .NET
- [x] Add GitHub Actions workflow: restore, build, test on push

Tests: health endpoint returns 200 when dependencies are up (integration test).

## M1: Auth, Venues, and Shows
**Goal:** Users can register and log in. Admins can create venues and shows, and anyone can browse shows.

Tasks:
- [x] ASP.NET Core Identity with `ApplicationUser`
- [x] Roles `Admin` and `Customer`, seeded on startup along with one admin and one customer in Development
- [x] `POST /auth/register` and `POST /auth/login` returning JWT
- [x] `POST /admin/venues`, which generates `Seat` rows from rows and seats-per-row
- [x] `POST /admin/shows`, which creates `ShowSeat` rows with status `Available` in the same transaction
- [x] `GET /shows` with paging
- [x] Validation with FluentValidation (startsAt must be in the future, price > 0)
- [x] ProblemDetails error handling middleware

Tests:
- Unit: validators for show creation
- Integration: register, login, reject wrong password, admin creates show with correct seat count, customer cannot create show (`403`)

## M2: Seat Holds in Redis
**Goal:** Customers can hold seats for a limited time. Holds are all-or-nothing and expire automatically.

Tasks:
- [x] `IHoldService` in Application, implemented in Infrastructure with StackExchange.Redis (`RedisHoldService`) and automatic SQL Server fallback (`SqlServerHoldService`) when Redis is not configured
- [x] Acquire holds with `SET NX EX` and the key pattern in `01-DESIGN.md`
- [x] All-or-nothing acquisition in sorted seat ID order; release partial acquisitions on failure
- [x] Reject seats with `ShowSeat.Status == Booked` before touching Redis
- [x] Release holds using the Lua compare-and-delete script (only the owner can release)
- [x] `POST /shows/{showId}/holds` and `DELETE /shows/{showId}/holds`
- [x] `GET /shows/{showId}/seats` merging database status with Redis holds (use MGET for efficiency)
- [x] `HoldMinutes` configurable

Tests:
- Unit: all-or-nothing logic with a mocked hold store (partial failure releases acquired seats)
- Integration: hold succeeds; second user gets `409`; owner can release; other user cannot release; hold expires after TTL (use a short TTL in test config)

## M3: Bookings with Database Concurrency Control
**Goal:** Confirmed bookings are durable, and the database prevents double-booking regardless of Redis state.

Tasks:
- [ ] Entities `Booking` and `BookingSeat`, with EF Core configuration
- [ ] `RowVersion` on `ShowSeat`
- [ ] Filtered unique index on `BookingSeat.ShowSeatId` where parent booking is `Confirmed`
- [ ] Booking service following the steps in Section 4 of `01-DESIGN.md`
- [ ] Verify the caller holds every seat in Redis before writing to the database
- [ ] Conditional update of `ShowSeat` (`Status = Available` and `RowVersion` check)
- [ ] Map `DbUpdateConcurrencyException` and unique-index violations to `409`
- [ ] Release Redis holds after commit (best effort)
- [ ] `GET /bookings/my`, `GET /bookings/{id}`, `POST /bookings/{id}/cancel`
- [ ] Cancellation sets `ShowSeat.Status` back to `Available` and removes `BookingSeat` rows

Note: `POST /bookings` will not yet check the `Idempotency-Key` header. That comes in M4. Make the endpoint work without it for now, then add the requirement.

Tests:
- Integration: successful booking; booking without hold returns `409`; booking an already-booked seat returns `409`; customer cannot see another user's booking (`404`); cancel frees the seat; cancel twice returns `409`

## M4: Idempotency
**Goal:** Retried booking requests never create duplicate bookings.

Tasks:
- [ ] `IdempotencyRecord` entity with unique index on `(UserId, Key)`
- [ ] Require the `Idempotency-Key` header on `POST /bookings` (1 to 100 characters)
- [ ] Implement the behavior table in Section 5 of `01-DESIGN.md`
- [ ] Compute the request hash from normalized JSON (SHA-256)
- [ ] Store and replay the response for completed requests
- [ ] Handle concurrent first requests: the unique index on `(UserId, Key)` decides which one proceeds; the loser gets `409`

Tests:
- Integration: same key and body twice returns identical response and creates one booking; same key with different body returns `422`; two parallel requests with the same key create one booking; missing header returns `400`

## M5: Cleanup Worker
**Goal:** Stale idempotency records are removed automatically.

Tasks:
- [ ] `BackgroundService` running every 10 minutes
- [ ] Delete completed records older than `RetentionHours`
- [ ] Delete `InProgress` records older than 60 seconds
- [ ] Log counts with Serilog

Tests:
- Integration: seed old and new records, run one cleanup cycle (expose the cleanup logic as a callable service so the test does not wait 10 minutes), assert only stale records are removed

## M6: Concurrency and Load Test Suite
**Goal:** Prove the double-booking guarantee under concurrent load, in tests and with k6.

Tasks:
- [ ] Integration test: 50 parallel hold requests for the same seat; exactly 1 succeeds
- [ ] Integration test: 20 parallel bookings for the same seat by different users (holds forced through the database path); exactly 1 confirmed booking exists
- [ ] Integration test: parallel bookings with the same idempotency key from the same user; exactly 1 booking row
- [ ] Write `loadtests/k6/hold_contention.js`: 200 virtual users attempt to hold and book overlapping seats for 60 seconds
- [ ] Script reports double-booking count by querying the API for seat status after the run (must be 0)

Tests: the integration tests above are the acceptance criteria for this milestone.

## M7: Deployment and Portfolio Polish
**Goal:** A live demo, a complete README, and a recorded walkthrough.

Tasks:
- [ ] Deploy the API with Docker to Azure App Service, Azure Container Apps, or Render
- [ ] Use managed SQL Server and Redis (or SQL Server-only fallback if no free Redis is available) in the deployment
- [ ] Add CI job to build the Docker image
- [ ] Add an architecture diagram image to the README (draw it yourself, or the agent can generate Mermaid)
- [ ] Record `loadtests/k6/RESULTS.md` with real numbers from your runs
- [ ] Record a 2-minute demo video: register, browse, hold seats, show the conflict, book, retry with the same key
- [ ] Write `docs/DECISIONS.md` summary for the interview

## M8 (In Progress Early): Minimal Frontend
**Goal:** A basic UI to test all APIs interactively and demo the booking flow.

Tasks:
- [x] React + TypeScript + Vite project in `frontend/` (covers M0/M1 APIs: Health, Register, Login, Admin Venue/Show creation, Paged Shows)
- [x] Seat map with status colors, hold and release buttons (M2)
- [ ] Booking checkout + my bookings + cancel, generating an `Idempotency-Key` (UUID) per checkout attempt and reusing it on retry (M3–M4)
- [ ] Keep styling minimal

Note: Built incrementally alongside backend milestones per developer request.
