# Interview Preparation

Use this as a study guide, not a script. Read each question, close the file, explain the answer out loud in your own words, then check against the design docs. If you can't explain it without reading, you're not ready for that question yet.

Interviewers often ask you to walk through the code live. Be able to open the relevant file and point to the exact lines.

## Overview Questions

1. **Give me a 60-second overview of SeatHold.**
   Cover the problem (no double-booking), the two-store design (Redis holds, PostgreSQL bookings), and one hard problem you solved.

2. **Why did you choose this project?**
   Be honest. Something like: you wanted to work on concurrency, which your ERP work didn't cover in depth.

3. **What would you do differently if you started again?**
   Have a real answer. For example: add the idempotency layer from day one, or use a message queue for confirmations.

## Concurrency Questions

4. **How do you prevent two users from booking the same seat?**
   Walk through both layers: Redis `SET NX` for holds, then the database conditional update with `RowVersion` and the filtered unique index. Explain why one layer alone is not enough.

5. **Why not just use a database lock (`SELECT ... FOR UPDATE`)?**
   Good answer: row locks work, but holds need to expire without a cleanup job, and you want to avoid holding a database transaction open while a user is deciding. Redis TTL solves that. Also mention the trade-off: it adds a second store.

6. **What is optimistic concurrency, and where did you use it?**
   Explain `RowVersion`: EF Core includes the version in the `WHERE` clause, and a zero-row update means someone else changed the row. Contrast with pessimistic locking.

7. **What happens if Redis goes down during a booking?**
   The hold check fails, so the request is rejected. If Redis restarts and loses holds, users must re-hold seats. Confirmed bookings are safe because they are in PostgreSQL. This is why bookings are not stored in Redis.

8. **What if a hold expires between the Redis check and the database write?**
   The database conditional update still protects the seat. The booking will succeed only if the seat is still `Available`. Be ready to explain this clearly. It's one of the most common follow-up questions.

9. **Why sort seat IDs before acquiring holds?**
   Consistent ordering avoids deadlocks when two requests lock overlapping sets of seats. Explain the classic circular-wait scenario.

10. **What is the Lua script for?**
    Compare-and-delete is atomic in Redis. Without it, a user could release another user's hold if the hold expired and was re-acquired between a GET and a DEL.

## Idempotency Questions

11. **What is idempotency, and why does a booking API need it?**
    Clients retry on timeouts. Without idempotency, a retry after a successful booking creates a second booking. Explain the `Idempotency-Key` flow.

12. **What happens if two identical requests arrive at the same time?**
    The unique index on `(UserId, Key)` decides which one inserts. The other gets `409`. Explain why the database is the right place for this decision.

13. **What if the same key is sent with a different body?**
    `422`. The request hash detects it. Explain why reusing a key for a different request is a client error.

## Design and Trade-off Questions

14. **Why PostgreSQL instead of SQL Server?**
    Either answer is fine. Your ERP background is SQL Server, so you could explain the choice as wanting to show portability, or because PostgreSQL's filtered indexes and open-source deployment suited the project. Be honest about the reason you picked it.

15. **How would this scale to millions of users?**
    Discuss sharding by show, read replicas for the seat map, caching the seat map with short TTL, and moving confirmations to a queue. Don't overclaim. Say what you tested and what you'd need to test further.

16. **Where is the single point of failure?**
    The database (for bookings) and Redis (for holds). Discuss managed services with replicas and failover.

17. **How would you add payments?**
    Idempotent checkout intent, the payment provider's webhook, and moving the booking to `Pending` until payment succeeds. Explain why the hold should be extended during payment.

## Testing and Performance Questions

18. **How did you test the concurrency guarantees?**
    Describe the parallel tests: 50 hold attempts on one seat, 20 booking attempts, 10 idempotent retries. Explain why you ran them repeatedly to catch flakiness.

19. **What did your k6 test show?**
    Use your real numbers from `loadtests/k6/RESULTS.md`. Know the latency figures, the conflict count, and the double-booking count (zero). If you don't have results, don't claim any.

20. **What would you monitor in production?**
    Hold conflict rate, booking latency percentiles, Redis memory and eviction, database lock waits, idempotency in-progress count.

## Questions Interviewers Use to Probe Ownership

21. **Which part did you write yourself, and which parts did you review or generate with AI tools?**
    Answer honestly. Point to `DECISIONS.md` as evidence that you made the design decisions. This is a good place to show that you can explain your choices.

22. **Show me the booking method and walk me through it.**
    Practice this until you can do it without notes. Open `BookingService` and trace the steps from Section 4 of the design doc.

23. **What is one bug you found while building this?**
    Have a real one ready. Good candidates: a race that the parallel test exposed, a missing filtered index, or a Redis release that wasn't atomic.

## Practice Checklist

- [ ] I can draw the architecture on a whiteboard from memory
- [ ] I can explain both layers of double-booking protection in under 2 minutes
- [ ] I can explain what happens at each step if Redis fails, the database fails, or a hold expires mid-request
- [ ] I can open the code and point to the conditional update, the Lua script, and the idempotency check
- [ ] I have real k6 numbers and can explain them
- [ ] I can name one bug I found and how I fixed it
- [ ] I can explain every entry in `DECISIONS.md` without reading it
