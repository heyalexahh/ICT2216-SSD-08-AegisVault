import { cleanup, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";
import { Role } from "../types/domain";
import { renderAppAt } from "./testUtils";

describe("completed skeleton routes", () => {
  it("renders required auth and recovery routes", async () => {
    const user = userEvent.setup();
    renderAppAt("/register");
    expect(await screen.findByRole("heading", { name: /create your account/i })).toBeInTheDocument();
    cleanup();
    renderAppAt("/recover");
    expect(await screen.findByRole("heading", { name: /recover account/i })).toBeInTheDocument();
    await user.type(screen.getByLabelText(/email address/i), "alex@example.com");
    await user.click(screen.getByRole("button", { name: /send recovery code/i }));
    expect(await screen.findByRole("heading", { name: /verify email otp/i })).toBeInTheDocument();
  });

  it("renders Standard User dashboard and wallet records", async () => {
    renderAppAt("/app/dashboard", Role.User);
    expect(await screen.findByText(/active wallet profiles/i)).toBeInTheDocument();
    cleanup();
    renderAppAt("/app/wallets", Role.User);
    expect((await screen.findAllByText("Ledger Main")).length).toBeGreaterThan(0);
  });

  it("moves through the submit transaction skeleton", async () => {
    const user = userEvent.setup();
    renderAppAt("/app/transactions/submit", Role.User);
    await user.type(await screen.findByLabelText(/amount/i), "1200");
    await user.type(screen.getByLabelText(/transaction hash/i), "0xabc123");
    await user.click(await screen.findByRole("button", { name: /review transaction/i }));
    await user.click(screen.getByRole("button", { name: /confirm submission/i }));
    expect(await screen.findByText(/risk level/i)).toBeInTheDocument();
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
    expect(await screen.findByRole("heading", { name: /chain integrity confirmed/i })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /repair/i })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /delete/i })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /override/i })).not.toBeInTheDocument();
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
    renderAppAt("/app/risk-settings", Role.User);
    const threshold = await screen.findByLabelText(/high-value threshold/i);
    await user.clear(threshold);
    await user.type(threshold, "1");
    await waitFor(() => expect(screen.getByText(/outside allowed boundaries/i)).toBeInTheDocument());
  });
});
