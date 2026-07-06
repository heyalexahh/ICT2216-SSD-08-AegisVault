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

<<<<<<< HEAD
// these return 401 normally (wrong TOTP etc), don't fire the session-expired redirect or the auth pages loop
=======
// Paths that legitimately return 401 as part of their normal flow (login before TOTP,
// verify-totp with wrong code, etc.). We must NOT trigger the session-expired redirect
// on these, otherwise the auth pages get stuck in a reload loop.
>>>>>>> origin/dev
const AUTH_PATHS_ALLOWED_401 = [
  "/api/WebPortal/login",
  "/api/WebPortal/verify-totp",
  "/api/WebPortal/logout",
];

type UnauthorizedHandler = () => void;
let unauthorizedHandler: UnauthorizedHandler | null = null;

<<<<<<< HEAD
// set by AuthContext, handles 401 from expired/revoked sessions
=======
// Called by AuthContext on mount. When a protected API call returns 401 (session cookie
// expired / revoked while localStorage still says the user is authenticated), this handler
// clears local state and hard-redirects to /session-expired so the user gets a friendly
// page instead of a blank one.
>>>>>>> origin/dev
export function setUnauthorizedHandler(handler: UnauthorizedHandler | null): void {
  unauthorizedHandler = handler;
}

export async function apiRequest<TResponse, TBody = unknown>(
  path: string,
  options: ApiRequestOptions<TBody> = {},
): Promise<TResponse> {
  const method = options.method ?? "GET";
  // FSR-2.3: echo the aegis_csrf cookie in a header on unsafe methods
  const csrfHeader: Record<string, string> = {};
  if (["POST", "PUT", "PATCH", "DELETE"].includes(method)) {
    const token = document.cookie.split("; ").find((row) => row.startsWith("aegis_csrf="))?.split("=")[1];
    if (token) csrfHeader["X-CSRF-Token"] = token;
  }
  const response = await fetch(`${apiBaseUrl}${path}`, {
    method,
    credentials: "include",
    signal: options.signal,
    headers: {
      Accept: "application/json",
      "Content-Type": "application/json",
      ...csrfHeader,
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

export async function apiFileRequest(path: string): Promise<{ blob: Blob; filename: string }> {
  const response = await fetch(`${apiBaseUrl}${path}`, {
    method: "GET",
    credentials: "include",
    headers: { Accept: "application/json" },
  });

  if (!response.ok) {
    if (response.status === 401 && !AUTH_PATHS_ALLOWED_401.includes(path)) {
      unauthorizedHandler?.();
    }
    throw new ApiError(response.status === 404 ? "The requested file is not available." : "The download could not be completed.", response.status);
  }

  const disposition = response.headers.get("content-disposition") ?? "";
  const match = /filename="?([^"]+)"?/i.exec(disposition);
  return {
    blob: await response.blob(),
    filename: match?.[1] ?? "aegisvault-audit-download.json",
  };
}
