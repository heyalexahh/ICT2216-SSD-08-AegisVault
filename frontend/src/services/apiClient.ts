export type HttpMethod = "GET" | "POST" | "PUT" | "PATCH" | "DELETE";

export class ApiError extends Error {
  constructor(
    message: string,
    public readonly status: number,
    public readonly correlationId?: string,
  ) {
    super(message);
    this.name = "ApiError";
  }
}

export interface ApiRequestOptions<TBody> {
  method?: HttpMethod;
  body?: TBody;
  signal?: AbortSignal;
  headers?: HeadersInit;
}

const apiBaseUrl = import.meta.env.VITE_API_BASE_URL || "";

// Paths that legitimately return 401 as part of their normal flow (login before TOTP,
// verify-totp with wrong code, etc.). We must NOT trigger the session-expired redirect
// on these, otherwise the auth pages get stuck in a reload loop.
const AUTH_PATHS_ALLOWED_401 = [
  "/api/WebPortal/login",
  "/api/WebPortal/verify-totp",
  "/api/WebPortal/logout",
];

type UnauthorizedHandler = () => void;
let unauthorizedHandler: UnauthorizedHandler | null = null;

// Called by AuthContext on mount. When a protected API call returns 401 (session cookie
// expired / revoked while localStorage still says the user is authenticated), this handler
// clears local state and hard-redirects to /session-expired so the user gets a friendly
// page instead of a blank one.
export function setUnauthorizedHandler(handler: UnauthorizedHandler | null): void {
  unauthorizedHandler = handler;
}

export async function apiRequest<TResponse, TBody = unknown>(
  path: string,
  options: ApiRequestOptions<TBody> = {},
): Promise<TResponse> {
  const response = await fetch(`${apiBaseUrl}${path}`, {
    method: options.method ?? "GET",
    credentials: "include",
    signal: options.signal,
    headers: {
      Accept: "application/json",
      "Content-Type": "application/json",
      ...options.headers,
    },
    body: options.body === undefined ? undefined : JSON.stringify(options.body),
  });

  const correlationId =
    response.headers.get("x-correlation-id") ?? response.headers.get("x-request-id") ?? undefined;

  if (!response.ok) {
    let responseMessage: string | undefined;
    try {
      const payload = await response.clone().json() as { error?: string; message?: string; title?: string };
      responseMessage = payload.error ?? payload.message ?? payload.title;
    } catch {
      responseMessage = undefined;
    }

    if (response.status === 401 && !AUTH_PATHS_ALLOWED_401.includes(path)) {
      unauthorizedHandler?.();
    }

    const message =
      responseMessage ??
      (response.status === 401
        ? "Your session has expired. Please sign in again."
        : response.status === 403
          ? "You do not have permission to perform this action."
          : response.status === 429
            ? "Too many requests. Please wait before trying again."
            : response.status >= 500
              ? "The service is temporarily unavailable."
              : "The request could not be completed.");
    throw new ApiError(message, response.status, correlationId);
  }

  if (response.status === 204) {
    return undefined as TResponse;
  }

  return (await response.json()) as TResponse;
}

export async function apiBlobRequest<TBody = unknown>(
  path: string,
  options: ApiRequestOptions<TBody> = {},
): Promise<Blob> {
  const response = await fetch(`${apiBaseUrl}${path}`, {
    method: options.method ?? "GET",
    credentials: "include",
    signal: options.signal,
    headers: {
      Accept: "application/json",
      "Content-Type": "application/json",
      ...options.headers,
    },
    body: options.body === undefined ? undefined : JSON.stringify(options.body),
  });

  const correlationId =
    response.headers.get("x-correlation-id") ?? response.headers.get("x-request-id") ?? undefined;

  if (!response.ok) {
    let responseMessage: string | undefined;
    try {
      const payload = await response.clone().json() as { error?: string; message?: string; title?: string };
      responseMessage = payload.error ?? payload.message ?? payload.title;
    } catch {
      responseMessage = undefined;
    }

    if (response.status === 401 && !AUTH_PATHS_ALLOWED_401.includes(path)) {
      unauthorizedHandler?.();
    }

    const message =
      responseMessage ??
      (response.status === 401
        ? "Your session has expired. Please sign in again."
        : response.status === 403
          ? "You do not have permission to perform this action."
          : response.status === 429
            ? "Too many requests. Please wait before trying again."
            : response.status >= 500
              ? "The service is temporarily unavailable."
              : "The request could not be completed.");
    throw new ApiError(message, response.status, correlationId);
  }

  return response.blob();
}
