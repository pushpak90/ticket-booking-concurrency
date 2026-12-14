# Testing Strategy

## Layers

| Layer | Tool | What it covers | Needs Docker |
|---|---|---|---|
| Unit | xUnit, FluentAssertions, NSubstitute | Validators, all-or-nothing hold logic, idempotency hash, cleanup selection logic | No |
| Integration | xUnit, WebApplicationFactory, Testcontainers | Endpoints, EF Core with real SQL Server, Redis holds with real Redis | Yes |
| Concurrency | Integration tests with parallel tasks | Double-booking guarantees | Yes |
| Load | k6 | Latency and contention under hundreds of users | No (runs against a running API) |

## Test Infrastructure

- Use one SQL Server container and one Redis container per test collection, shared across tests in that collection, to keep the suite fast.
- Reset data between tests by truncating tables, not by recreating containers.
- Use a short hold TTL in test configuration (for example 3 seconds) so expiry tests run quickly.
- Apply EF Core migrations at test startup so tests use the real schema.

## Required Concurrency Tests

These are the acceptance tests for double-booking prevention. Each must pass reliably. Run them 10 times in a row before considering the milestone done. A flaky concurrency test is a bug.

1. **Parallel holds on one seat.** Create one show with one seat. Send 50 hold requests from 50 different users at the same time using `Task.WhenAll`. Assert exactly 1 returns `200` and 49 return `409`. Assert Redis has one key for that seat.

2. **Parallel bookings on one seat.** Create a show with one seat. Have 20 users each acquire a valid hold path (simulate by directly setting holds for the first request only, then race the booking step). Assert exactly one `Booking` row is `Confirmed` and `ShowSeat.Status` is `Booked`.

   Implementation hint: to test the database path independently of Redis, run the booking race with the Redis check stubbed to always pass. Then the only thing preventing double-booking is the database conditional update and unique index. Assert exactly one succeeds.

3. **Parallel idempotent retries.** One user sends 10 `POST /bookings` requests at once with the same `Idempotency-Key` and body. Assert exactly one `Booking` row exists, and all responses are either the same `201` body or `409` (in progress). No response is a second booking.

4. **Expired hold is not bookable.** Hold a seat with a 3-second TTL. Wait 4 seconds. Attempt booking. Assert `409`.

5. **Cancel and rebook.** Book a seat, cancel it, then book it again with a new user. Assert the second booking succeeds and the first remains `Cancelled`.

## Required Idempotency Tests

- Same key, same body: same response, one row.
- Same key, different body: `422`.
- Missing key: `400`.
- Key from user A cannot be replayed by user B: user B's request is processed independently.
- Stale `InProgress` record (older than 60 seconds) is replaced.

## Load Test (k6)

Script: `loadtests/k6/hold_contention.js`

Scenario:
- Setup: create one show with 50 seats via admin API, and 200 customer accounts.
- Run: 200 virtual users for 60 seconds. Each iteration picks 2 random seats from the first 10, attempts to hold them, and if successful, books them.
- Thresholds: p95 hold latency under 300 ms (adjust to your hardware and document it). Error rate for unexpected 5xx responses must be 0%.
- Verification after the run: query seat status for all 50 seats. Assert that each `Booked` seat has exactly one confirmed `BookingSeat` row. Report the count of any violations. The expected count is 0.

Record results in `loadtests/k6/RESULTS.md`, including:
- Hardware and Docker resource limits
- p50, p95, p99 latency for hold and book requests
- Requests per second
- Count of 409 conflicts (expected to be high, because seats are contested)
- Double-booking violations (must be 0)

Do not invent results. Run the script yourself and paste real numbers.

## Running Tests

```bash
dotnet test tests/SeatHold.UnitTests
dotnet test tests/SeatHold.IntegrationTests
```

Repeat the concurrency tests to check for flakiness:

```bash
for i in {1..10}; do dotnet test tests/SeatHold.IntegrationTests --filter "Category=Concurrency"; done
```

Tag concurrency tests with `[Trait("Category", "Concurrency")]`.
