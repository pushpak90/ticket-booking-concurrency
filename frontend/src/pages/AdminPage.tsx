import { type FormEvent, useCallback, useEffect, useState } from 'react';
import { ApiError, SeatHoldClient } from '../api/client';
import type {
  CreateVenueResponse,
  PagedResponse,
  ProblemDetails,
  ShowListItemDto
} from '../types/api';
import { ErrorBanner } from '../components/ErrorBanner';

interface AdminPageProps {
  client: SeatHoldClient;
}

const KNOWN_VENUES_KEY = 'seathold_known_venues';

function defaultFutureLocalDateTime(): string {
  const tomorrow = new Date(Date.now() + 24 * 60 * 60 * 1000);
  const offsetMs = tomorrow.getTimezoneOffset() * 60 * 1000;
  return new Date(tomorrow.getTime() - offsetMs).toISOString().slice(0, 16);
}

function loadSavedVenues(): CreateVenueResponse[] {
  try {
    const raw = localStorage.getItem(KNOWN_VENUES_KEY);
    return raw ? (JSON.parse(raw) as CreateVenueResponse[]) : [];
  } catch {
    return [];
  }
}

export function AdminPage({ client }: AdminPageProps) {
  // Venues
  const [venueName, setVenueName] = useState('');
  const [rowsInput, setRowsInput] = useState('A, B, C');
  const [seatsPerRow, setSeatsPerRow] = useState(10);
  const [venueBusy, setVenueBusy] = useState(false);
  const [venueSuccess, setVenueSuccess] = useState<string | null>(null);
  const [venueError, setVenueError] = useState<{ message: string; problem?: ProblemDetails } | null>(null);

  const [knownVenues, setKnownVenues] = useState<CreateVenueResponse[]>(loadSavedVenues);

  // Shows
  const [selectedVenueId, setSelectedVenueId] = useState(() => loadSavedVenues()[0]?.id ?? '');
  const [useManualVenueId, setUseManualVenueId] = useState(() => loadSavedVenues().length === 0);
  const [showTitle, setShowTitle] = useState('');
  const [startsAt, setStartsAt] = useState(defaultFutureLocalDateTime);
  const [price, setPrice] = useState('25.00');
  const [showBusy, setShowBusy] = useState(false);
  const [showSuccess, setShowSuccess] = useState<string | null>(null);
  const [showError, setShowError] = useState<{ message: string; problem?: ProblemDetails } | null>(null);

  // Shows table
  const [pageNumber, setPageNumber] = useState(1);
  const [showsPage, setShowsPage] = useState<PagedResponse<ShowListItemDto> | null>(null);
  const [showsLoading, setShowsLoading] = useState(true);

  const parsedRows = rowsInput
    .split(',')
    .map((r) => r.trim())
    .filter((r) => r.length > 0);
  const previewSeatCount = parsedRows.length * Math.max(0, seatsPerRow);

  const loadShows = useCallback(
    async (page = pageNumber) => {
      setShowsLoading(true);
      try {
        const data = await client.getShows(page, 10);
        setShowsPage(data);
      } finally {
        setShowsLoading(false);
      }
    },
    [client, pageNumber]
  );

  useEffect(() => {
    void loadShows(pageNumber);
  }, [loadShows, pageNumber]);

  async function handleCreateVenue(e: FormEvent) {
    e.preventDefault();
    setVenueBusy(true);
    setVenueSuccess(null);
    setVenueError(null);

    try {
      const created = await client.createVenue({
        name: venueName,
        rows: parsedRows,
        seatsPerRow: Number(seatsPerRow)
      });

      const updated = [created, ...knownVenues.filter((v) => v.id !== created.id)];
      setKnownVenues(updated);
      localStorage.setItem(KNOWN_VENUES_KEY, JSON.stringify(updated));

      setSelectedVenueId(created.id);
      setUseManualVenueId(false);
      setVenueName('');
      setVenueSuccess(`Venue "${created.name}" created with ${created.seatCount} seats.`);
    } catch (err) {
      if (err instanceof ApiError) {
        setVenueError({ message: err.message, problem: err.problem });
      } else {
        setVenueError({ message: err instanceof Error ? err.message : 'Failed to create venue.' });
      }
    } finally {
      setVenueBusy(false);
    }
  }

  async function handleCreateShow(e: FormEvent) {
    e.preventDefault();
    setShowBusy(true);
    setShowSuccess(null);
    setShowError(null);

    const parsedDate = new Date(startsAt);
    if (Number.isNaN(parsedDate.getTime())) {
      setShowError({ message: 'Please enter a valid date and time.' });
      setShowBusy(false);
      return;
    }

    try {
      const created = await client.createShow({
        venueId: selectedVenueId.trim(),
        title: showTitle,
        startsAt: parsedDate.toISOString(),
        price: Number(price)
      });

      setShowTitle('');
      setShowSuccess(`Show "${created.title}" published with ${created.seatCount} available seats.`);
      setPageNumber(1);
      await loadShows(1);
    } catch (err) {
      if (err instanceof ApiError) {
        setShowError({ message: err.message, problem: err.problem });
      } else {
        setShowError({ message: err instanceof Error ? err.message : 'Failed to create show.' });
      }
    } finally {
      setShowBusy(false);
    }
  }

  return (
    <div>
      <div className="page-header">
        <div>
          <h1>Admin Dashboard</h1>
          <p className="page-subtitle">
            Create venues with seat layouts, publish shows, and manage scheduled events.
          </p>
        </div>
      </div>

      <div className="admin-grid">
        {/* Create Venue */}
        <section className="card">
          <h2 style={{ margin: '0 0 4px', fontSize: '1.1rem' }}>Create Venue</h2>
          <p className="hint" style={{ margin: '0 0 16px' }}>
            Defines the physical rows and seats generated for shows at this venue.
          </p>

          <form className="form-stack" onSubmit={handleCreateVenue}>
            <div className="field">
              <label htmlFor="venueName">Venue Name</label>
              <input
                id="venueName"
                type="text"
                value={venueName}
                onChange={(e) => setVenueName(e.target.value)}
                placeholder="Main Auditorium"
                required
              />
            </div>

            <div className="form-row">
              <div className="field">
                <label htmlFor="rowsInput">Rows (comma-separated)</label>
                <input
                  id="rowsInput"
                  type="text"
                  value={rowsInput}
                  onChange={(e) => setRowsInput(e.target.value)}
                  placeholder="A, B, C"
                  required
                />
              </div>

              <div className="field">
                <label htmlFor="seatsPerRow">Seats per Row</label>
                <input
                  id="seatsPerRow"
                  type="number"
                  min={1}
                  max={200}
                  value={seatsPerRow}
                  onChange={(e) => setSeatsPerRow(Number(e.target.value))}
                  required
                />
              </div>
            </div>

            <div className="hint">
              Preview: <strong>{parsedRows.length}</strong> rows × <strong>{seatsPerRow}</strong> seats ={' '}
              <strong>{previewSeatCount}</strong> total seats
            </div>

            <button type="submit" className="btn btn-primary" disabled={venueBusy}>
              {venueBusy ? 'Creating Venue...' : 'Create Venue'}
            </button>
          </form>

          {venueSuccess && <div className="alert alert-success">{venueSuccess}</div>}
          {venueError && <ErrorBanner message={venueError.message} problem={venueError.problem} />}
        </section>

        {/* Create Show */}
        <section className="card">
          <h2 style={{ margin: '0 0 4px', fontSize: '1.1rem' }}>Create Show</h2>
          <p className="hint" style={{ margin: '0 0 16px' }}>
            Creates the show and initializes all venue seats as Available.
          </p>

          <form className="form-stack" onSubmit={handleCreateShow}>
            <div className="field">
              <div className="row-gap" style={{ justifyContent: 'space-between' }}>
                <label htmlFor="showVenue">Venue</label>
                {knownVenues.length > 0 && (
                  <button
                    type="button"
                    className="nav-btn"
                    style={{ padding: '2px 8px', fontSize: '0.78rem' }}
                    onClick={() => setUseManualVenueId((v) => !v)}
                  >
                    {useManualVenueId ? 'Select from saved venues' : 'Enter Venue ID manually'}
                  </button>
                )}
              </div>

              {!useManualVenueId && knownVenues.length > 0 ? (
                <select
                  id="showVenue"
                  value={selectedVenueId}
                  onChange={(e) => setSelectedVenueId(e.target.value)}
                  required
                >
                  {knownVenues.map((v) => (
                    <option key={v.id} value={v.id}>
                      {v.name} ({v.seatCount} seats)
                    </option>
                  ))}
                </select>
              ) : (
                <input
                  id="showVenue"
                  type="text"
                  value={selectedVenueId}
                  onChange={(e) => setSelectedVenueId(e.target.value)}
                  placeholder="Create a venue first or paste Venue GUID"
                  required
                />
              )}
            </div>

            <div className="field">
              <label htmlFor="showTitle">Show Title</label>
              <input
                id="showTitle"
                type="text"
                value={showTitle}
                onChange={(e) => setShowTitle(e.target.value)}
                placeholder="Evening Concert"
                required
              />
            </div>

            <div className="form-row">
              <div className="field">
                <label htmlFor="startsAt">Starts At</label>
                <input
                  id="startsAt"
                  type="datetime-local"
                  value={startsAt}
                  onChange={(e) => setStartsAt(e.target.value)}
                  required
                />
              </div>

              <div className="field">
                <label htmlFor="price">Ticket Price ($)</label>
                <input
                  id="price"
                  type="number"
                  step="0.01"
                  min="0.01"
                  value={price}
                  onChange={(e) => setPrice(e.target.value)}
                  required
                />
              </div>
            </div>

            <button type="submit" className="btn btn-primary" disabled={showBusy}>
              {showBusy ? 'Publishing Show...' : 'Publish Show'}
            </button>
          </form>

          {showSuccess && <div className="alert alert-success">{showSuccess}</div>}
          {showError && <ErrorBanner message={showError.message} problem={showError.problem} />}
        </section>
      </div>

      {/* Scheduled Shows Table */}
      <section className="card">
        <div className="row-gap" style={{ justifyContent: 'space-between', marginBottom: 12 }}>
          <h2 style={{ margin: 0, fontSize: '1.1rem' }}>Published Shows</h2>
          <button
            type="button"
            className="btn btn-sm"
            onClick={() => void loadShows(pageNumber)}
            disabled={showsLoading}
          >
            {showsLoading ? 'Loading...' : 'Refresh'}
          </button>
        </div>

        {showsPage && showsPage.items.length === 0 ? (
          <div className="empty-state">No shows published yet.</div>
        ) : (
          <>
            <table>
              <thead>
                <tr>
                  <th>Title</th>
                  <th>Venue</th>
                  <th>Date &amp; Time</th>
                  <th>Price</th>
                  <th>Show ID</th>
                </tr>
              </thead>
              <tbody>
                {showsPage?.items.map((show) => (
                  <tr key={show.id}>
                    <td>
                      <strong>{show.title}</strong>
                    </td>
                    <td>{show.venueName}</td>
                    <td>{new Date(show.startsAt).toLocaleString()}</td>
                    <td>${show.price.toFixed(2)}</td>
                    <td className="mono">{show.id}</td>
                  </tr>
                ))}
              </tbody>
            </table>

            {showsPage && (
              <div className="pagination">
                <span className="hint">
                  Page {showsPage.pageNumber} of {Math.max(1, showsPage.totalPages)} ({showsPage.totalCount}{' '}
                  shows)
                </span>
                <div className="row-gap">
                  <button
                    type="button"
                    className="btn btn-sm"
                    disabled={pageNumber <= 1 || showsLoading}
                    onClick={() => setPageNumber((p) => p - 1)}
                  >
                    Previous
                  </button>
                  <button
                    type="button"
                    className="btn btn-sm"
                    disabled={pageNumber >= showsPage.totalPages || showsLoading}
                    onClick={() => setPageNumber((p) => p + 1)}
                  >
                    Next
                  </button>
                </div>
              </div>
            )}
          </>
        )}
      </section>
    </div>
  );
}
