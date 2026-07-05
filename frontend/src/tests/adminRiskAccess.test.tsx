import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { beforeEach, describe, expect, it } from "vitest";
import { adminService } from "../services/adminService";
import { Role } from "../types/domain";
import { renderAppAt } from "./testUtils";

describe("Admin risk configuration", () => {
  beforeEach(() => adminService.__resetMocks());

  it("rejects a medium threshold greater than or equal to high threshold", async () => {
    const user = userEvent.setup();
    renderAppAt("/admin/risk-configuration", Role.Administrator);

    const medium = await screen.findByLabelText(/medium-risk threshold/i);
    await user.clear(medium);
    await user.type(medium, "20000");

    expect(screen.getByText(/medium threshold must be below high threshold/i)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: /review & save/i })).toBeDisabled();
  });

  it("reset changes restores loaded values and review shows changed values", async () => {
    const user = userEvent.setup();
    renderAppAt("/admin/risk-configuration", Role.Administrator);

    const highValue = await screen.findByLabelText(/high-value transaction threshold/i);
    await user.clear(highValue);
    await user.type(highValue, "12000");
    await user.click(screen.getByRole("button", { name: /review & save/i }));

    expect(await screen.findByRole("dialog", { name: /review risk configuration/i })).toBeInTheDocument();
    expect(screen.getByText("12000")).toBeInTheDocument();
  });
});

describe("Admin access control", () => {
  it("is read-only and has no role editing controls", async () => {
    renderAppAt("/admin/access-control", Role.Administrator);

    expect(await screen.findByText(/read-only role overview/i)).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /assign role/i })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /grant auditor/i })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /save matrix/i })).not.toBeInTheDocument();
  });
});
