import { useCallback, useEffect, useMemo, useState } from 'react';
import { ApiError, SeatHoldClient } from './api/client';
import { AdminPage } from './pages/AdminPage';
import { AuthPage } from './pages/AuthPage';
import { MyBookingsPage } from './pages/MyBookingsPage';
import { ShowSeatsPage } from './pages/ShowSeatsPage';
import { ShowsPage } from './pages/ShowsPage';
import type { HealthResponse, ShowListItemDto } from './types/api';
import { decodeJwt } from './utils/jwt';

type Page = 'shows' | 'seats' | 'bookings' | 'admin' | 'auth';

const DEFAULT_API_URL = import.meta.env.VITE_API_BASE_URL ?? 'http://localhost:5000';
const TOKEN_STORAGE_KEY = 'seathold_access_token';

export function App() {
  const [token, setToken] = useState<string | null>(() => localStorage.getItem(TOKEN_STORAGE_KEY));
  const session = useMemo(() => (token ? decodeJwt(token) : null), [token]);
  const isAdmin = session?.roles.includes('Admin') ?? false;
  const isCustomer = session?.roles.includes('Customer') ?? false;

  const [page, setPage] = useState<Page>('shows');
  const [selectedShow, setSelectedShow] = useState<ShowListItemDto | null>(null);
  const [health, setHealth] = useState<HealthResponse | null>(null);
  const [apiOnline, setApiOnline] = useState<boolean | null>(null);

  const client = useMemo(() => new SeatHoldClient(DEFAULT_API_URL, token), [token]);

  useEffect(() => {
    if (token) {
      localStorage.setItem(TOKEN_STORAGE_KEY, token);
    } else {
      localStorage.removeItem(TOKEN_STORAGE_KEY);
    }
  }, [token]);

  const checkHealth = useCallback(async () => {
    try {
      const data = await client.getHealth();
      setHealth(data);
      setApiOnline(data.status === 'Healthy');
    } catch (err) {
      if (err instanceof ApiError && err.problem && 'database' in err.problem) {
        setHealth(err.problem as unknown as HealthResponse);
      } else {
        setHealth(null);
      }
      setApiOnline(false);
    }
  }, [client]);

  useEffect(() => {
    void checkHealth();
  }, [checkHealth]);

  function handleLoginSuccess(accessToken: string) {
    setToken(accessToken);
    const decoded = decodeJwt(accessToken);
    if (decoded?.roles.includes('Admin')) {
      setPage('admin');
    } else {
      setPage('shows');
    }
  }

  function handleLogout() {
    setToken(null);
    if (page === 'admin' || page === 'bookings') {
      setPage('shows');
    }
  }

  return (
    <div>
      <header className="navbar">
        <div className="navbar-inner">
          <div className="row-gap">
            <button type="button" className="brand" onClick={() => setPage('shows')}>
              <span className="brand-mark">S</span>
              <span>SeatHold</span>
            </button>

            <nav className="nav-links" aria-label="Main navigation">
              <button
                type="button"
                className={`nav-btn ${page === 'shows' || page === 'seats' ? 'active' : ''}`}
                onClick={() => setPage('shows')}
              >
                Shows
              </button>

              {isCustomer && (
                <button
                  type="button"
                  className={`nav-btn ${page === 'bookings' ? 'active' : ''}`}
                  onClick={() => setPage('bookings')}
                >
                  My Bookings
                </button>
              )}

              {isAdmin && (
                <button
                  type="button"
                  className={`nav-btn ${page === 'admin' ? 'active' : ''}`}
                  onClick={() => setPage('admin')}
                >
                  Admin Dashboard
                </button>
              )}
            </nav>
          </div>

          <div className="nav-right">
            {session ? (
              <>
                <div className="user-pill">
                  <span>{session.email}</span>
                  <span className={`role-tag ${isAdmin ? 'role-admin' : 'role-customer'}`}>
                    {isAdmin ? 'Admin' : 'Customer'}
                  </span>
                </div>
                <button type="button" className="btn btn-sm" onClick={handleLogout}>
                  Sign Out
                </button>
              </>
            ) : (
              <button
                type="button"
                className="btn btn-primary btn-sm"
                onClick={() => setPage('auth')}
              >
                Sign In
              </button>
            )}
          </div>
        </div>
      </header>

      <main className="container">
        {page === 'auth' && (
          <AuthPage client={client} onLoginSuccess={handleLoginSuccess} />
        )}

        {page === 'admin' && isAdmin && <AdminPage client={client} />}

        {page === 'admin' && !isAdmin && (
          <div className="card empty-state">
            <h2 style={{ margin: '0 0 8px' }}>Admin access required</h2>
            <p style={{ margin: '0 0 16px' }}>
              Only Admin accounts can create venues and publish shows.
            </p>
            <button type="button" className="btn btn-primary" onClick={() => setPage('auth')}>
              Sign in as Admin
            </button>
          </div>
        )}

        {page === 'shows' && (
          <ShowsPage
            client={client}
            isAdmin={isAdmin}
            onSelectShow={(show) => {
              setSelectedShow(show);
              setPage('seats');
            }}
            onGoToSignIn={() => setPage('auth')}
            onGoToAdmin={() => setPage('admin')}
          />
        )}

        {page === 'seats' && selectedShow && (
          <ShowSeatsPage
            client={client}
            show={selectedShow}
            isCustomer={isCustomer}
            isAuthenticated={Boolean(session)}
            onBack={() => setPage('shows')}
            onGoToSignIn={() => setPage('auth')}
            onGoToBookings={() => setPage('bookings')}
          />
        )}

        {page === 'bookings' && isCustomer && (
          <MyBookingsPage client={client} onBrowseShows={() => setPage('shows')} />
        )}
      </main>

      <footer className="footer-bar">
        <div className="row-gap">
          <span>SeatHold Ticket Booking</span>
          <span>•</span>
          <a
            href={`${DEFAULT_API_URL.replace(/\/+$/, '')}/swagger/index.html`}
            target="_blank"
            rel="noreferrer"
            style={{ color: '#2563eb', textDecoration: 'none', fontWeight: 500 }}
          >
            API Docs (Swagger)
          </a>
        </div>
        <div className="row-gap">
          <span
            className={`status-dot ${apiOnline ? 'dot-ok' : 'dot-err'}`}
            title="API connection status"
          />
          <span>
            {apiOnline === null
              ? 'Checking API...'
              : apiOnline
                ? `System Healthy (DB: ${health?.database ?? 'OK'}, Redis: ${health?.redis ?? 'OK'})`
                : 'API Offline — start SeatHold.Api on port 5000'}
          </span>
          <button
            type="button"
            className="nav-btn"
            style={{ padding: '2px 8px', fontSize: '0.78rem' }}
            onClick={() => void checkHealth()}
          >
            Recheck
          </button>
        </div>
      </footer>
    </div>
  );
}
