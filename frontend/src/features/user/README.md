# Standard User Feature

Purpose: visual skeleton for dashboard, wallets, trusted recipients, transaction submission/history, risk settings, notifications and security settings.

Main components: `UserPages.tsx` plus shared table/card primitives.

Service interface: `userDashboardService`, `walletService`, `recipientService`, `transactionService`, `notificationService`, `settingsService`.

Mock implementation: `mocks/appFixtures.ts` and `services/appServices.ts`.

Expected API integration: connect services to ASP.NET Core endpoints for owned user resources only.

Security constraints: do not request private keys, seed phrases or direct blockchain transfer authority. Backend must enforce ownership checks.

TODOs:
- TODO(D2-TRANSACTION): Replace mock risk evaluation with ASP.NET Core API.
- TODO(D2-WALLET): Replace mock wallet verification states with challenge/signature endpoints.
