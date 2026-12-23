import { useCallback, useEffect, useMemo, useState } from 'react';
import { ApiError, SeatHoldClient } from '../api/client';
import { ErrorBanner } from '../components/ErrorBanner';
import type { ProblemDetails, SeatMapItemDto, ShowListItemDto } from '../types/api';

interface ShowSeatsPageProps {
  client: SeatHoldClient;
  show: ShowListItemDto;
  isCustomer: boolean;
  isAuthenticated: boolean;
  onBack: () => void;
  onGoToSignIn: () => void;
  onGoToBookings: () => void;
}

export function ShowSeatsPage({
  client,
  show,
  isCustomer,
  isAuthenticated,
  onBack,
  onGoToSignIn,
  onGoToBookings
}: ShowSeatsPageProps) {
  const [seats, setSeats] = useState<SeatMapItemDto[]>([]);
  const [selectedIds, setSelectedIds] = useState<string[]>([]);
  const [selectedReleaseIds, setSelectedReleaseIds] = useState<string[]>([]);
  const [secondsLeft, setSecondsLeft] = useState<number>(0);
  const [conflictIds, setConflictIds] = useState<string[]>([]);

  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [confirmedBookingId, setConfirmedBookingId] = useState<string | null>(null);
  const [error, setError] = useState<{ message: string; problem?: ProblemDetails } | null>(null);

  const loadSeatMap = useCallback(async () => {
    setLoading(true);
    try {
      const data = await client.getSeatMap(show.id);
      setSeats(data.seats);
      const myIds = new Set(data.seats.filter((s) => s.heldByMe).map((s) => s.seatId));
      setSelectedReleaseIds((prev) => prev.filter((id) => myIds.has(id)));
    } catch (err) {
      if (err instanceof ApiError) {
        setError({ message: err.message, problem: err.problem });
      } else {
        setError({ message: err instanceof Error ? err.message : 'Failed to load seats.' });
      }
    } finally {
      setLoading(false);
    }
  }, [client, show.id]);

  useEffect(() => {
    void loadSeatMap();
  }, [loadSeatMap]);

  const myHeldSeats = useMemo(
    () => seats.filter((s) => s.status === 'Held' && s.heldByMe),
    [seats]
  );

  const earliestExpiryMs = useMemo(() => {
    const times = myHeldSeats
      .map((s) => (s.holdExpiresAt ? new Date(s.holdExpiresAt).getTime() : NaN))
      .filter((t) => !Number.isNaN(t));
    return times.length > 0 ? Math.min(...times) : null;
  }, [myHeldSeats]);

  useEffect(() => {
    if (earliestExpiryMs === null) {
      setSecondsLeft(0);
      return;
    }

    const tick = () => {
      const diff = Math.max(0, Math.ceil((earliestExpiryMs - Date.now()) / 1000));
      setSecondsLeft(diff);
      if (diff === 0) {
        void loadSeatMap();
      }
    };

    tick();
    const timer = window.setInterval(tick, 1000);
    return () => window.clearInterval(timer);
  }, [earliestExpiryMs, loadSeatMap]);

  const rows = useMemo(() => {
    const grouped = new Map<string, SeatMapItemDto[]>();
    for (const seat of seats) {
      const list = grouped.get(seat.row) ?? [];
      list.push(seat);
      grouped.set(seat.row, list);
    }
    return Array.from(grouped.entries());
  }, [seats]);

  function toggleSeat(seat: SeatMapItemDto) {
    if (seat.status === 'Booked') {
      return;
    }

    setConflictIds([]);

    if (seat.status === 'Held' && seat.heldByMe) {
      setSelectedReleaseIds((prev) =>
        prev.includes(seat.seatId)
          ? prev.filter((id) => id !== seat.seatId)
          : [...prev, seat.seatId]
      );
      return;
    }

    if (seat.status === 'Held') {
      return;
    }

    setSelectedIds((prev) =>
      prev.includes(seat.seatId)
        ? prev.filter((id) => id !== seat.seatId)
        : [...prev, seat.seatId]
    );
  }

  async function handleHoldSelected() {
    if (selectedIds.length === 0) {
      return;
    }

    setBusy(true);
    setNotice(null);
    setConfirmedBookingId(null);
    setError(null);
    setConflictIds([]);

    try {
      const res = await client.holdSeats(show.id, { seatIds: selectedIds });
      setSelectedIds([]);
      setNotice(`Held ${res.heldSeatIds.length} seat(s) until ${new Date(res.expiresAt).toLocaleTimeString()}.`);
      await loadSeatMap();
    } catch (err) {
      if (err instanceof ApiError) {
        setError({ message: err.message, problem: err.problem });
        if (err.problem?.unavailableSeatIds) {
          setConflictIds(err.problem.unavailableSeatIds);
        }
        await loadSeatMap();
      } else {
        setError({ message: err instanceof Error ? err.message : 'Hold failed.' });
      }
    } finally {
      setBusy(false);
    }
  }

  async function handleConfirmBooking() {
    const heldIds = myHeldSeats.map((s) => s.seatId);
    if (heldIds.length === 0) {
      return;
    }

    setBusy(true);
    setNotice(null);
    setConfirmedBookingId(null);
    setError(null);
    setConflictIds([]);

    try {
      const booking = await client.createBooking({
        showId: show.id,
        seatIds: heldIds
      });
      setSelectedReleaseIds([]);
      setConfirmedBookingId(booking.id);
      setNotice(
        `Booking confirmed! ${booking.seats.length} seat(s) booked for $${booking.totalAmount.toFixed(2)}.`
      );
      await loadSeatMap();
    } catch (err) {
      if (err instanceof ApiError) {
        setError({ message: err.message, problem: err.problem });
        if (err.problem?.unavailableSeatIds) {
          setConflictIds(err.problem.unavailableSeatIds);
        }
        await loadSeatMap();
      } else {
        setError({ message: err instanceof Error ? err.message : 'Booking failed.' });
      }
    } finally {
      setBusy(false);
    }
  }

  async function handleReleaseHolds() {
    const idsToRelease =
      selectedReleaseIds.length > 0
        ? selectedReleaseIds
        : myHeldSeats.map((s) => s.seatId);

    if (idsToRelease.length === 0) {
      return;
    }

    setBusy(true);
    setNotice(null);
    setError(null);

    try {
      await client.releaseHolds(show.id, { seatIds: idsToRelease });
      setSelectedReleaseIds([]);
      setNotice(`Released ${idsToRelease.length} seat hold(s).`);
      await loadSeatMap();
    } catch (err) {
      if (err instanceof ApiError) {
        setError({ message: err.message, problem: err.problem });
      } else {
        setError({ message: err instanceof Error ? err.message : 'Release failed.' });
      }
    } finally {
      setBusy(false);
    }
  }

  return (
    <div>
      <div className="page-header">
        <div>
          <button type="button" className="btn btn-sm" onClick={onBack} style={{ marginBottom: 10 }}>
            ← Back to Shows
          </button>
          <h1>{show.title}</h1>
          <p className="page-subtitle">
            {show.venueName} •{' '}
            {new Date(show.startsAt).toLocaleString(undefined, {
              dateStyle: 'medium',
              timeStyle: 'short'
            })}{' '}
            • ${show.price.toFixed(2)} / seat
          </p>
        </div>

        <button type="button" className="btn btn-sm" onClick={() => void loadSeatMap()} disabled={loading}>
          {loading ? 'Refreshing...' : 'Refresh Seats'}
        </button>
      </div>

      <div className="card">
        <div className="seat-legend">
          <span className="legend-item">
            <span className="legend-swatch seat-available" /> Available
          </span>
          <span className="legend-item">
            <span className="legend-swatch seat-selected" /> Selected
          </span>
          <span className="legend-item">
            <span className="legend-swatch seat-held-mine" /> Held by You
          </span>
          <span className="legend-item">
            <span className="legend-swatch seat-held" /> Held by Other
          </span>
          <span className="legend-item">
            <span className="legend-swatch seat-booked" /> Booked
          </span>
        </div>

        {loading && seats.length === 0 ? (
          <div className="empty-state">Loading seat map...</div>
        ) : (
          <div className="seat-rows">
            {rows.map(([rowLabel, rowSeats]) => (
              <div className="seat-row" key={rowLabel}>
                <div className="seat-row-label">{rowLabel}</div>
                <div className="seat-row-buttons">
                  {rowSeats.map((seat) => {
                    const isSelected = selectedIds.includes(seat.seatId);
                    const isSelectedForRelease = selectedReleaseIds.includes(seat.seatId);
                    const isMine = seat.status === 'Held' && seat.heldByMe;
                    const isConflict = conflictIds.includes(seat.seatId);

                    let cls = 'seat-btn ';
                    if (seat.status === 'Booked') {
                      cls += 'seat-booked';
                    } else if (isSelected || isSelectedForRelease) {
                      cls += 'seat-selected';
                    } else if (isMine) {
                      cls += 'seat-held-mine';
                    } else if (seat.status === 'Held') {
                      cls += 'seat-held';
                    } else {
                      cls += 'seat-available';
                    }

                    if (isConflict) {
                      cls += ' seat-conflict';
                    }

                    const disabled =
                      busy ||
                      seat.status === 'Booked' ||
                      (seat.status === 'Held' && !seat.heldByMe);

                    return (
                      <button
                        key={seat.seatId}
                        type="button"
                        className={cls}
                        disabled={disabled}
                        onClick={() => toggleSeat(seat)}
                        title={
                          isMine
                            ? `Row ${seat.row} Seat ${seat.number} (Held by you — click to select for release)`
                            : `Row ${seat.row} Seat ${seat.number} (${seat.status})`
                        }
                      >
                        {seat.row}
                        {seat.number}
                      </button>
                    );
                  })}
                </div>
              </div>
            ))}
          </div>
        )}

        <hr className="divider" />

        {!isAuthenticated ? (
          <div className="row-gap" style={{ justifyContent: 'space-between' }}>
            <span className="hint">Sign in as a Customer to hold seats.</span>
            <button type="button" className="btn btn-primary btn-sm" onClick={onGoToSignIn}>
              Sign In
            </button>
          </div>
        ) : !isCustomer ? (
          <div className="hint">
            You are signed in as Admin. Switch to a Customer account to hold seats.
          </div>
        ) : (
          <div className="row-gap" style={{ justifyContent: 'space-between' }}>
            <div className="row-gap">
              <button
                type="button"
                className="btn btn-primary"
                disabled={selectedIds.length === 0 || busy}
                onClick={() => void handleHoldSelected()}
              >
                Hold Selected ({selectedIds.length})
              </button>

              {myHeldSeats.length > 0 && (
                <>
                  <button
                    type="button"
                    className="btn btn-primary"
                    disabled={busy}
                    onClick={() => void handleConfirmBooking()}
                  >
                    Confirm Booking ({myHeldSeats.length} • $
                    {(myHeldSeats.length * show.price).toFixed(2)})
                  </button>

                  <button
                    type="button"
                    className="btn"
                    disabled={busy}
                    onClick={() => void handleReleaseHolds()}
                  >
                    {selectedReleaseIds.length > 0
                      ? `Release Selected (${selectedReleaseIds.length})`
                      : `Release My Holds (${myHeldSeats.length})`}
                  </button>
                </>
              )}
            </div>

            {secondsLeft > 0 && (
              <span className="hint">
                Hold expires in <strong>{secondsLeft}s</strong>
              </span>
            )}
          </div>
        )}

        {notice && (
          <div className="alert alert-success row-gap" style={{ justifyContent: 'space-between' }}>
            <span>{notice}</span>
            {confirmedBookingId && (
              <button type="button" className="btn btn-sm" onClick={onGoToBookings}>
                View My Bookings
              </button>
            )}
          </div>
        )}
        {error && <ErrorBanner message={error.message} problem={error.problem} />}
      </div>
    </div>
  );
}
