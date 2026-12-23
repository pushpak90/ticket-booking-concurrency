import type {
  ApiCallTrace,
  BookingResponse,
  CreateBookingRequest,
  CreateShowRequest,
  CreateShowResponse,
  CreateVenueRequest,
  CreateVenueResponse,
  HealthResponse,
  HoldSeatsRequest,
  HoldSeatsResponse,
  LoginRequest,
  LoginResponse,
  PagedResponse,
  ProblemDetails,
  RegisterRequest,
  RegisterResponse,
  ReleaseHoldsRequest,
  SeatMapResponse,
  ShowListItemDto
} from '../types/api';

export class ApiError extends Error {
  public readonly status: number;
  public readonly problem?: ProblemDetails;

  constructor(message: string, status: number, problem?: ProblemDetails) {
    super(message);
    this.status = status;
    this.problem = problem;
  }
}

export type TraceListener = (trace: ApiCallTrace) => void;

export class SeatHoldClient {
  private readonly baseUrl: string;
  private readonly token: string | null;
  private readonly onTrace?: TraceListener;

  constructor(baseUrl: string, token: string | null, onTrace?: TraceListener) {
    this.baseUrl = baseUrl.replace(/\/+$/, '');
    this.token = token;
    this.onTrace = onTrace;
  }

  getHealth(): Promise<HealthResponse> {
    return this.request<HealthResponse>('GET', '/health');
  }

  register(payload: RegisterRequest): Promise<RegisterResponse> {
    return this.request<RegisterResponse>('POST', '/api/v1/auth/register', payload);
  }

  login(payload: LoginRequest): Promise<LoginResponse> {
    return this.request<LoginResponse>('POST', '/api/v1/auth/login', payload);
  }

  createVenue(payload: CreateVenueRequest): Promise<CreateVenueResponse> {
    return this.request<CreateVenueResponse>('POST', '/api/v1/admin/venues', payload, true);
  }

  createShow(payload: CreateShowRequest): Promise<CreateShowResponse> {
    return this.request<CreateShowResponse>('POST', '/api/v1/admin/shows', payload, true);
  }

  getShows(pageNumber: number, pageSize: number): Promise<PagedResponse<ShowListItemDto>> {
    return this.request<PagedResponse<ShowListItemDto>>(
      'GET',
      `/api/v1/shows?pageNumber=${pageNumber}&pageSize=${pageSize}`
    );
  }

  getSeatMap(showId: string): Promise<SeatMapResponse> {
    return this.request<SeatMapResponse>('GET', `/api/v1/shows/${showId}/seats`);
  }

  holdSeats(showId: string, payload: HoldSeatsRequest): Promise<HoldSeatsResponse> {
    return this.request<HoldSeatsResponse>('POST', `/api/v1/shows/${showId}/holds`, payload, true);
  }

  releaseHolds(showId: string, payload: ReleaseHoldsRequest): Promise<void> {
    return this.request<void>('DELETE', `/api/v1/shows/${showId}/holds`, payload, true);
  }

  createBooking(payload: CreateBookingRequest): Promise<BookingResponse> {
    return this.request<BookingResponse>('POST', '/api/v1/bookings', payload, true);
  }

  getMyBookings(pageNumber: number, pageSize: number): Promise<PagedResponse<BookingResponse>> {
    return this.request<PagedResponse<BookingResponse>>(
      'GET',
      `/api/v1/bookings/my?pageNumber=${pageNumber}&pageSize=${pageSize}`,
      undefined,
      true
    );
  }

  cancelBooking(bookingId: string): Promise<BookingResponse> {
    return this.request<BookingResponse>(
      'POST',
      `/api/v1/bookings/${bookingId}/cancel`,
      undefined,
      true
    );
  }

  private async request<T>(
    method: string,
    path: string,
    body?: unknown,
    sendAuth = false
  ): Promise<T> {
    const url = `${this.baseUrl}${path}`;
    const headers: Record<string, string> = {};

    if (body !== undefined) {
      headers['Content-Type'] = 'application/json';
    }

    if ((sendAuth || this.token) && this.token) {
      headers['Authorization'] = `Bearer ${this.token}`;
    }

    const response = await fetch(url, {
      method,
      headers,
      body: body !== undefined ? JSON.stringify(body) : undefined
    });

    const text = await response.text();
    let parsed: unknown = null;
    if (text) {
      try {
        parsed = JSON.parse(text);
      } catch {
        parsed = text;
      }
    }

    this.onTrace?.({
      method,
      url,
      status: response.status,
      ok: response.ok,
      body: parsed,
      timestamp: new Date().toLocaleTimeString()
    });

    if (!response.ok) {
      const problem =
        parsed && typeof parsed === 'object' ? (parsed as ProblemDetails) : undefined;
      const message =
        problem?.detail ?? problem?.title ?? `Request failed with status ${response.status}`;
      throw new ApiError(message, response.status, problem);
    }

    return parsed as T;
  }
}
