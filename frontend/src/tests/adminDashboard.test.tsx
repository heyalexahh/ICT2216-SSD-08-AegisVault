import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it } from "vitest";
import { adminService } from "../services/adminService";
import { Role } from "../types/domain";
import { renderAppAt } from "./testUtils";

describe("Admin dashboard", () => {
  beforeEach(() => adminService.__resetMocks());

  it("renders summary data", async () => {
    renderAppAt("/admin/dashboard", Role.Administrator);

    expect(await screen.findByText("Total Users")).toBeInTheDocument();
    expect(screen.getByText("Accounts Requiring Attention")).toBeInTheDocument();
    expect(screen.getByText("System Risk Configuration")).toBeInTheDocument();
  });

  it("clicking Locked navigates to filtered User Management", async () => {
    const user = userEvent.setup();
    renderAppAt("/admin/dashboard", Role.Administrator);

    await user.click(await screen.findByRole("button", { name: /locked/i }));

    await waitFor(() => expect(screen.getByRole("heading", { name: /user management/i })).toBeInTheDocument());
    expect(screen.getByLabelText(/account status filter/i)).toHaveValue("Locked");
  });
});
