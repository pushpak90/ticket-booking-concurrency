# Instructions for the AI Coding Agent

Read this file first. Then read `01-DESIGN.md`, `02-API.md`, and `03-MILESTONES.md`. Do not start coding until you have read all four.

## Your Role

You are helping build SeatHold, a concurrent ticket booking API in .NET 8. The developer owns the design. Follow the design documents exactly. If something in the docs is unclear or contradicts itself, stop and ask. Do not invent a different design.

## Non-Negotiable Rules

1. **Follow the design.** Do not replace Redis holds with database holds, remove the `RowVersion` column, or drop the unique constraint on `(ShowId, SeatId)`. These protect against double-booking.
2. **Never bypass concurrency controls.** Do not write booking logic that reads a seat's status and then updates it in a separate, unguarded step. Use the conditional update described in `01-DESIGN.md`.
3. **Work one milestone at a time.** Complete all tasks in the current milestone, run its verification steps, and stop. Do not start the next milestone without the developer's approval.
4. **Commit after each task** with a clear message, such as `M2: add all-or-nothing seat hold`.
5. **Record decisions.** Whenever you choose between options the design does not specify, add an entry to `docs/DECISIONS.md` with: the decision, the alternatives considered, and why you chose it. Do this before writing the code.
6. **Keep the layers clean.** Controllers call Application services. Application defines interfaces. Infrastructure implements them. Domain has no framework dependencies.
7. **No secrets in code.** Use configuration and user secrets for keys and connection strings.
8. **Tests come with features.** Each milestone includes the tests listed in `03-MILESTONES.md`. Do not mark a milestone done with failing tests.
9. **Use RFC 7807 ProblemDetails** for all error responses, as defined in `02-API.md`.
10. **Do not add features outside the spec.** No payment gateway integration, no email sending, no extra endpoints.

## Code Style

- C# 12 features are fine. Use nullable reference types.
- Use `async`/`await` end to end. Pass `CancellationToken` through.
- Use constructor injection. No service locator.
- Keep controllers thin. No business rules in controllers.
- Prefer explicit SQL-safe EF Core queries. Do not use raw SQL string concatenation.
- Name Redis keys using the pattern in `01-DESIGN.md`. Do not invent new patterns.

## Definition of Done (for every milestone)

- [ ] All tasks in the milestone are implemented
- [ ] Unit and integration tests for the milestone pass: `dotnet test`
- [ ] The app builds with no warnings: `dotnet build -warnaserror`
- [ ] Swagger shows the new endpoints with correct request and response types
- [ ] `docs/DECISIONS.md` has entries for every non-trivial choice
- [ ] Commits are made per task
- [ ] You provide a short summary: what changed, what was tested, and any open questions

## Things the Agent Must Ask About (Do Not Guess)

- Any change to the database schema not listed in `01-DESIGN.md`
- Any new dependency not listed in the README tech stack
- Any change to an endpoint's URL, method, or response shape
- Any situation where the concurrency tests fail and the fix is unclear
