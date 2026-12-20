export interface DecodedJwt {
  userId: string;
  email: string;
  roles: string[];
  expiresAt?: Date;
}

const ROLE_CLAIM = 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role';

export function decodeJwt(token: string): DecodedJwt | null {
  try {
    const parts = token.split('.');
    if (parts.length !== 3) {
      return null;
    }

    const base64 = parts[1].replace(/-/g, '+').replace(/_/g, '/');
    const padded = base64.padEnd(base64.length + ((4 - (base64.length % 4)) % 4), '=');
    const payload = JSON.parse(atob(padded)) as Record<string, unknown>;

    const rawRoles = payload[ROLE_CLAIM] ?? payload['role'];
    const roles = Array.isArray(rawRoles)
      ? rawRoles.map(String)
      : typeof rawRoles === 'string'
        ? [rawRoles]
        : [];

    const exp = typeof payload['exp'] === 'number' ? new Date(payload['exp'] * 1000) : undefined;

    return {
      userId: String(payload['sub'] ?? ''),
      email: String(payload['email'] ?? ''),
      roles,
      expiresAt: exp
    };
  } catch {
    return null;
  }
}
