import { AccountStatus, type AdminUser, Role } from "../../../types/domain";

export type AdminActionKind = "view" | "disable" | "enable" | "unlock" | "forceReset";

export function getAvailableActions(user: AdminUser): AdminActionKind[] {
  if (user.role === Role.Auditor) return ["view"];
  if (user.isCurrentAdmin) return ["view", "forceReset"];
  switch (user.status) {
    case AccountStatus.Active:
      return ["view", "disable", "forceReset"];
    case AccountStatus.Locked:
      return ["view", "unlock", "disable", "forceReset"];
    case AccountStatus.Disabled:
      return ["view", "enable"];
    case AccountStatus.PasswordResetRequired:
      return ["view", "disable"];
    default:
      return ["view"];
  }
}
