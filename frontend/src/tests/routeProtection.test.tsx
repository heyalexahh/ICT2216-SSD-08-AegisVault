import { screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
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
