import { type FormEvent, useCallback, useEffect, useMemo, useState } from 'react';
import { ApiError, SeatHoldClient } from './api/client';
import type {
  ApiCallTrace,
  CreateVenueResponse,
  HealthResponse,
  PagedResponse,
  ProblemDetails,
  ShowListItemDto
} from './types/api';
import { decodeJwt } from './utils/jwt';

const DEFAULT_API_URL = import.meta.env.VITE_API_BASE_URL ?? 'http://localhost:5000';
const TOKEN_STORAGE_KEY = 'seathold_access_token';
const API_URL_STORAGE_KEY = 'seathold_api_base_url';

function defaultFutureLocalDateTime(): string {
  const tomorrow = new Date(Date.now() + 24 * 60 * 60 * 1000);
  const offsetMs = tomorrow.getTimezoneOffset() * 60 * 1000;
  return new Date(tomorrow.getTime() - offsetMs).toISOString().slice(0, 16);
}

function formatError(err: unknown): { message: string; problem?: ProblemDetails } {
  if (err instanceof ApiError) {
    return { message: err.message, problem: err.problem };
  }
  if (err instanceof Error) {
    return { message: err.message };
  }
  return { message: 'Unknown error occurred.' };
}

function statusBadgeClass(value: string): string {
  if (value === 'Healthy') return 'badge badge-ok';
  if (value === 'NotConfigured') return 'badge badge-warn';
  return 'badge badge-err';
}

