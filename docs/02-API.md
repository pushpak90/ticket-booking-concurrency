# API Contract

Base path: `/api/v1`. All request and response bodies are JSON. Authenticated endpoints require `Authorization: Bearer {token}`.

## Auth

### POST /auth/register
Anonymous. Creates a Customer account.

Request:
```json
{ "email": "ana@example.com", "password": "Passw0rd!", "displayName": "Ana" }
```
Response `201`:
```json
{ "userId": "string", "email": "ana@example.com" }
```
Errors: `400` (validation), `409` (email already registered).

### POST /auth/login
Anonymous.

Request:
```json
{ "email": "ana@example.com", "password": "Passw0rd!" }
```
Response `200`:
```json
{ "accessToken": "string", "expiresAt": "2026-01-01T12:00:00Z" }
```
Errors: `401` (invalid credentials).

## Venues and Shows (Admin)

### POST /admin/venues
Creates a venue and its seat layout.

Request:
```json
{
  "name": "Main Hall",
  "rows": ["A", "B", "C"],
  "seatsPerRow": 10
}
```
Response `201`: `{ "id": "guid", "name": "Main Hall", "seatCount": 30 }`

### POST /admin/shows
Creates a show and one `ShowSeat` (status `Available`) per seat in its venue.

Request:
```json
{
  "venueId": "guid",
  "title": "Evening Concert",
  "startsAt": "2026-06-01T18:00:00Z",
  "price": 25.00
}
```
Response `201`: `{ "id": "guid", "title": "Evening Concert", "seatCount": 30 }`
Errors: `400` (startsAt in the past, venue not found).

## Shows (Anonymous or Customer)

### GET /shows?pageNumber=1&pageSize=20
Response `200` (paged):
```json
{
  "items": [
    { "id": "guid", "title": "Evening Concert", "startsAt": "2026-06-01T18:00:00Z", "price": 25.00, "venueName": "Main Hall" }
  ],
  "totalCount": 1,
  "pageNumber": 1,
  "pageSize": 20,
  "totalPages": 1
}
```

### GET /shows/{showId}/seats
Returns the seat map. Status is `Booked` if the database says so, `Held` if a hold exists, otherwise `Available`. When authenticated, `heldByMe` is `true` for seats held by the caller (with `holdExpiresAt` set) and `false` otherwise.

Response `200`:
```json
{
  "showId": "guid",
  "seats": [
    { "seatId": "guid", "row": "A", "number": 1, "status": "Available", "heldByMe": false, "holdExpiresAt": null },
    { "seatId": "guid", "row": "A", "number": 2, "status": "Held", "heldByMe": true, "holdExpiresAt": "2026-06-01T17:05:00Z" },
    { "seatId": "guid", "row": "A", "number": 3, "status": "Booked", "heldByMe": false, "holdExpiresAt": null }
  ]
}
```

## Holds (Customer)

### POST /shows/{showId}/holds
Holds seats for the caller for `HoldMinutes`. All-or-nothing.

Request:
```json
{ "seatIds": ["guid", "guid"] }
```
Response `200`:
```json
{
  "showId": "guid",
  "heldSeatIds": ["guid", "guid"],
  "expiresAt": "2026-06-01T17:05:00Z"
}
```
Errors:
- `400`: empty list, more than `MaxSeatsPerRequest`, duplicate IDs, unknown seat
- `409`: one or more seats booked or held by someone else. Body includes `unavailableSeatIds`. No seats from this request remain held.

### DELETE /shows/{showId}/holds
Releases the caller's holds on the given seats.

Request:
```json
{ "seatIds": ["guid"] }
```
Response `204`. Seats held by other users are ignored (not released).

## Bookings (Customer)

### POST /bookings
Requires header `Idempotency-Key: {1-100 chars}`.

Request:
```json
{ "showId": "guid", "seatIds": ["guid", "guid"] }
```
Response `201`:
```json
{
  "id": "guid",
  "showId": "guid",
  "status": "Confirmed",
  "totalAmount": 50.00,
  "seats": [ { "seatId": "guid", "row": "A", "number": 1 } ],
  "createdAt": "2026-06-01T17:00:00Z"
}
```
Errors:
- `400`: missing `Idempotency-Key`, validation failure
- `409`: seats not held by caller, hold expired, seat already booked, or idempotent request in progress. Include `unavailableSeatIds` when relevant.
- `422`: idempotency key reused with a different request body

A replayed request with the same key returns the original status (`201`) and body.

### GET /bookings/my
Lists the caller's bookings, newest first. Supports the same paging parameters as `/shows`.

### GET /bookings/{bookingId}
Returns one booking. Returns `404` if the booking does not exist or belongs to another user.

### POST /bookings/{bookingId}/cancel
Cancels a confirmed booking and frees its seats.

Response `200`: the updated booking with `status: "Cancelled"`.
Errors: `404` (not found or not owner), `409` (already cancelled).

## Health

### GET /health
Anonymous. Returns `200` with `{ "status": "Healthy", "database": "Healthy", "redis": "Healthy" }` (or `"redis": "NotConfigured"` when running with the MSSQL hold fallback). Returns `503` if the database is down or if Redis is configured and down.

## Standard Error Format (ProblemDetails)

```json
{
  "type": "https://tools.ietf.org/html/rfc7231#section-6.5.8",
  "title": "Seats unavailable",
  "status": 409,
  "detail": "One or more seats are booked or held by another user.",
  "traceId": "00-abc...",
  "unavailableSeatIds": ["guid"]
}
```
