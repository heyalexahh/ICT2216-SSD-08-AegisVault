import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { adminService, mapAdminAction, type AdminActionApi } from "../services/adminService";

function makeRow(overrides: Partial<AdminActionApi> = {}): AdminActionApi {
  return {
    auditLogId: "log-1",
    eventType: "ADMIN_ACCOUNT_DISABLED",
    actorId: "abcdef12-1111-2222-3333-444455556666",
    targetUserId: "12345678-aaaa-bbbb-cccc-ddddeeeeffff",
    summary: "Administrator disabled a user account and revoked its sessions. Reason: fraud report",
    occurredAt: "2026-07-01T02:30:00Z",
    ...overrides,
  };
}

describe("mapAdminAction", () => {
  it("maps known event types to friendly action labels", () => {
    expect(mapAdminAction(makeRow({ eventType: "ADMIN_ACCOUNT_DISABLED" })).actionType).toBe("Account Disabled");
    expect(mapAdminAction(makeRow({ eventType: "ADMIN_ACCOUNT_ENABLED" })).actionType).toBe("Account Enabled");
    expect(mapAdminAction(makeRow({ eventType: "ADMIN_ACCOUNT_UNLOCKED" })).actionType).toBe("Account Unlocked");
    expect(mapAdminAction(makeRow({ eventType: "ADMIN_PASSWORD_RESET_FORCED" })).actionType).toBe("Password Reset Required");
    expect(mapAdminAction(makeRow({ eventType: "ADMIN_ACTION" })).actionType).toBe("Administrative Action");
  });

  it("falls back to the raw event type for unknown events", () => {
    expect(mapAdminAction(makeRow({ eventType: "SOMETHING_NEW" })).actionType).toBe("SOMETHING_NEW");
  });

  it("reduces raw actor/target ids to short, non-reversible labels and never leaks a full id", () => {
    const record = mapAdminAction(makeRow());

    expect(record.administratorId).toBe("usr-0xabcd");
    expect(record.maskedTargetUser).toBe("usr-0x1234");
    expect(record.maskedTargetUser).not.toContain("12345678");
  });

  it("shows a placeholder when there is no target user (e.g. system-scoped actions)", () => {
    expect(mapAdminAction(makeRow({ targetUserId: null })).maskedTargetUser).toBe("—");
  });

  it("formats the timestamp and marks the row a success (audit only records 2xx mutations)", () => {
    const record = mapAdminAction(makeRow());

    expect(record.id).toBe("log-1");
    expect(record.result).toBe("Success");
    expect(record.relativeTime).not.toBe("Never");
    expect(record.relativeTime).toMatch(/\d{2} \d{2} \d{4}/);
  });
});

// The vitest build is pinned to the offline fixture path (VITE_USE_MOCK_API is baked to 'true'),
// which is the whole point of the mock-mode guard. These lock that guarantee in: the history
// reads must resolve from fixtures without ever touching the network.
describe("admin history reads stay offline under test/mock mode", () => {
  const fetchSpy = vi.spyOn(globalThis, "fetch");

  beforeEach(() => {
    adminService.__resetMocks();
    fetchSpy.mockClear();
  });

  afterEach(() => {
    fetchSpy.mockReset();
  });

  it("getAdministratorActionHistory returns fixtures without calling fetch", async () => {
    const actions = await adminService.getAdministratorActionHistory();

    expect(Array.isArray(actions)).toBe(true);
    expect(actions.length).toBeGreaterThan(0);
    expect(fetchSpy).not.toHaveBeenCalled();
  });

  it("getUserHistory resolves to an array without calling fetch", async () => {
    const history = await adminService.getUserHistory("USR-0001");

    expect(Array.isArray(history)).toBe(true);
    expect(fetchSpy).not.toHaveBeenCalled();
  });
});
