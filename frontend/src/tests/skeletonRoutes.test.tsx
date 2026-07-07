import { cleanup, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { Role } from "../types/domain";
import { renderAppAt } from "./testUtils";
import { transactionService, userRiskSettingsService } from "../services/appServices";
import { transactions } from "../mocks/appFixtures";

describe("completed skeleton routes", () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("renders required auth and recovery routes", async () => {
    renderAppAt("/register");
    expect(await screen.findByRole("heading", { name: /create your account/i })).toBeInTheDocument();
    cleanup();
    renderAppAt("/recover");
    expect(await screen.findByRole("heading", { name: /recover account/i })).toBeInTheDocument();
    cleanup();
    renderAppAt("/recover/verify?email=user@example.com");
    expect(await screen.findByRole("heading", { name: /verify email otp/i })).toBeInTheDocument();
  });

  it("renders Standard User dashboard and wallet records", async () => {
    renderAppAt("/app/dashboard", Role.User);
    expect(await screen.findByText(/active wallet profiles/i)).toBeInTheDocument();
    cleanup();
    renderAppAt("/app/wallets", Role.User);
    expect((await screen.findAllByText("Ledger Main")).length).toBeGreaterThan(0);
  });

  it("moves through the submit transaction flow", async () => {
    const user = userEvent.setup();
    // submitTransaction always calls the real API (no fixture branch), so stub it
    vi.spyOn(transactionService, "submitTransaction").mockResolvedValue({
      record: transactions[0],
      pendingReauthChallengeId: null,
    });
    renderAppAt("/app/transactions/submit", Role.User);
    await screen.findByRole("option", { name: "Ledger Main" });
    await user.selectOptions(screen.getByLabelText(/source wallet/i), "wal-1");
    await user.type(screen.getByLabelText(/^amount/i), "100");
    await user.type(screen.getByPlaceholderText(/0x/), "0x1111111111111111111111111111111111111111");
    await user.click(screen.getByRole("button", { name: /review transaction/i }));
    await user.click(await screen.findByRole("button", { name: /confirm submission/i }));
    expect(await screen.findByText(/transaction record submitted/i)).toBeInTheDocument();
  });

  it("only highlights Submit Transaction on the submit route", async () => {
    renderAppAt("/app/transactions/submit", Role.User);
    expect(await screen.findByRole("link", { name: /submit transaction/i })).toHaveClass("active");
    expect(screen.getByRole("link", { name: /transaction history/i })).not.toHaveClass("active");
  });

  it("opens transaction and audit detail routes", async () => {
    renderAppAt("/app/transactions/tx-1", Role.User);
    expect(await screen.findByRole("heading", { name: /transaction details/i })).toBeInTheDocument();
    cleanup();
    renderAppAt("/audit/logs/aud-1056", Role.Auditor);
    expect(await screen.findByRole("heading", { name: /audit event #1056/i })).toBeInTheDocument();
  });

  it("renders Auditor overview, logs, integrity and export flows", async () => {
    const user = userEvent.setup();
    renderAppAt("/audit/overview", Role.Auditor);
    expect(await screen.findByText(/total audit events/i)).toBeInTheDocument();
    cleanup();
    renderAppAt("/audit/logs", Role.Auditor);
    expect((await screen.findAllByText(/audit logs/i)).length).toBeGreaterThan(0);
    expect(screen.queryByRole("button", { name: /delete/i })).not.toBeInTheDocument();
    cleanup();
    renderAppAt("/audit/integrity", Role.Auditor);
    await user.click(await screen.findByRole("button", { name: /start verification/i }));
    expect(screen.getByText(/current sequence/i)).toBeInTheDocument();
    cleanup();
    renderAppAt("/audit/exports", Role.Auditor);
    await user.click(await screen.findByRole("button", { name: /preview export/i }));
    expect(await screen.findByText(/export preview/i)).toBeInTheDocument();
  });

  it("filters notifications and validates user risk settings", async () => {
    const user = userEvent.setup();
    renderAppAt("/app/notifications", Role.User);
    await user.click(await screen.findByRole("button", { name: /^unread/i }));
    expect(await screen.findByText(/high-risk transaction pending/i)).toBeInTheDocument();
    cleanup();
    // getThresholds always calls the real API (no fixture branch), so stub it
    vi.spyOn(userRiskSettingsService, "getThresholds").mockResolvedValue({
      userId: "USE-TEST",
      thresholds: [
        { parameterId: "p1", parameterCode: "HIGH_VALUE_TRANSACTION_THRESHOLD", parameterName: "High-value transaction threshold", effectiveValue: "10000", systemDefaultValue: "10000", minValue: "1000", maxValue: "50000", isUserOverride: false, updatedAt: "2026-07-01T00:00:00Z" },
        { parameterId: "p2", parameterCode: "REPEATED_TRANSACTION_COUNT", parameterName: "Repeated transaction count", effectiveValue: "3", systemDefaultValue: "3", minValue: "1", maxValue: "20", isUserOverride: false, updatedAt: "2026-07-01T00:00:00Z" },
        { parameterId: "p3", parameterCode: "REPEATED_ACTIVITY_WINDOW_HOURS", parameterName: "Repeated activity time window", effectiveValue: "24", systemDefaultValue: "24", minValue: "1", maxValue: "720", isUserOverride: false, updatedAt: "2026-07-01T00:00:00Z" },
      ],
    });
    renderAppAt("/app/risk-settings", Role.User);
    const threshold = await screen.findByLabelText(/high-value threshold/i);
    await user.clear(threshold);
    await user.type(threshold, "1");
    await waitFor(() => expect(screen.getByText(/outside allowed boundaries/i)).toBeInTheDocument());
  });
});