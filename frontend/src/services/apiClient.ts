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
