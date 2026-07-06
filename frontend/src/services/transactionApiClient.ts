// client for TransactionController endpoints, risk/threshold stuff is out of scope here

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
  // unused by the UI for now, risk display is out of scope
  riskLevel: string | null;
  riskScore: number | null;
  pendingReauthChallengeId: string | null;
}

export interface ApproveTransactionRequest {
  reauthChallengeId: string;
  // FR-4.4: approval needs password + TOTP
  password: string;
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
  statusFilter?: TransactionStatus;
  // FR-5.1: filter by risk classification
  riskLevel?: "LOW" | "MEDIUM" | "HIGH" | "CRITICAL";
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`${API_BASE_URL}${path}`, {
    ...init,
    credentials: "include", // cookie-based auth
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
    if (query.statusFilter) params.set("statusFilter", query.statusFilter);
    if (query.riskLevel) params.set("riskLevel", query.riskLevel);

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
