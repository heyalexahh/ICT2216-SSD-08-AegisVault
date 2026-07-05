// Dedicated client for the transaction backend endpoints built in the C#
// API (TransactionController: POST/GET /api/transactions, GET /api/transactions/{id}).
//
// Deliberately excludes:
//   - Anything from RiskEvaluation / risk-threshold endpoints (risk evaluation side, out of scope here)
//
// ASSUMPTIONS (I don't have your real appServices.ts / auth setup to check against):
//   - API_BASE_URL comes from an env var; adjust the fallback below if your
//     dev proxy or base path differs.
//   - Auth is cookie-based (credentials: "include"). If your app instead
//     attaches a bearer token (e.g. from useAuth()), swap the commented
//     Authorization line in `request()` below for the real token source.

const API_BASE_URL = import.meta.env.VITE_API_BASE_URL ?? "";

export type NetworkType = "SEPOLIA" | "HOLESKY";

export type TransactionStatus =
  | "SUBMITTED"
  | "PENDING_APPROVAL"
  | "APPROVED"
  | "REJECTED"
  | "FLAGGED";

export interface SubmitTransactionRequest {
  walletProfileId: string;
  amount: number;
  networkType: NetworkType;
  recipientAddress: string;
  transactionTimestamp: string; // ISO 8601
}

export interface TransactionResponse {
  transactionId: string;
  walletProfileId: string;
  amount: number;
  networkType: NetworkType;
  transactionHash: string | null;
  recipientAddress: string | null;
  transactionTimestamp: string | null;
  transactionStatus: TransactionStatus;
  // Present in the payload but intentionally unused by the UI for now,
  // since risk evaluation display is out of scope for this pass.
  riskLevel: string | null;
  riskScore: number | null;
  pendingReauthChallengeId: string | null;
}

export interface ApproveTransactionRequest {
  reauthChallengeId: string;
  authenticatorCode: string;
  remarks?: string;
}

export interface RejectTransactionRequest {
  reauthChallengeId: string;
  remarks?: string;
}

export interface TransactionHistoryQuery {
  walletProfileId?: string;
  fromDate?: string;
  toDate?: string;
  riskFilter?: TransactionStatus;
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`${API_BASE_URL}${path}`, {
    ...init,
    credentials: "include", // ASSUMPTION: cookie-based auth — swap for an Authorization header if your app uses bearer tokens
    headers: {
      "Content-Type": "application/json",
      ...init?.headers,
    },
  });

  if (!response.ok) {
    const body = await response.json().catch(() => null);
    throw new Error(body?.error ?? `Request to ${path} failed with status ${response.status}`);
  }

  return response.status === 204 ? (undefined as T) : response.json();
}

export const transactionApiClient = {
  submitTransaction(payload: SubmitTransactionRequest): Promise<TransactionResponse> {
    return request<TransactionResponse>("/api/transactions", {
      method: "POST",
      body: JSON.stringify(payload),
    });
  },

  getTransaction(transactionId: string): Promise<TransactionResponse> {
    return request<TransactionResponse>(`/api/transactions/${transactionId}`);
  },

  getTransactionHistory(query: TransactionHistoryQuery = {}): Promise<TransactionResponse[]> {
    const params = new URLSearchParams();
    if (query.walletProfileId) params.set("walletProfileId", query.walletProfileId);
    if (query.fromDate) params.set("fromDate", query.fromDate);
    if (query.toDate) params.set("toDate", query.toDate);
    if (query.riskFilter) params.set("riskFilter", query.riskFilter);

    const queryString = params.toString();
    return request<TransactionResponse[]>(`/api/transactions${queryString ? `?${queryString}` : ""}`);
  },

  approveTransaction(transactionId: string, payload: ApproveTransactionRequest): Promise<void> {
    return request<void>(`/api/transactions/${transactionId}/approve`, {
      method: "POST",
      body: JSON.stringify(payload),
    });
  },

  rejectTransaction(transactionId: string, payload: RejectTransactionRequest): Promise<void> {
    return request<void>(`/api/transactions/${transactionId}/reject`, {
      method: "POST",
      body: JSON.stringify(payload),
    });
  },
};
