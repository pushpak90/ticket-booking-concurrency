import { useCallback, useEffect, useState } from 'react';
import { ApiError, SeatHoldClient } from '../api/client';
import { ErrorBanner } from '../components/ErrorBanner';
import type { BookingResponse, PagedResponse, ProblemDetails } from '../types/api';

interface MyBookingsPageProps {
  client: SeatHoldClient;
  onBrowseShows: () => void;
}

export function MyBookingsPage({ client, onBrowseShows }: MyBookingsPageProps) {
  const [pageNumber, setPageNumber] = useState(1);
  const [bookingsPage, setBookingsPage] = useState<PagedResponse<BookingResponse> | null>(null);
  const [loading, setLoading] = useState(true);
  const [busyId, setBusyId] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<{ message: string; problem?: ProblemDetails } | null>(null);

  const loadBookings = useCallback(
    async (page = pageNumber) => {
      setLoading(true);
      setError(null);
      try {
        const data = await client.getMyBookings(page, 10);
        setBookingsPage(data);
      } catch (err) {
        if (err instanceof ApiError) {
          setError({ message: err.message, problem: err.problem });
        } else {
          setError({ message: err instanceof Error ? err.message : 'Failed to load bookings.' });
        }
      } finally {
        setLoading(false);
      }
    },
    [client, pageNumber]
  );

  useEffect(() => {
    void loadBookings(pageNumber);
  }, [loadBookings, pageNumber]);

  async function handleCancel(bookingId: string) {
    setBusyId(bookingId);
    setNotice(null);
    setError(null);

    try {
      const updated = await client.cancelBooking(bookingId);
      setNotice(`Booking ${updated.id.slice(0, 8)}... cancelled and seats released.`);
      await loadBookings(pageNumber);
    } catch (err) {
      if (err instanceof ApiError) {
        setError({ message: err.message, problem: err.problem });
      } else {
        setError({ message: err instanceof Error ? err.message : 'Cancel failed.' });
      }
    } finally {
      setBusyId(null);
    }
  }

  return (
    <div>
      <div className="page-header">
        <div>
          <h1>My Bookings</h1>
          <p className="page-subtitle">View your confirmed and cancelled ticket reservations.</p>
        </div>
        <button
          type="button"
          className="btn btn-sm"
          onClick={() => void loadBookings(pageNumber)}
          disabled={loading}
        >
          {loading ? 'Refreshing...' : 'Refresh'}
        </button>
      </div>

      {notice && <div className="alert alert-success" style={{ marginBottom: 16 }}>{notice}</div>}
      {error && (
        <div style={{ marginBottom: 16 }}>
          <ErrorBanner message={error.message} problem={error.problem} />
        </div>
      )}

      {!loading && bookingsPage && bookingsPage.items.length === 0 ? (
        <div className="card empty-state">
          <h3 style={{ margin: '0 0 6px', color: '#0f172a' }}>No bookings yet</h3>
          <p style={{ margin: '0 0 16px' }}>
            Browse upcoming shows, hold seats, and confirm your booking.
          </p>
          <button type="button" className="btn btn-primary" onClick={onBrowseShows}>
            Browse Shows
          </button>
        </div>
      ) : (
        <div className="card">
          <table>
            <thead>
              <tr>
                <th>Booking</th>
                <th>Status</th>
                <th>Seats</th>
                <th>Total</th>
                <th>Created</th>
                <th>Action</th>
              </tr>
            </thead>
            <tbody>
              {bookingsPage?.items.map((booking) => {
                const isConfirmed = booking.status === 'Confirmed';
                return (
                  <tr key={booking.id}>
                    <td className="mono">{booking.id.slice(0, 8)}...</td>
                    <td>
                      <span
                        className={`role-tag ${isConfirmed ? 'role-customer' : ''}`}
                        style={
                          isConfirmed
                            ? { background: '#dcfce7', color: '#166534' }
                            : { background: '#f1f5f9', color: '#64748b' }
                        }
                      >
                        {booking.status}
                      </span>
                    </td>
                    <td>
                      {booking.seats.length > 0
                        ? booking.seats.map((s) => `${s.row}${s.number}`).join(', ')
                        : '—'}
                    </td>
                    <td>
                      <strong>${booking.totalAmount.toFixed(2)}</strong>
                    </td>
                    <td>{new Date(booking.createdAt).toLocaleString()}</td>
                    <td>
                      {isConfirmed ? (
                        <button
                          type="button"
                          className="btn btn-sm"
                          disabled={busyId === booking.id}
                          onClick={() => void handleCancel(booking.id)}
                        >
                          {busyId === booking.id ? 'Cancelling...' : 'Cancel Booking'}
                        </button>
                      ) : (
                        <span className="hint">Cancelled</span>
                      )}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>

          {bookingsPage && bookingsPage.totalCount > 0 && (
            <div className="pagination">
              <span className="hint">
                Page {bookingsPage.pageNumber} of {Math.max(1, bookingsPage.totalPages)} ({bookingsPage.totalCount}{' '}
                bookings)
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
                  disabled={pageNumber >= bookingsPage.totalPages || loading}
                  onClick={() => setPageNumber((p) => p + 1)}
                >
                  Next
                </button>
              </div>
            </div>
          )}
        </div>
      )}
    </div>
  );
}
