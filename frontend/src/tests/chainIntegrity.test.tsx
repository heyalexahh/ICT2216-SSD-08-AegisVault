import { cleanup, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { ChainIntegrityPage } from "../features/audit/pages/AuditPages";
import { auditService, type AuditIntegrityLiveSummary, type AuditVerificationDetail } from "../services/appServices";

const summary: AuditIntegrityLiveSummary = {
  totalEntries: 1056,
  firstSequence: 1,
  latestSequence: 1056,
  firstTimestamp: "2026-06-01T00:00:00Z",
  latestTimestamp: "2026-06-27T09:00:00Z",
  anchoredEntries: 1056,
  anchorCount: 42,
  lastVerification: null,
  chainStatus: "Healthy",
};

const validVerification: AuditVerificationDetail = {
  verificationId: "ver-test",
  reference: "VER-TEST",
  firstSequenceNo: 1,
  lastSequenceNo: 1056,
  startedAt: "2026-06-27T09:00:00Z",
  completedAt: "2026-06-27T09:00:03Z",
  checkedLogCount: 1056,
  result: "VALID",
  failedSequenceNo: null,
  remarks: "Audit chain integrity confirmed.",
  reportHash: "hash",
};

describe("ChainIntegrityPage D2 scopes", () => {
  afterEach(() => {
    cleanup();
    vi.restoreAllMocks();
  });

  function mockBackend(result: AuditVerificationDetail = validVerification) {
    vi.spyOn(auditService, "getIntegritySummary").mockResolvedValue(summary);
    vi.spyOn(auditService, "getVerificationHistory").mockResolvedValue([]);
    return vi.spyOn(auditService, "runVerification").mockResolvedValue(result);
  }

  it("shows only Entire Chain and Custom Range scope options", async () => {
    mockBackend();
    render(<ChainIntegrityPage />);

    expect(await screen.findByRole("button", { name: /entire chain/i })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: /custom range/i })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /new since last/i })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /date range/i })).not.toBeInTheDocument();
  });

  it("sends ENTIRE_CHAIN for the default scope", async () => {
    const runVerification = mockBackend();
    const user = userEvent.setup();
    render(<ChainIntegrityPage />);

    await user.click(await screen.findByRole("button", { name: /start verification/i }));

    await waitFor(() => expect(runVerification).toHaveBeenCalledWith({
      scopeType: "ENTIRE_CHAIN",
      firstSequenceNo: null,
      lastSequenceNo: null,
    }));
  });

  it("sends CUSTOM_RANGE with first and last sequence numbers", async () => {
    const runVerification = mockBackend();
    const user = userEvent.setup();
    render(<ChainIntegrityPage />);

    await user.click(await screen.findByRole("button", { name: /custom range/i }));
    await user.type(screen.getByLabelText(/first sequence number/i), "10");
    await user.type(screen.getByLabelText(/last sequence number/i), "20");
    await user.click(screen.getByRole("button", { name: /start verification/i }));

    await waitFor(() => expect(runVerification).toHaveBeenCalledWith({
      scopeType: "CUSTOM_RANGE",
      firstSequenceNo: 10,
      lastSequenceNo: 20,
    }));
  });

  it("shows a validation error for an invalid custom range", async () => {
    const runVerification = mockBackend();
    const user = userEvent.setup();
    render(<ChainIntegrityPage />);

    await user.click(await screen.findByRole("button", { name: /custom range/i }));
    await user.type(screen.getByLabelText(/first sequence number/i), "50");
    await user.type(screen.getByLabelText(/last sequence number/i), "20");
    await user.click(screen.getByRole("button", { name: /start verification/i }));

    expect(await screen.findByRole("alert")).toHaveTextContent(/first sequence number must be less than or equal/i);
    expect(runVerification).not.toHaveBeenCalled();
  });

  it("still displays success and failure verification result states", async () => {
    mockBackend();
    const user = userEvent.setup();
    render(<ChainIntegrityPage />);
    await user.click(await screen.findByRole("button", { name: /start verification/i }));
    expect(await screen.findByText(/chain integrity confirmed/i)).toBeInTheDocument();

    cleanup();
    vi.restoreAllMocks();
    mockBackend({ ...validVerification, result: "INVALID_HASH", remarks: "Current hash does not match canonical audit entry." });
    render(<ChainIntegrityPage />);
    await user.click(await screen.findByRole("button", { name: /start verification/i }));
    expect(await screen.findByText(/integrity issue detected/i)).toBeInTheDocument();
  });

  it("adds a completed verification to history immediately", async () => {
    mockBackend();
    const user = userEvent.setup();
    render(<ChainIntegrityPage />);

    await user.click(await screen.findByRole("button", { name: /start verification/i }));

    expect(await screen.findByText(/chain integrity confirmed/i)).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: /verification history/i })).toBeInTheDocument();
    expect(screen.getAllByText("VER-TEST").length).toBeGreaterThanOrEqual(2);
    expect(screen.getByText("Passed")).toBeInTheDocument();
  });

  it("returns to an actionable state when backend verification fails", async () => {
    vi.spyOn(auditService, "getIntegritySummary").mockResolvedValue(summary);
    vi.spyOn(auditService, "getVerificationHistory").mockResolvedValue([]);
    vi.spyOn(auditService, "runVerification").mockRejectedValue(new Error("Verification service unavailable."));
    const user = userEvent.setup();
    render(<ChainIntegrityPage />);

    await user.click(await screen.findByRole("button", { name: /start verification/i }));

    expect(await screen.findByRole("alert")).toHaveTextContent(/verification service unavailable/i);
    expect(screen.getByRole("button", { name: /start verification/i })).toBeEnabled();
    expect(screen.queryByRole("button", { name: /verifying/i })).not.toBeInTheDocument();
  });
});
