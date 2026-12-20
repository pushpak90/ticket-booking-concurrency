import { type FormEvent, useState } from 'react';
import { ApiError, SeatHoldClient } from '../api/client';
import type { ProblemDetails } from '../types/api';
import { ErrorBanner } from '../components/ErrorBanner';

interface AuthPageProps {
  client: SeatHoldClient;
  onLoginSuccess: (accessToken: string) => void;
}

export function AuthPage({ client, onLoginSuccess }: AuthPageProps) {
  const [mode, setMode] = useState<'login' | 'register'>('login');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [displayName, setDisplayName] = useState('');
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<{ message: string; problem?: ProblemDetails } | null>(null);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setNotice(null);
    setError(null);

    try {
      if (mode === 'register') {
        const created = await client.register({ email, password, displayName });
        setNotice(`Account created for ${created.email}. Sign in now to continue.`);
        setMode('login');
        setDisplayName('');
      } else {
        const res = await client.login({ email, password });
        onLoginSuccess(res.accessToken);
      }
    } catch (err) {
      if (err instanceof ApiError) {
        setError({ message: err.message, problem: err.problem });
      } else if (err instanceof Error) {
        setError({ message: err.message });
      } else {
        setError({ message: 'Unable to complete request.' });
      }
    } finally {
      setBusy(false);
    }
  }

  function fillDemoAccount(role: 'admin' | 'customer') {
    setMode('login');
    setError(null);
    setNotice(null);
    if (role === 'admin') {
      setEmail('admin@seathold.local');
      setPassword('Admin@12345');
    } else {
      setEmail('customer@seathold.local');
      setPassword('Customer@12345');
    }
  }

  return (
    <div className="auth-wrapper">
      <div className="card">
        <h1 style={{ margin: '0 0 6px', fontSize: '1.4rem' }}>
          {mode === 'login' ? 'Welcome back' : 'Create your account'}
        </h1>
        <p className="page-subtitle" style={{ marginBottom: 18 }}>
          {mode === 'login'
            ? 'Sign in to browse shows, manage venues (Admin), or reserve seats.'
            : 'Register as a customer to hold and book seats.'}
        </p>

        <div className="auth-tabs">
          <button
            type="button"
            className={`auth-tab ${mode === 'login' ? 'active' : ''}`}
            onClick={() => {
              setMode('login');
              setError(null);
            }}
          >
            Sign In
          </button>
          <button
            type="button"
            className={`auth-tab ${mode === 'register' ? 'active' : ''}`}
            onClick={() => {
              setMode('register');
              setError(null);
              setNotice(null);
            }}
          >
            Create Account
          </button>
        </div>

        <form className="form-stack" onSubmit={handleSubmit}>
          {mode === 'register' && (
            <div className="field">
              <label htmlFor="displayName">Full Name</label>
              <input
                id="displayName"
                type="text"
                value={displayName}
                onChange={(e) => setDisplayName(e.target.value)}
                placeholder="Ana Silva"
                required
              />
            </div>
          )}

          <div className="field">
            <label htmlFor="email">Email Address</label>
            <input
              id="email"
              type="email"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              placeholder="you@example.com"
              required
            />
          </div>

          <div className="field">
            <label htmlFor="password">Password</label>
            <input
              id="password"
              type="password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              placeholder={
                mode === 'register'
                  ? 'At least 8 chars (upper, lower, number, symbol)'
                  : 'Enter your password'
              }
              required
            />
          </div>

          <button type="submit" className="btn btn-primary" disabled={busy}>
            {busy
              ? 'Please wait...'
              : mode === 'login'
                ? 'Sign In'
                : 'Create Account'}
          </button>
        </form>

        {notice && <div className="alert alert-success">{notice}</div>}
        {error && <ErrorBanner message={error.message} problem={error.problem} />}

        <div className="demo-box">
          <div className="demo-box-title">Development Demo Accounts</div>
          <div className="row-gap">
            <button type="button" className="btn btn-sm" onClick={() => fillDemoAccount('admin')}>
              Use Admin Demo
            </button>
            <button
              type="button"
              className="btn btn-sm"
              onClick={() => fillDemoAccount('customer')}
            >
              Use Customer Demo
            </button>
          </div>
        </div>
      </div>
    </div>
  );
}