export function App() {
  const [apiBaseUrl, setApiBaseUrl] = useState(
    () => localStorage.getItem(API_URL_STORAGE_KEY) ?? DEFAULT_API_URL
  );
  const [token, setToken] = useState<string | null>(() => localStorage.getItem(TOKEN_STORAGE_KEY));
  const [lastTrace, setLastTrace] = useState<ApiCallTrace | null>(null);

  // Health state
  const [health, setHealth] = useState<HealthResponse | null>(null);
  const [healthError, setHealthError] = useState<string | null>(null);

  // Auth form state
  const [authMode, setAuthMode] = useState<'login' | 'register'>('login');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [displayName, setDisplayName] = useState('');
  const [authResult, setAuthResult] = useState<string | null>(null);
  const [authError, setAuthError] = useState<{ message: string; problem?: ProblemDetails } | null>(null);
  const [authBusy, setAuthBusy] = useState(false);

  // Admin Venue state
  const [venueName, setVenueName] = useState('Main Hall');
  const [venueRows, setVenueRows] = useState('A, B, C');
  const [seatsPerRow, setSeatsPerRow] = useState(10);
  const [createdVenues, setCreatedVenues] = useState<CreateVenueResponse[]>([]);
  const [venueStatus, setVenueStatus] = useState<string | null>(null);
  const [venueError, setVenueError] = useState<{ message: string; problem?: ProblemDetails } | null>(null);

  // Admin Show state
  const [showVenueId, setShowVenueId] = useState('');
  const [showTitle, setShowTitle] = useState('Evening Concert');
  const [showStartsAt, setShowStartsAt] = useState(defaultFutureLocalDateTime);
  const [showPrice, setShowPrice] = useState('25.00');
  const [showCreateStatus, setShowCreateStatus] = useState<string | null>(null);
  const [showCreateError, setShowCreateError] = useState<{
    message: string;
    problem?: ProblemDetails;
  } | null>(null);

  // Shows list state
  const [pageNumber, setPageNumber] = useState(1);
  const [pageSize, setPageSize] = useState(10);
  const [showsPage, setShowsPage] = useState<PagedResponse<ShowListItemDto> | null>(null);
  const [showsError, setShowsError] = useState<string | null>(null);
  const [showsBusy, setShowsBusy] = useState(false);

  const session = useMemo(() => (token ? decodeJwt(token) : null), [token]);

  const client = useMemo(
    () => new SeatHoldClient(apiBaseUrl, token, (trace) => setLastTrace(trace)),
    [apiBaseUrl, token]
  );

  useEffect(() => {
    localStorage.setItem(API_URL_STORAGE_KEY, apiBaseUrl);
  }, [apiBaseUrl]);

  useEffect(() => {
    if (token) {
      localStorage.setItem(TOKEN_STORAGE_KEY, token);
    } else {
      localStorage.removeItem(TOKEN_STORAGE_KEY);
    }
  }, [token]);

  const checkHealth = useCallback(async () => {
    setHealthError(null);
    try {
      const data = await client.getHealth();
      setHealth(data);
    } catch (err) {
      if (err instanceof ApiError && err.problem && 'database' in err.problem) {
        setHealth(err.problem as unknown as HealthResponse);
      } else {
        setHealth(null);
        setHealthError(formatError(err).message);
      }
    }
  }, [client]);

  const loadShows = useCallback(
    async (page = pageNumber, size = pageSize) => {
      setShowsBusy(true);
      setShowsError(null);
      try {
        const data = await client.getShows(page, size);
        setShowsPage(data);
      } catch (err) {
        setShowsError(formatError(err).message);
      } finally {
        setShowsBusy(false);
      }
    },
    [client, pageNumber, pageSize]
  );

  useEffect(() => {
    void checkHealth();
    void loadShows(pageNumber, pageSize);
  }, [checkHealth, loadShows, pageNumber, pageSize]);

  async function handleAuthSubmit(e: FormEvent) {
    e.preventDefault();
    setAuthBusy(true);
    setAuthResult(null);
    setAuthError(null);

    try {
      if (authMode === 'register') {
        const res = await client.register({ email, password, displayName });
        setAuthResult(`Registered ${res.email} (userId: ${res.userId}). Switch to Login to get a JWT.`);
      } else {
        const res = await client.login({ email, password });
        setToken(res.accessToken);
        setAuthResult(`Logged in. Token expires at ${new Date(res.expiresAt).toLocaleString()}.`);
      }
    } catch (err) {
      setAuthError(formatError(err));
    } finally {
      setAuthBusy(false);
    }
  }

  async function handleCreateVenue(e: FormEvent) {
    e.preventDefault();
    setVenueStatus(null);
    setVenueError(null);

    const rows = venueRows
      .split(',')
      .map((r) => r.trim())
      .filter((r) => r.length > 0);

    try {
      const created = await client.createVenue({
        name: venueName,
        rows,
        seatsPerRow: Number(seatsPerRow)
      });
      setCreatedVenues((prev) => [created, ...prev]);
      setShowVenueId(created.id);
      setVenueStatus(`Created venue "${created.name}" (${created.seatCount} seats). ID copied below.`);
    } catch (err) {
      setVenueError(formatError(err));
    }
  }

  async function handleCreateShow(e: FormEvent) {
    e.preventDefault();
    setShowCreateStatus(null);
    setShowCreateError(null);

    const parsedDate = new Date(showStartsAt);
    if (Number.isNaN(parsedDate.getTime())) {
      setShowCreateError({ message: 'Please enter a valid date and time.' });
      return;
    }

    try {
      const created = await client.createShow({
        venueId: showVenueId.trim(),
        title: showTitle,
        startsAt: parsedDate.toISOString(),
        price: Number(showPrice)
      });
      setShowCreateStatus(`Created show "${created.title}" with ${created.seatCount} Available seats.`);
      await loadShows(1, pageSize);
      setPageNumber(1);
    } catch (err) {
      setShowCreateError(formatError(err));
    }
  }

  function fillDevAccount(role: 'admin' | 'customer') {
    setAuthMode('login');
    setAuthError(null);
    setAuthResult(null);
    if (role === 'admin') {
      setEmail('admin@seathold.local');
      setPassword('Admin@12345');
    } else {
      setEmail('customer@seathold.local');
      setPassword('Customer@12345');
    }
  }

  return (
    <div className="app">
      <header className="topbar">
        <div>
          <h1>SeatHold API Explorer</h1>
          <div className="topbar-subtitle">
            Covers M0–M1 APIs now (Health, Auth, Admin Venues/Shows, Shows). Seat map &amp; holds land in M2.
          </div>
        </div>

        <div className="topbar-controls">
          <label style={{ flexDirection: 'row', alignItems: 'center', gap: 6 }}>
            <span>API:</span>
            <input
              type="url"
              value={apiBaseUrl}
              onChange={(e) => setApiBaseUrl(e.target.value)}
              style={{ width: 210 }}
              aria-label="API Base URL"
            />
          </label>

          {health ? (
            <div className="row">
              <span className={statusBadgeClass(health.status)}>API: {health.status}</span>
              <span className={statusBadgeClass(health.database)}>DB: {health.database}</span>
              <span className={statusBadgeClass(health.redis)}>Redis: {health.redis}</span>
            </div>
          ) : (
            <span className="badge badge-err">API unreachable</span>
          )}

          <button type="button" onClick={() => void checkHealth()}>
            Check Health
          </button>
        </div>
      </header>

      {healthError && (
        <div className="alert alert-err" style={{ marginBottom: 16 }}>
          Health check failed ({apiBaseUrl}/health): {healthError}
        </div>
      )}

      <div className="grid">
        <div className="stack">
          {/* Session + Auth */}
          <section className="card">
            <div className="card-header">
              <h2>1. Auth &amp; Session</h2>
              {session ? (
                <div className="row">
                  <span className="badge badge-ok">
                    {session.email} ({session.roles.join(', ') || 'No role'})
                  </span>
                  <button type="button" onClick={() => setToken(null)}>
                    Logout
                  </button>
                </div>
              ) : (
                <span className="badge badge-neutral">Anonymous</span>
              )}
            </div>

            <div className="tabs">
              <button
                type="button"
                className={authMode === 'login' ? 'tab-active' : ''}
                onClick={() => {
                  setAuthMode('login');
                  setAuthError(null);
                  setAuthResult(null);
                }}
              >
                Login (POST /auth/login)
              </button>
              <button
                type="button"
                className={authMode === 'register' ? 'tab-active' : ''}
                onClick={() => {
                  setAuthMode('register');
                  setAuthError(null);
                  setAuthResult(null);
                }}
              >
                Register (POST /auth/register)
              </button>
            </div>

            <div className="row" style={{ marginBottom: 10 }}>
              <span className="muted">Dev seeded accounts:</span>
              <button type="button" onClick={() => fillDevAccount('admin')}>
                Fill Admin
              </button>
              <button type="button" onClick={() => fillDevAccount('customer')}>
                Fill Customer
              </button>
            </div>

            <form className="form-grid" onSubmit={handleAuthSubmit}>
              <label>
                Email
                <input
                  type="email"
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  placeholder="ana@example.com"
                  required
                />
              </label>

              {authMode === 'register' && (
                <label>
                  Display Name
                  <input
                    type="text"
                    value={displayName}
                    onChange={(e) => setDisplayName(e.target.value)}
                    placeholder="Ana"
                    required
                  />
                </label>
              )}

              <label>
                Password
                <input
                  type="password"
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  placeholder="Min 8 chars, upper, lower, digit, symbol"
                  required
                />
              </label>

              <button type="submit" className="primary" disabled={authBusy}>
                {authBusy
                  ? 'Sending...'
                  : authMode === 'login'
                    ? 'Login'
                    : 'Register Customer'}
              </button>
            </form>

            {authResult && <div className="alert alert-ok">{authResult}</div>}
            {authError && <ErrorBox message={authError.message} problem={authError.problem} />}
          </section>

          {/* Admin Venues */}
          <section className="card">
            <div className="card-header">
              <h2>2. Create Venue (Admin)</h2>
              <span
                className={
                  session?.roles.includes('Admin') ? 'badge badge-ok' : 'badge badge-warn'
                }
              >
                {session?.roles.includes('Admin')
                  ? 'Admin JWT ready'
                  : 'Requires Admin (click to test 401/403)'}
              </span>
            </div>

            <form className="form-grid" onSubmit={handleCreateVenue}>
              <label>
                Venue Name
                <input
                  type="text"
                  value={venueName}
                  onChange={(e) => setVenueName(e.target.value)}
                  required
                />
              </label>

              <div className="row">
                <label style={{ flex: 1 }}>
                  Rows (comma-separated)
                  <input
                    type="text"
                    value={venueRows}
                    onChange={(e) => setVenueRows(e.target.value)}
                    placeholder="A, B, C"
                    required
                  />
                </label>
                <label style={{ width: 130 }}>
                  Seats / Row
                  <input
                    type="number"
                    min={1}
                    max={200}
                    value={seatsPerRow}
                    onChange={(e) => setSeatsPerRow(Number(e.target.value))}
                    required
                  />
                </label>
              </div>

              <button type="submit" className="primary">
                POST /api/v1/admin/venues
              </button>
            </form>

            {venueStatus && <div className="alert alert-ok">{venueStatus}</div>}
            {venueError && <ErrorBox message={venueError.message} problem={venueError.problem} />}

            {createdVenues.length > 0 && (
              <div style={{ marginTop: 10 }}>
                <div className="muted">Created this session (click to select for Show):</div>
                <div className="row" style={{ marginTop: 6 }}>
                  {createdVenues.map((v) => (
                    <button
                      key={v.id}
                      type="button"
                      onClick={() => setShowVenueId(v.id)}
                      className={showVenueId === v.id ? 'tab-active' : ''}
                    >
                      {v.name} ({v.seatCount} seats)
                    </button>
                  ))}
                </div>
              </div>
            )}
          </section>

          {/* Admin Shows */}
          <section className="card">
            <div className="card-header">
              <h2>3. Create Show (Admin)</h2>
              <span className="muted">POST /api/v1/admin/shows</span>
            </div>

            <form className="form-grid" onSubmit={handleCreateShow}>
              <label>
                Venue ID (GUID)
                <input
                  type="text"
                  value={showVenueId}
                  onChange={(e) => setShowVenueId(e.target.value)}
                  placeholder="Create a venue above or paste GUID"
                  required
                />
              </label>

              <label>
                Show Title
                <input
                  type="text"
                  value={showTitle}
                  onChange={(e) => setShowTitle(e.target.value)}
                  required
                />
              </label>

              <div className="row">
                <label style={{ flex: 1 }}>
                  Starts At (Local → sent as UTC)
                  <input
                    type="datetime-local"
                    value={showStartsAt}
                    onChange={(e) => setShowStartsAt(e.target.value)}
                    required
                  />
                </label>
                <label style={{ width: 130 }}>
                  Price
                  <input
                    type="number"
                    step="0.01"
                    value={showPrice}
                    onChange={(e) => setShowPrice(e.target.value)}
                    required
                  />
                </label>
              </div>

              <button type="submit" className="primary">
                POST /api/v1/admin/shows
              </button>
            </form>

            {showCreateStatus && <div className="alert alert-ok">{showCreateStatus}</div>}
            {showCreateError && (
              <ErrorBox message={showCreateError.message} problem={showCreateError.problem} />
            )}
          </section>
        </div>

        <div className="stack">
          {/* Shows List */}
          <section className="card">
            <div className="card-header">
              <h2>4. Shows List (GET /api/v1/shows)</h2>
              <div className="row">
                <select
                  value={pageSize}
                  onChange={(e) => {
                    setPageSize(Number(e.target.value));
                    setPageNumber(1);
                  }}
                  aria-label="Page Size"
                >
                  <option value={5}>5 / page</option>
                  <option value={10}>10 / page</option>
                  <option value={20}>20 / page</option>
                </select>
                <button type="button" onClick={() => void loadShows(pageNumber, pageSize)} disabled={showsBusy}>
                  Refresh
                </button>
              </div>
            </div>

            {showsError && <div className="alert alert-err">{showsError}</div>}

            {showsPage && showsPage.items.length === 0 ? (
              <div className="alert alert-info">
                No shows yet. Log in as Admin and create a Venue + Show on the left.
              </div>
            ) : (
              <table>
                <thead>
                  <tr>
                    <th>Title</th>
                    <th>Venue</th>
                    <th>Starts At</th>
                    <th>Price</th>
                    <th>Show ID</th>
                  </tr>
                </thead>
                <tbody>
                  {showsPage?.items.map((show) => (
                    <tr key={show.id}>
                      <td>{show.title}</td>
                      <td>{show.venueName}</td>
                      <td>{new Date(show.startsAt).toLocaleString()}</td>
                      <td>${show.price.toFixed(2)}</td>
                      <td className="mono">{show.id}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}

            {showsPage && (
              <div className="row" style={{ justifyContent: 'space-between', marginTop: 12 }}>
                <span className="muted">
                  Total: {showsPage.totalCount} | Page {showsPage.pageNumber} of{' '}
                  {Math.max(1, showsPage.totalPages)}
                </span>
                <div className="row">
                  <button
                    type="button"
                    disabled={pageNumber <= 1 || showsBusy}
                    onClick={() => setPageNumber((p) => p - 1)}
                  >
                    Prev
                  </button>
                  <button
                    type="button"
                    disabled={pageNumber >= showsPage.totalPages || showsBusy}
                    onClick={() => setPageNumber((p) => p + 1)}
                  >
                    Next
                  </button>
                </div>
              </div>
            )}
          </section>

          {/* Last API Response Inspector */}
          <section className="card">
            <div className="card-header">
              <h2>Last API Response</h2>
              {lastTrace && (
                <span className={lastTrace.ok ? 'badge badge-ok' : 'badge badge-err'}>
                  {lastTrace.method} → HTTP {lastTrace.status} ({lastTrace.timestamp})
                </span>
              )}
            </div>

            {lastTrace ? (
              <>
                <div className="mono">{lastTrace.url}</div>
                <pre>{JSON.stringify(lastTrace.body, null, 2)}</pre>
              </>
            ) : (
              <div className="muted">API responses and ProblemDetails payloads appear here.</div>
            )}
          </section>
        </div>
      </div>
    </div>
  );
}

function ErrorBox({ message, problem }: { message: string; problem?: ProblemDetails }) {
  const fieldErrors = problem?.errors ? Object.entries(problem.errors) : [];

  return (
    <div className="alert alert-err">
      <div>
        <strong>{problem?.title ?? 'Error'}</strong>
        {problem?.status ? ` (${problem.status})` : ''}: {message}
      </div>
      {fieldErrors.length > 0 && (
        <ul style={{ margin: '6px 0 0 18px', padding: 0 }}>
          {fieldErrors.map(([field, messages]) => (
            <li key={field}>
              <strong>{field}:</strong> {messages.join(', ')}
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
