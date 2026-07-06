# Authentication Feature

Purpose: provides sign-in, registration, TOTP setup, backup codes and account recovery skeletons.

Main components: `LoginPage`, `TotpSetupPage`, `AccountCreatedPage`, and pages in `AuthSkeletonPages.tsx`.

Service interface: `authService` and `authSkeletonService`.

Mock implementation: development-only data in `mocks/appFixtures.ts` and service methods in `services/appServices.ts`.

Expected API integration: replace mock registration/recovery calls with ASP.NET Core auth endpoints.

Security constraints: never place passwords, TOTP secrets, OTP codes or backup codes in URLs or logs.

TODOs:
- TODO(D2-AUTH): Replace mock registration and recovery flows with ASP.NET Core API calls.
- TODO(D2-AUTH): Add production TOTP and backup-code service contracts.
