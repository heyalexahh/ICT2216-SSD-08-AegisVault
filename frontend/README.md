# AegisVault Frontend

React web dashboard for the ICT2216 AegisVault secure software development project.

## Prerequisites

- Node.js 20 or newer
- npm

## Commands

From the repository root:

```powershell
npm run dev
```

Directly from the frontend directory:

```powershell
cd frontend
npm run dev
```

Install dependencies inside `frontend/` before starting the app:

```powershell
cd frontend
npm ci
```

- Install dependencies: `npm ci`
- Development: `npm run dev`
- Build: `npm run build`
- Lint: `npm run lint`
- Tests: `npm test`

Vite serves the frontend at `http://localhost:5173/` unless another port is selected.

## Environment

Copy `.env.example` to a local `.env` if needed.

- `VITE_API_BASE_URL`: ASP.NET Core API base URL. Leave empty when served behind the same origin.
- `VITE_USE_MOCK_API`: `true` uses clearly labelled frontend mocks while backend contracts are incomplete.

Do not place database credentials, JWT signing keys, TOTP keys, audit signing keys, private keys, or API secrets in frontend environment files.

## Structure

- `src/app`: router and route guards
- `src/components`: reusable shell, auth, and common UI pieces
- `src/features/auth`: authentication flow pages
- `src/layouts`: page layout wrappers
- `src/pages`: guarded placeholder pages for remaining features
- `src/services`: API client and typed service adapters
- `src/state`: auth/session context
- `src/styles`: design tokens and global CSS
- `src/tests`: Vitest and React Testing Library tests
- `src/types`: central domain enums and shared types

## Routes

Public routes include `/login`, `/register`, `/register/2fa`, `/register/backup-codes`, `/register/complete`, `/recover`, `/access-denied`, `/session-expired`, and not-found handling.

Standard User routes live under `/app`, Administrator routes under `/admin`, and Auditor routes under `/audit`. Route guards are frontend usability controls only; backend authorization must still be enforced on every API request.

## Mock API Behavior

The current ASP.NET Core backend exposes only `/api/health`. Auth, admin, audit, notification, wallet, recipient, transaction, and risk endpoints are still required. Until those contracts exist, `authService` provides a mock role switch and mock TOTP setup. Mock behavior must not be treated as production security.

## Development Preview

When `VITE_USE_MOCK_API=true` and Vite is running in development, the Sign In page shows a clearly labelled `Development Preview` section with role buttons for Standard User, Administrator and Auditor. This is for skeleton review only and does not weaken production route guards.

## Team Handover

See `docs/route-ownership.md` for the route ownership table, service locations, mock files and future backend endpoint placeholders.

## Screenshot References

The current foundation follows the supplied dark navy dashboard language and specifically implements the `2FA.png` and `Account Created.png` authentication screens. Remaining supplied Administrator, Auditor, Notification, Security Settings, and Standard User screenshots have guarded placeholder routes ready for feature implementation.
