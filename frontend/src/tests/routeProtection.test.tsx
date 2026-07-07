import { render, screen } from "@testing-library/react";
import { MemoryRouter } from "react-router-dom";
import { afterEach, describe, expect, it, vi } from "vitest";
import { AppRoutes } from "../app/router";
import { AuthProvider } from "../state/AuthContext";
import { Role } from "../types/domain";
import { renderAppAt } from "./testUtils";

describe("route protection", () => {
  it("redirects unauthenticated users to sign in", async () => {
    renderAppAt("/admin/dashboard");

    expect(await screen.findByRole("heading", { name: /sign in/i })).toBeInTheDocument();
  });

  it("denies a Standard User from Administrator routes", async () => {
    renderAppAt("/admin/dashboard", Role.User);

    expect(await screen.findByRole("heading", { name: /access denied/i })).toBeInTheDocument();
  });

  it("denies an Administrator from Auditor routes", async () => {
    renderAppAt("/audit/overview", Role.Administrator);

    expect(await screen.findByRole("heading", { name: /access denied/i })).toBeInTheDocument();
  });

  it("denies an Auditor from Standard User routes", async () => {
    renderAppAt("/app/dashboard", Role.Auditor);

    expect(await screen.findByRole("heading", { name: /access denied/i })).toBeInTheDocument();
  });

  it("allows an Auditor to view read-only audit routes", async () => {
    renderAppAt("/audit/logs", Role.Auditor);

    expect(await screen.findByRole("heading", { name: /audit logs/i })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /delete/i })).not.toBeInTheDocument();
  });
});

// Regression for the privilege-escalation finding: editing the stored role to "Administrator"
// must not grant the admin area, because the client confirms the role against the server (/me).
describe("stored-role tampering", () => {
  afterEach(() => {
    vi.unstubAllGlobals();
    window.localStorage.clear();
  });

  function jsonResponse(body: unknown, status = 200) {
    return {
      ok: status >= 200 && status < 300,
      status,
      headers: { get: () => null },
      clone() {
        return this;
      },
      json: async () => body,
    } as unknown as Response;
  }

  it("denies a Standard User who tampered their stored role to Administrator", async () => {
    // attacker edits localStorage to claim Administrator
    window.localStorage.setItem(
      "aegisvault.currentUser",
      JSON.stringify({ id: "USR-1", displayName: "zxcv", email: "zxcv@zxcv.com", role: "Administrator", status: "Active" }),
    );
    // the server's signed session reports the true role: a plain USER
    vi.stubGlobal(
      "fetch",
      vi.fn(async (input: RequestInfo | URL) => {
        const url = typeof input === "string" ? input : input.toString();
        if (url.includes("/api/WebPortal/me")) {
          return jsonResponse({ id: "USR-1", displayName: "zxcv", email: "zxcv@zxcv.com", role: "USER", status: "ACTIVE" });
        }
        return jsonResponse({}, 404);
      }),
    );

    render(
      <AuthProvider>
        <MemoryRouter initialEntries={["/admin/dashboard"]}>
          <AppRoutes />
        </MemoryRouter>
      </AuthProvider>,
    );

    expect(await screen.findByRole("heading", { name: /access denied/i })).toBeInTheDocument();
    // the admin shell must never have rendered
    expect(screen.queryByText(/admin dashboard/i)).not.toBeInTheDocument();
  });
});
