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

(Add new decisions below as you go.)
