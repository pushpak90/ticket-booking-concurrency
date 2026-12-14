// k6 load test: contention on shared seats.
// Run: k6 run loadtests/k6/hold_contention.js
// Set BASE_URL, ADMIN_EMAIL, ADMIN_PASSWORD, and SHOW_ID before running (or let setup create the show).

import http from 'k6/http';
import { check, sleep } from 'k6';

const BASE = __ENV.BASE_URL || 'http://localhost:5000/api/v1';
const ADMIN_EMAIL = __ENV.ADMIN_EMAIL || 'admin@seathold.local';
const ADMIN_PASSWORD = __ENV.ADMIN_PASSWORD || 'Admin@12345';

export const options = {
  vus: 200,
  duration: '60s',
  thresholds: {
    'http_req_duration{name:hold}': ['p(95)<300'],
    'http_req_failed{name:hold}': ['rate<0.01'],
  },
};

function json(res) {
  return JSON.parse(res.body);
}

export function setup() {
  // Admin creates a venue with 50 seats and a show.
  const login = json(http.post(`${BASE}/auth/login`,
    JSON.stringify({ email: ADMIN_EMAIL, password: ADMIN_PASSWORD }),
    { headers: { 'Content-Type': 'application/json' } }));
  const auth = { headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${login.accessToken}` } };

  const venue = json(http.post(`${BASE}/admin/venues`,
    JSON.stringify({ name: `k6-venue-${Date.now()}`, rows: ['A', 'B', 'C', 'D', 'E'], seatsPerRow: 10 }), auth));

  const show = json(http.post(`${BASE}/admin/shows`,
    JSON.stringify({
      venueId: venue.id,
      title: 'k6 contention show',
      startsAt: new Date(Date.now() + 86400000).toISOString(),
      price: 10,
    }), auth));

  const seatMap = json(http.get(`${BASE}/shows/${show.id}/seats`, auth));
  return { showId: show.id, seatIds: seatMap.seats.map(s => s.seatId).slice(0, 10) };
}

export default function (data) {
  const email = `k6-user-${__VU}-${__ITER}@seathold.local`;
  const password = 'Customer@12345';
  const json_headers = { 'Content-Type': 'application/json' };

  http.post(`${BASE}/auth/register`, JSON.stringify({ email, password, displayName: 'k6' }), { headers: json_headers });
  const login = json(http.post(`${BASE}/auth/login`, JSON.stringify({ email, password }), { headers: json_headers }));
  const auth = { headers: { ...json_headers, Authorization: `Bearer ${login.accessToken}` } };

  // Pick 2 seats from the contested set.
  const picks = [data.seatIds[Math.floor(Math.random() * data.seatIds.length)],
                 data.seatIds[Math.floor(Math.random() * data.seatIds.length)]];
  const uniquePicks = [...new Set(picks)];

  const hold = http.post(`${BASE}/shows/${data.showId}/holds`,
    JSON.stringify({ seatIds: uniquePicks }), { ...auth, tags: { name: 'hold' } });

  check(hold, { 'hold is 200 or 409': r => r.status === 200 || r.status === 409 });

  if (hold.status === 200) {
    http.post(`${BASE}/bookings`,
      JSON.stringify({ showId: data.showId, seatIds: uniquePicks }),
      { headers: { ...auth.headers, 'Idempotency-Key': `${__VU}-${__ITER}-${Date.now()}` }, tags: { name: 'book' } });
  }

  sleep(0.5);
}

export function teardown(data) {
  // After the run, verify no seat has more than one confirmed booking.
  // Extend with a query endpoint or a direct database check, then record the count in RESULTS.md.
  console.log(`Show ${data.showId}: run complete. Verify double-booking count = 0 via database query.`);
}
