export interface HealthResponse {
  status: string;
  database: string;
  redis: string;
}

export interface RegisterRequest {
  email: string;
  password: string;
  displayName: string;
}

export interface RegisterResponse {
  userId: string;
  email: string;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface LoginResponse {
  accessToken: string;
  expiresAt: string;
}

export interface CreateVenueRequest {
  name: string;
  rows: string[];
  seatsPerRow: number;
}

export interface CreateVenueResponse {
  id: string;
  name: string;
  seatCount: number;
}

export interface CreateShowRequest {
  venueId: string;
  title: string;
  startsAt: string;
  price: number;
}

export interface CreateShowResponse {
  id: string;
  title: string;
  seatCount: number;
}

export interface ShowListItemDto {
  id: string;
  title: string;
  startsAt: string;
  price: number;
  venueName: string;
}

export interface PagedResponse<T> {
  items: T[];
  totalCount: number;
  pageNumber: number;
  pageSize: number;
  totalPages: number;
}

export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  traceId?: string;
  errors?: Record<string, string[]>;
  unavailableSeatIds?: string[];
}

export interface ApiCallTrace {
  method: string;
  url: string;
  status: number;
  ok: boolean;
  body: unknown;
  timestamp: string;
}
