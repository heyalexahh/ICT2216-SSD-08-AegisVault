import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it } from "vitest";
import { renderAppAt } from "./testUtils";

describe("TOTP registration setup", () => {
  it("supports six-digit entry and continues after verification", async () => {
    const user = userEvent.setup();
    renderAppAt("/register/2fa");

    expect(await screen.findByRole("heading", { name: /set up two-factor authentication/i })).toBeInTheDocument();
    await user.type(screen.getByLabelText(/digit 1/i), "123456");
    await user.click(screen.getByRole("button", { name: /verify & continue/i }));

    expect(await screen.findByRole("heading", { name: /save your backup codes/i })).toBeInTheDocument();
  });

  it("supports paste and shows a generic invalid-code error", async () => {
    const user = userEvent.setup();
    renderAppAt("/register/2fa");

    await screen.findByText(/AEGV 7K2M/i);
    await user.click(screen.getByLabelText(/digit 1/i));
    await user.paste("000000");
    await user.click(screen.getByRole("button", { name: /verify & continue/i }));

    await waitFor(() => {
      expect(screen.getByRole("alert")).toHaveTextContent(/unable to verify this code/i);
    });
  });
});
