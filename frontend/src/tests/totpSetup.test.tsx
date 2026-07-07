import { cleanup, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { authService } from "../services/authService";
import { AccountStatus, Role, type CurrentUser } from "../types/domain";
import { renderAppAt } from "./testUtils";

// getTotpSetup / verifyRegistrationTotp hit the real API, so stub them (same
// pattern as skeletonRoutes.test.tsx - no MSW harness needed).
const setupPayload = {
  provisioningUri: "otpauth://totp/AegisVault:user@example.com?secret=ABCDEFGHIJKLMNOP&issuer=AegisVault",
  manualKey: "ABCD EFGH IJKL MNOP",
};

const verifiedUser: CurrentUser = {
  id: "USR-TEST",
  displayName: "User",
  email: "user@example.com",
  role: Role.User,
  status: AccountStatus.Active,
};

describe("TOTP registration setup (SFR-1.4)", () => {
  afterEach(() => {
    cleanup();
    vi.restoreAllMocks();
  });

  it("supports six-digit entry and continues after verification", async () => {
    const user = userEvent.setup();
    vi.spyOn(authService, "getTotpSetup").mockResolvedValue(setupPayload);
    const verify = vi.spyOn(authService, "verifyRegistrationTotp").mockResolvedValue({
      user: verifiedUser,
      backupCodes: ["AV-1111-2222"],
    });

    renderAppAt("/register/2fa");
    expect(await screen.findByText("ABCD EFGH IJKL MNOP")).toBeInTheDocument();

    for (const [index, digit] of ["1", "2", "3", "4", "5", "6"].entries()) {
      await user.type(screen.getByLabelText(`Digit ${index + 1}`), digit);
    }
    await user.click(screen.getByRole("button", { name: /verify & continue/i }));

    // success routes to the backup-codes step with the one-time codes in router state
    expect(await screen.findByRole("heading", { name: /save your backup codes/i })).toBeInTheDocument();
    expect(screen.getByText("AV-1111-2222")).toBeInTheDocument();
    expect(verify).toHaveBeenCalledWith("123456");
  });

  it("supports paste and shows a generic invalid-code error", async () => {
    const user = userEvent.setup();
    vi.spyOn(authService, "getTotpSetup").mockResolvedValue(setupPayload);
    vi.spyOn(authService, "verifyRegistrationTotp").mockRejectedValue(new Error("boom"));

    renderAppAt("/register/2fa");
    await screen.findByText("ABCD EFGH IJKL MNOP");

    await user.click(screen.getByLabelText("Digit 1"));
    await user.paste("987654");
    expect(screen.getByLabelText("Digit 1")).toHaveValue("9");
    expect(screen.getByLabelText("Digit 6")).toHaveValue("4");

    await user.click(screen.getByRole("button", { name: /verify & continue/i }));
    // generic message only - must not echo backend detail ("boom") to the user
    expect(await screen.findByRole("alert")).toHaveTextContent(/unable to verify this code/i);
    expect(screen.queryByText(/boom/)).not.toBeInTheDocument();
  });
});