import { BrowserRouter, Route, Routes } from "react-router-dom";
import { AppShell } from "../components/layout/AppShell";
import { AccountCreatedPage } from "../features/auth/pages/AccountCreatedPage";
import { LoginPage } from "../features/auth/pages/LoginPage";
import { LoginTotpPage } from "../features/auth/pages/LoginTotpPage";
import { TotpSetupPage } from "../features/auth/pages/TotpSetupPage";
import { WelcomePage } from "../features/auth/pages/WelcomePage";
import {
  BackupCodeRecoveryPage,
  BackupCodesPageComplete,
  LoginBackupCodePage,
  RecoveryCompletePage,
  RecoveryRequestPage,
  RecoveryVerifyPage,
  RegisterAccountPage,
  ResetPasswordPage,
} from "../features/auth/pages/AuthSkeletonPages";
import { GenericErrorPage, NotFoundPage, RateLimitedPage, SessionExpiredPage, AccessDeniedPage } from "../pages/SystemPages";
import { AccessControlPage } from "../features/administration/pages/AccessControlPage";
import { AdminDashboardPage } from "../features/administration/pages/AdminDashboardPage";
import { AdminSecuritySettingsPage } from "../features/administration/pages/AdminSecuritySettingsPage";
import { RiskConfigurationPage } from "../features/administration/pages/RiskConfigurationPage";
import { UserManagementPage } from "../features/administration/pages/UserManagementPage";
import {
  RecipientsPage,
  SubmitTransactionPage,
  TransactionDetailsPage,
  TransactionHistoryPage,
  UserDashboardPage,
  UserNotificationsPage,
  UserRiskSettingsPage,
  UserSecuritySettingsPage,
  WalletDetailsPage,
  WalletFormPage,
  WalletProfilesPage,
} from "../features/user/pages/UserPages";
import {
  AuditEventDetailsPage,
  AuditLogsPage,
  AuditOverviewPage,
  AuditorSecuritySettingsPage,
  ChainIntegrityPage,
  ExportEvidencePage,
} from "../features/audit/pages/AuditPages";
import { Role } from "../types/domain";
import { AuthenticatedRoute, PublicRoute, RoleRoute } from "./guards";

export function AppRoutes() {
  return (
    <Routes>
      <Route element={<PublicRoute />}>
        <Route path="/" element={<WelcomePage />} />
        <Route path="/login" element={<LoginPage />} />
        <Route path="/login/2fa" element={<LoginTotpPage />} />
        <Route path="/login/backup-code" element={<LoginBackupCodePage />} />
        <Route path="/register" element={<RegisterAccountPage />} />
        <Route path="/register/2fa" element={<TotpSetupPage />} />
        <Route path="/register/backup-codes" element={<BackupCodesPageComplete />} />
        <Route path="/register/complete" element={<AccountCreatedPage />} />
        <Route path="/recover" element={<RecoveryRequestPage />} />
        <Route path="/recover/verify" element={<RecoveryVerifyPage />} />
        <Route path="/recover/backup-code" element={<BackupCodeRecoveryPage />} />
        <Route path="/recover/reset-password" element={<ResetPasswordPage />} />
        <Route path="/recover/complete" element={<RecoveryCompletePage />} />
      </Route>

      <Route path="/access-denied" element={<AccessDeniedPage />} />
      <Route path="/session-expired" element={<SessionExpiredPage />} />
      <Route path="/error" element={<GenericErrorPage />} />
      <Route path="/rate-limited" element={<RateLimitedPage />} />

      <Route element={<AuthenticatedRoute />}>
        <Route element={<RoleRoute allowedRoles={[Role.User]} />}>
          <Route element={<AppShell role={Role.User} />}>
            <Route path="/app/dashboard" element={<UserDashboardPage />} />
            <Route path="/app/wallets" element={<WalletProfilesPage />} />
            <Route path="/app/wallets/new" element={<WalletFormPage />} />
            <Route path="/app/wallets/:walletId" element={<WalletDetailsPage />} />
            <Route path="/app/recipients" element={<RecipientsPage />} />
            <Route path="/app/transactions/submit" element={<SubmitTransactionPage />} />
            <Route path="/app/transactions" element={<TransactionHistoryPage />} />
            <Route path="/app/transactions/:transactionId" element={<TransactionDetailsPage />} />
            <Route path="/app/risk-settings" element={<UserRiskSettingsPage />} />
            <Route path="/app/notifications" element={<UserNotificationsPage />} />
            <Route path="/app/security" element={<UserSecuritySettingsPage />} />
          </Route>
        </Route>

        <Route element={<RoleRoute allowedRoles={[Role.Administrator]} />}>
          <Route element={<AppShell role={Role.Administrator} />}>
            <Route path="/admin/dashboard" element={<AdminDashboardPage />} />
            <Route path="/admin/users" element={<UserManagementPage />} />
            <Route path="/admin/users/:userId" element={<UserManagementPage />} />
            <Route path="/admin/risk-configuration" element={<RiskConfigurationPage />} />
            <Route path="/admin/access-control" element={<AccessControlPage />} />
            <Route path="/admin/notifications" element={<UserNotificationsPage />} />
            <Route path="/admin/security" element={<AdminSecuritySettingsPage />} />
          </Route>
        </Route>

        <Route element={<RoleRoute allowedRoles={[Role.Auditor]} />}>
          <Route element={<AppShell role={Role.Auditor} />}>
            <Route path="/audit/overview" element={<AuditOverviewPage />} />
            <Route path="/audit/logs" element={<AuditLogsPage />} />
            <Route path="/audit/logs/:auditId" element={<AuditEventDetailsPage />} />
            <Route path="/audit/integrity" element={<ChainIntegrityPage />} />
            <Route path="/audit/exports" element={<ExportEvidencePage />} />
            <Route path="/audit/notifications" element={<UserNotificationsPage />} />
            <Route path="/audit/security" element={<AuditorSecuritySettingsPage />} />
          </Route>
        </Route>
      </Route>

      <Route path="*" element={<NotFoundPage />} />
    </Routes>
  );
}

export function AppRouter() {
  return (
    <BrowserRouter>
      <AppRoutes />
    </BrowserRouter>
  );
}
