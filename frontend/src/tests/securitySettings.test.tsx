import { screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { settingsService, type AccountProfile } from "../services/settingsService";
import { Role } from "../types/domain";
import { renderAppAt } from "./testUtils";

function mockSecuritySettings(role: Role) {
  const profile: AccountProfile = {
    id: `${role}-001`,
    displayName: role === Role.Auditor ? "Alex Auditor" : role === Role.Administrator ? "Admin User" : "Standard User",
    email: `${role.toLowerCase()}@aegis.test`,
    role: role === Role.User ? "USER" : role === Role.Auditor ? "AUDITOR" : "ADMINISTRATOR",
    status: "Active",
    createdAt: "2026-06-01T08:00:00Z",
    lastLoginAt: "2026-07-07T08:00:00Z",
    security: {
      totpEnabled: true,
      passwordChangedAt: "2026-06-20T08:00:00Z",
      totpRotatedAt: "2026-06-21T08:00:00Z",
    },
  };

  vi.spyOn(settingsService, "getProfile").mockResolvedValue(profile);
  vi.spyOn(settingsService, "getSessions").mockResolvedValue([
    {
      id: "current",
      browser: "Chrome",
      operatingSystem: "Windows",
      approximateLocation: "This device",
      lastActive: "now",
      current: true,
    },
  ]);
}

afterEach(() => {
  vi.restoreAllMocks();
});

describe("Security settings pages", () => {
  it("renders the shared security settings UI for auditors", async () => {
    mockSecuritySettings(Role.Auditor);
    renderAppAt("/audit/security", Role.Auditor);

    expect(await screen.findByRole("heading", { name: "Profile" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Password" })).toBeInTheDocument();
    expect(screen.getByLabelText("Current Password")).toBeInTheDocument();
    expect(screen.getByLabelText("New Password")).toBeInTheDocument();
    expect(screen.getByLabelText("Confirm New Password")).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Two-Factor Authentication" })).toBeInTheDocument();
    expect(screen.getByText("Replace authenticator app")).toBeInTheDocument();
    expect(screen.getByText("Regenerate backup codes")).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Privacy" })).toBeInTheDocument();
    expect(screen.getByText("Privacy Mode")).toBeInTheDocument();
    expect(screen.getByText("Mask wallet addresses")).toBeInTheDocument();
    expect(screen.getByText("Mask transaction amounts")).toBeInTheDocument();
    expect(screen.getByText("Mask dashboard values")).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Active Sessions" })).toBeInTheDocument();
    expect(screen.getByText("Chrome")).toBeInTheDocument();

    const meta = screen.getByText("Role").closest("div");
    expect(meta).not.toBeNull();
    expect(within(meta as HTMLElement).getByText("Auditor")).toBeInTheDocument();
  });

  it("does not render the old auditor-specific simplified layout", async () => {
    mockSecuritySettings(Role.Auditor);
    renderAppAt("/audit/security", Role.Auditor);

    await screen.findByRole("heading", { name: "Profile" });
    expect(screen.queryByText("Auditor Security Settings")).not.toBeInTheDocument();
    expect(screen.queryByText("Read-only access protection and session controls.")).not.toBeInTheDocument();
    expect(screen.queryByText("Mask actor identifiers")).not.toBeInTheDocument();
    expect(screen.queryByText("Require re-auth before export")).not.toBeInTheDocument();
    expect(screen.queryByText("Devices currently signed in to your auditor account.")).not.toBeInTheDocument();
  });

  it.each([
    ["/app/security", Role.User],
    ["/admin/security", Role.Administrator],
  ])("keeps %s rendering the shared security settings UI", async (path, role) => {
    mockSecuritySettings(role);
    renderAppAt(path, role);

    expect(await screen.findByRole("heading", { name: "Profile" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Password" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Two-Factor Authentication" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Privacy" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Active Sessions" })).toBeInTheDocument();
  });
});
