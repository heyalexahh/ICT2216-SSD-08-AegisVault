# AegisVault Frontend Route Ownership

| Route | Feature | Owner | Page component | Service file | Mock file | Future backend endpoint |
| --- | --- | --- | --- | --- | --- | --- |
| `/login` | Authentication | TBD | `features/auth/pages/LoginPage.tsx` | `services/authService.ts` | `mocks/appFixtures.ts` | `POST /api/auth/login` |
| `/register` | Registration | TBD | `AuthSkeletonPages.tsx` | `services/appServices.ts` | `mocks/appFixtures.ts` | `POST /api/auth/register/start` |
| `/register/2fa` | Registration 2FA | TBD | `TotpSetupPage.tsx` | `services/authService.ts` | mock service | `POST /api/auth/register/totp/verify` |
| `/register/backup-codes` | Registration backup codes | TBD | `AuthSkeletonPages.tsx` | `services/appServices.ts` | `mocks/appFixtures.ts` | `GET /api/auth/register/backup-codes` |
| `/recover/*` | Account recovery | TBD | `AuthSkeletonPages.tsx` | `services/appServices.ts` | mock service | `/api/auth/recovery/*` |
| `/app/dashboard` | User dashboard | TBD | `features/user/pages/UserPages.tsx` | `services/appServices.ts` | `mocks/appFixtures.ts` | `GET /api/user/dashboard` |
| `/app/wallets` | Wallet profiles | TBD | `UserPages.tsx` | `services/appServices.ts` | `mocks/appFixtures.ts` | `/api/wallets` |
| `/app/wallets/new` | Add wallet | TBD | `UserPages.tsx` | `services/appServices.ts` | `mocks/appFixtures.ts` | `POST /api/wallets` |
| `/app/wallets/:walletId` | Wallet details/verification | TBD | `UserPages.tsx` | `services/appServices.ts` | `mocks/appFixtures.ts` | `/api/wallets/{walletId}` |
| `/app/recipients` | Trusted recipients | TBD | `UserPages.tsx` | `services/appServices.ts` | `mocks/appFixtures.ts` | `/api/recipients` |
| `/app/transactions/submit` | Submit transaction | TBD | `UserPages.tsx` | `services/appServices.ts` | `mocks/appFixtures.ts` | `POST /api/transactions/evaluate` |
| `/app/transactions` | Transaction history | TBD | `UserPages.tsx` | `services/appServices.ts` | `mocks/appFixtures.ts` | `/api/transactions` |
| `/app/transactions/:transactionId` | Transaction details | TBD | `UserPages.tsx` | `services/appServices.ts` | `mocks/appFixtures.ts` | `/api/transactions/{transactionId}` |
| `/app/risk-settings` | User risk settings | TBD | `UserPages.tsx` | `services/appServices.ts` | `mocks/appFixtures.ts` | `/api/user/risk-settings` |
| `/app/notifications` | Notifications | TBD | `UserPages.tsx` | `services/appServices.ts` | `mocks/appFixtures.ts` | `/api/notifications` |
| `/app/security` | User security settings | TBD | `UserPages.tsx` | `services/settingsService.ts` | mock service | `/api/account/security` |
| `/admin/*` | Administration | TBD | `features/administration/pages/*` | `services/adminService.ts` | `mocks/adminFixtures.ts` | `/api/admin/*` |
| `/audit/overview` | Audit overview | TBD | `features/audit/pages/AuditPages.tsx` | `services/appServices.ts` | `mocks/appFixtures.ts` | `GET /api/audit/overview` |
| `/audit/logs` | Audit logs | TBD | `AuditPages.tsx` | `services/appServices.ts` | `mocks/appFixtures.ts` | `/api/audit/logs` |
| `/audit/logs/:auditId` | Audit event details | TBD | `AuditPages.tsx` | `services/appServices.ts` | `mocks/appFixtures.ts` | `/api/audit/logs/{auditId}` |
| `/audit/integrity` | Chain integrity | TBD | `AuditPages.tsx` | `services/appServices.ts` | `mocks/appFixtures.ts` | `/api/audit/verification/*` |
| `/audit/exports` | Export evidence | TBD | `AuditPages.tsx` | `services/appServices.ts` | `mocks/appFixtures.ts` | `/api/audit/exports` |
| `/audit/security` | Auditor security settings | TBD | `AuditPages.tsx` | `services/settingsService.ts` | mock service | `/api/account/security` |

Frontend route guards are for usability. Backend authorization must still enforce role access.
