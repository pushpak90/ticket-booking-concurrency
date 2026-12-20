import { useCallback, useEffect, useState } from 'react';
import { ApiError, SeatHoldClient } from '../api/client';
import type { PagedResponse, ShowListItemDto } from '../types/api';

interface ShowsPageProps {
  client: SeatHoldClient;
  isAdmin: boolean;
  onSelectShow: (show: ShowListItemDto) => void;
  onGoToSignIn: () => void;
  onGoToAdmin: () => void;
}

export function ShowsPage({
  client,
  isAdmin,
  onSelectShow,
  onGoToSignIn,
  onGoToAdmin
}: ShowsPageProps) {
  const [pageNumber, setPageNumber] = useState(1);
  const [pageSize, setPageSize] = useState(9);
  const [showsPage, setShowsPage] = useState<PagedResponse<ShowListItemDto> | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const loadShows = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const data = await client.getShows(pageNumber, pageSize);
      setShowsPage(data);
    } catch (err) {
      setError(err instanceof ApiError || err instanceof Error ? err.message : 'Failed to load shows.');
    } finally {
      setLoading(false);
    }
  }, [client, pageNumber, pageSize]);

  useEffect(() => {
    void loadShows();
  }, [loadShows]);

  return (
    <div>
      <div className="page-header">
        <div>
          <h1>Upcoming Shows</h1>
          <p className="page-subtitle">Browse scheduled events and venues.</p>
        </div>

        <div className="row-gap">
          <select
            value={pageSize}
            onChange={(e) => {
              setPageSize(Number(e.target.value));
              setPageNumber(1);
            }}
            aria-label="Shows per page"
            className="btn btn-sm"
          >
            <option value={6}>6 per page</option>
            <option value={9}>9 per page</option>
            <option value={20}>20 per page</option>
          </select>

          <button type="button" className="btn btn-sm" onClick={() => void loadShows()} disabled={loading}>
            {loading ? 'Refreshing...' : 'Refresh'}
          </button>

          {isAdmin && (
            <button type="button" className="btn btn-primary btn-sm" onClick={onGoToAdmin}>
              + Manage Venues &amp; Shows
            </button>
          )}
        </div>
      </div>

      {error && <div className="alert alert-error">{error}</div>}

      {!loading && showsPage && showsPage.items.length === 0 ? (
        <div className="card empty-state">
          <h3 style={{ margin: '0 0 6px', color: '#0f172a' }}>No shows scheduled yet</h3>
          <p style={{ margin: '0 0 16px' }}>
            {isAdmin
              ? 'Create a venue and add your first show from the Admin Dashboard.'
              : 'Sign in with an Admin account to create venues and publish shows.'}
          </p>
          {isAdmin ? (
            <button type="button" className="btn btn-primary" onClick={onGoToAdmin}>
              Open Admin Dashboard
            </button>
          ) : (
            <button type="button" className="btn btn-primary" onClick={onGoToSignIn}>
              Sign In
            </button>
          )}
        </div>
      ) : (
        <div className="shows-grid">
          {showsPage?.items.map((show) => (
            <article className="show-card" key={show.id}>
              <div>
                <div className="show-venue">{show.venueName}</div>
                <h2 className="show-title">{show.title}</h2>
                <div className="show-meta">
                  {new Date(show.startsAt).toLocaleString(undefined, {
                    dateStyle: 'medium',
                    timeStyle: 'short'
                  })}
                </div>
              </div>

              <div className="show-footer">
                <span className="price">${show.price.toFixed(2)}</span>
                <button
                  type="button"
                  className="btn btn-primary btn-sm"
                  onClick={() => onSelectShow(show)}
                >
                  Select Seats
                </button>
              </div>
            </article>
          ))}
        </div>
      )}

      {showsPage && showsPage.totalCount > 0 && (
        <div className="pagination">
          <span className="hint">
            Showing page {showsPage.pageNumber} of {Math.max(1, showsPage.totalPages)} ({showsPage.totalCount}{' '}
            total shows)
          </span>
          <div className="row-gap">
            <button
              type="button"
              className="btn btn-sm"
              disabled={pageNumber <= 1 || loading}
              onClick={() => setPageNumber((p) => p - 1)}
            >
              Previous
            </button>
            <button
              type="button"
              className="btn btn-sm"
              disabled={pageNumber >= showsPage.totalPages || loading}
              onClick={() => setPageNumber((p) => p + 1)}
            >
              Next
            </button>
          </div>
        </div>
      )}
    </div>
  );
}
