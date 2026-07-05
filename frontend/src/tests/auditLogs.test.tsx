import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { AuditEventDetailsPage, AuditLogsPage } from "../features/audit/pages/AuditPages";
import { auditService } from "../services/appServices";
import { Role, SeverityLevel, type AuditEvent } from "../types/domain";
import { renderAppAt, renderWithAuth } from "./testUtils";

const auditEvent: AuditEvent = {
  id: "audit-test-1",
  sequence: 1056,
  timestamp: "2026-06-27 11:42:00",
  actor: "USR-0x4f2a",
  role: Role.User,
  eventType: "ACCOUNT_LOCKED",
  category: "Authentication",
  target: "Account",
  severity: SeverityLevel.High,
  result: "Successful",
  chain: "Not Yet Verified",
  review: "Unreviewed",
  previousHash: "71ac9e5b2f8d...a21f",
  entryHash: "d91f34aa09cc...7b84",
};

const pagedAuditEvents: AuditEvent[] = Array.from({ length: 12 }, (_, index) => {
  const sequence = 1056 - index;
  return {
    id: sequence === 1056 ? "90000000-0000-0000-0000-000000000420" : `90000000-0000-0000-0000-${sequence.toString(16).padStart(12, "0")}`,
    sequence,
    timestamp: `2026-06-${String(27 - Math.floor(index / 4)).padStart(2, "0")} 11:42:00`,
    actor: index % 2 === 0 ? "USR-0x4f2a" : "AUD-0001",
    role: index % 2 === 0 ? Role.User : Role.Auditor,
    eventType: index === 0 ? "ACCOUNT_LOCKOUT" : index % 3 === 0 ? "AUDIT_LOG_VIEWED" : "LOGIN_SUCCESS",
    category: index === 0 ? "Authentication" : index % 3 === 0 ? "Audit Access" : "Session",
    target: index === 0 ? "User Account" : "Session",
    severity: index === 0 ? SeverityLevel.High : SeverityLevel.Info,
    result: "Successful",
    chain: index < 6 ? "Verified" : "Not Yet Verified",
    review: "Unreviewed",
    previousHash: `prev-${sequence}`,
    entryHash: `entry-${sequence}`,
  };
});

function mockAuditLogSearch() {
  return vi.spyOn(auditService, "getLogs").mockImplementation(async (params = {}) => {
    const page = params.page ?? 1;
    const pageSize = params.pageSize ?? 10;
    const term = params.search?.trim().toLowerCase();
    const filtered = term
      ? pagedAuditEvents.filter((event) => [
          event.id,
          String(event.sequence),
          `Audit #${event.sequence}`,
          event.actor,
          event.role,
          event.eventType,
          event.category,
          event.target,
          event.severity,
          event.result,
          event.chain,
        ].some((value) => String(value).toLowerCase().includes(term)))
      : pagedAuditEvents;

    return {
      items: filtered.slice((page - 1) * pageSize, page * pageSize),
      total: filtered.length,
      page,
      pageSize,
    };
  });
}

async function findTextContent(text: string) {
  return screen.findByText((_, element) => element?.textContent === text);
}

describe("audit log review UI", () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("uses Integrity Status column wording on the audit logs page", async () => {
    renderAppAt("/audit/logs", Role.Auditor);

    expect(await screen.findByRole("columnheader", { name: /integrity status/i })).toBeInTheDocument();
    expect(screen.queryByRole("columnheader", { name: /^chain$/i })).not.toBeInTheDocument();
  });

  it("paginates audit log rows and moves to page 2", async () => {
    const user = userEvent.setup();
    mockAuditLogSearch();

    renderWithAuth(<AuditLogsPage />, Role.Auditor);

    expect(await findTextContent("10 shown | 12 results")).toBeInTheDocument();
    expect(await screen.findByRole("link", { name: /open audit event 1056/i })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /open audit event 1046/i })).not.toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: "2" }));

    expect(await findTextContent("2 shown | 12 results")).toBeInTheDocument();
    expect(await screen.findByRole("link", { name: /open audit event 1046/i })).toBeInTheDocument();
  });

  it("changing page size resets to page 1", async () => {
    const user = userEvent.setup();
    const getLogs = mockAuditLogSearch();

    renderWithAuth(<AuditLogsPage />, Role.Auditor);
    await findTextContent("10 shown | 12 results");
    await user.click(screen.getByRole("button", { name: "2" }));
    await findTextContent("2 shown | 12 results");
    await user.selectOptions(screen.getByLabelText(/rows per page/i), "25");

    await waitFor(() => expect(getLogs).toHaveBeenLastCalledWith(expect.objectContaining({ page: 1, pageSize: 25 })));
    expect(await findTextContent("12 shown | 12 results")).toBeInTheDocument();
  });

  it("searches audit logs across id, sequence and event type", async () => {
    const user = userEvent.setup();
    mockAuditLogSearch();

    renderWithAuth(<AuditLogsPage />, Role.Auditor);
    const search = await screen.findByLabelText(/search audit logs/i);

    await user.clear(search);
    await user.type(search, "90000000-0000-0000-0000-000000000420");
    expect(await findTextContent("1 events matched")).toBeInTheDocument();
    expect(await screen.findByRole("link", { name: /open audit event 1056/i })).toBeInTheDocument();

    await user.clear(search);
    await user.type(search, "000000000420");
    expect(await findTextContent("1 events matched")).toBeInTheDocument();
    expect(await screen.findByRole("link", { name: /open audit event 1056/i })).toBeInTheDocument();

    await user.clear(search);
    await user.type(search, "1056");
    expect(await findTextContent("1 events matched")).toBeInTheDocument();
    expect(await screen.findByRole("link", { name: /open audit event 1056/i })).toBeInTheDocument();

    await user.clear(search);
    await user.type(search, "ACCOUNT_LOCKOUT");
    expect(await findTextContent("1 events matched")).toBeInTheDocument();
    expect(screen.getByText("ACCOUNT_LOCKOUT")).toBeInTheDocument();
  });

  it("shows an empty state when audit search has no matches", async () => {
    const user = userEvent.setup();
    mockAuditLogSearch();

    renderWithAuth(<AuditLogsPage />, Role.Auditor);
    await user.type(await screen.findByLabelText(/search audit logs/i), "not-a-real-audit-log");

    expect(await screen.findByText(/no audit logs match/i)).toBeInTheDocument();
    expect(await findTextContent("0 shown | 0 results")).toBeInTheDocument();
  });

  it("shows only the review action on the detail page", async () => {
    const user = userEvent.setup();
    vi.spyOn(auditService, "getLog").mockResolvedValue(auditEvent);
    const markReviewed = vi.spyOn(auditService, "markReviewed").mockResolvedValue({ ...auditEvent, review: "Reviewed", reviewStatus: "REVIEWED" });

    renderWithAuth(<AuditEventDetailsPage />, Role.Auditor);

    expect(await screen.findByRole("button", { name: /mark as reviewed/i })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /run integrity check/i })).not.toBeInTheDocument();
    expect(screen.queryByText(/verify & mark correct/i)).not.toBeInTheDocument();
    expect(screen.getByText(/records auditor review metadata only/i)).toBeInTheDocument();

    await user.click(screen.getByRole("button", { name: /mark as reviewed/i }));

    await waitFor(() => expect(markReviewed).toHaveBeenCalledWith("audit-test-1"));
    expect(await screen.findByRole("button", { name: /^reviewed$/i })).toBeDisabled();
  });
});
