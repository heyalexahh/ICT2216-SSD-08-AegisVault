import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { UserNotificationsPage } from "../features/user/pages/UserPages";
import { notificationService } from "../services/appServices";
import { NotificationCategory, Role, SeverityLevel } from "../types/domain";
import { renderWithAuth } from "./testUtils";

describe("notifications page", () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("loads notifications from the service and marks one as read", async () => {
    const user = userEvent.setup();
    vi.spyOn(notificationService, "getNotifications").mockResolvedValue([
      {
        id: "real-notification-1",
        category: NotificationCategory.AccountSecurity,
        title: "Login failure detected",
        message: "A failed sign-in attempt was recorded for your account.",
        severity: SeverityLevel.High,
        timestamp: "2026-07-05",
        unread: true,
        actionLabel: "Review security",
      },
    ]);
    const markRead = vi.spyOn(notificationService, "markNotificationAsRead").mockResolvedValue(undefined);

    renderWithAuth(<UserNotificationsPage />, Role.User);

    expect(await screen.findByText("Login failure detected")).toBeInTheDocument();
    await user.click(screen.getByRole("button", { name: /mark read/i }));

    await waitFor(() => expect(markRead).toHaveBeenCalledWith("real-notification-1"));
    expect(screen.queryByRole("button", { name: /mark read/i })).not.toBeInTheDocument();
  });
});
