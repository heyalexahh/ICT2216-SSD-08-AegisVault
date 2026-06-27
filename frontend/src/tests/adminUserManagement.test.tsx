import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it } from "vitest";
import { adminService } from "../services/adminService";
import { Role } from "../types/domain";
import { renderAppAt } from "./testUtils";

describe("Admin user management", () => {
  beforeEach(() => adminService.__resetMocks());

  it("search updates visible results", async () => {
    const user = userEvent.setup();
    renderAppAt("/admin/users", Role.Administrator);

    await screen.findByText("A. Lewis");
    await user.type(screen.getByPlaceholderText(/search by email or id/i), "USR-0002");

    await waitFor(() => expect(screen.getByText("B. Rogers")).toBeInTheDocument());
    expect(screen.queryByText("A. Lewis")).not.toBeInTheDocument();
  });

  it("shows valid actions and prevents disabling the current Administrator", async () => {
    const user = userEvent.setup();
    renderAppAt("/admin/users", Role.Administrator);

    await screen.findByText("Admin");
    const adminRow = screen.getByText("ADM-0001").closest("tr");
    expect(adminRow).not.toBeNull();
    await user.click(within(adminRow as HTMLElement).getByRole("button", { name: /actions/i }));

    expect(screen.queryByRole("menuitem", { name: /^disable$/i })).not.toBeInTheDocument();
    expect(screen.getByRole("menuitem", { name: /force password reset/i })).toBeInTheDocument();
  });

  it("opens and closes the account drawer accessibly", async () => {
    const user = userEvent.setup();
    renderAppAt("/admin/users", Role.Administrator);

    await screen.findByText("A. Lewis");
    const row = screen.getByText("USR-0001").closest("tr");
    await user.click(within(row as HTMLElement).getByRole("button", { name: /actions/i }));
    await user.click(screen.getByRole("menuitem", { name: /^view$/i }));

    expect(screen.getByRole("dialog", { name: /account details/i })).toBeInTheDocument();
    await user.keyboard("{Escape}");
    await waitFor(() => expect(screen.queryByRole("dialog", { name: /account details/i })).not.toBeInTheDocument());
  });

  it("requires a reason before disabling and updates the row after success", async () => {
    const user = userEvent.setup();
    renderAppAt("/admin/users", Role.Administrator);

    await screen.findByText("A. Lewis");
    const row = screen.getByText("USR-0001").closest("tr");
    await user.click(within(row as HTMLElement).getByRole("button", { name: /actions/i }));
    await user.click(screen.getByRole("menuitem", { name: /^disable$/i }));
    await user.click(screen.getByRole("button", { name: /^disable$/i }));

    expect(screen.getByRole("alert")).toHaveTextContent(/reason is required/i);
    await user.click(screen.getByLabelText(/revoke active sessions/i));
    await user.type(screen.getByLabelText(/administrative reason/i), "Compromised login report");
    await user.click(screen.getByRole("button", { name: /^disable$/i }));

    await waitFor(() => expect(screen.getByRole("status")).toHaveTextContent(/action completed/i));
    await waitFor(() => expect(screen.getByText("Disabled")).toBeInTheDocument());
  });
});
