# AegisVault

AegisVault is a secure web application for crypto wallet transaction monitoring and risk-based decision support. It helps users record wallet profiles, manage trusted recipients, submit transaction records, evaluate transaction risk and review high-risk transactions before approval.

The platform does **not** execute blockchain transfers and does **not** store wallet private keys. It focuses on secure decision support, transaction risk evaluation, user re-authentication and tamper-evident audit logging.

## Website

```text
Production Website: https://aegisvault.monoclown.com/
Repository: https://github.com/AlexanderLiew/ICT2216-SSD-08-AegisVault
```

## Problem Statement

Digital wallets are widely used by students, gig workers, small merchants and cross-border senders. However, they are common targets for account takeover, social engineering, trusted-recipient fraud and session hijacking. Since blockchain transactions are irreversible, users may have little or no recovery path once a fraudulent transfer is made.

AegisVault addresses this by adding secure transaction review, risk-based decision support, stronger authentication and auditability around wallet-related actions.

## Key Features

### User Features

- Register and manage wallet profiles.
- Verify wallet ownership using wallet signature recovery.
- Manage trusted recipient wallet addresses.
- Submit manual transaction records.
- Import wallet transaction history.
- Evaluate transactions using configurable risk rules.
- Require re-authentication for high-risk transaction approval.
- Manage user-defined risk thresholds within administrator-defined limits.
- View transaction history and risk evaluation results.

### Administrator Features

- Manage user accounts.
- Enable, disable, lock or unlock users.
- Reset pending verification or recovery states.
- Configure system-wide risk parameter bounds.
- Receive alerts for selected high-severity security events.

### Auditor Features

- View audit logs in a read-only interface.
- Verify audit-chain integrity.
- Review tamper-evident audit evidence.
- Export audit evidence where supported.

## Security Features

AegisVault implements secure software controls across authentication, session management, access control, audit logging, deployment and CI/CD.

- **Two-stage login** using password authentication followed by TOTP or backup-code verification.
- **BCrypt password hashing** with no plaintext password storage.
- **Single-use backup codes** stored as BCrypt hashes.
- **JWT sessions in HttpOnly cookies**, backed by server-side revocation records.
- **CSRF protection** using SameSite cookies and double-submit token checks.
- **Role-based access control** for User, Administrator and Auditor roles.
- **Object-level authorisation** to prevent IDOR and cross-user access.
- **Tamper-evident audit logging** using hash chaining and Ed25519 signatures.
- **Separate application and audit databases** with restricted database roles.
- **TLS 1.2 / TLS 1.3** through Nginx and Cloudflare Full (Strict) mode in production.
- **Immutable image deployment** using SHA-256 image digests.
- **CI/CD security checks** using Semgrep, Trivy, Gitleaks, NuGet vulnerability audit, Flyway migration checks and OWASP ZAP.

## Tech Stack

### Frontend

- React 19
- React Router
- TypeScript
- Vite
- Vitest
- React Testing Library
- ESLint

### Backend

- ASP.NET Core / .NET 10
- C#
- PostgreSQL
- Entity Framework Core
- Npgsql
- BCrypt.Net-Next
- Otp.NET
- NSec.Cryptography for Ed25519 audit signatures
- MailKit / MimeKit for email delivery

### Infrastructure and DevOps

- Docker
- Docker Compose
- Nginx reverse proxy
- Flyway database migrations
- GitHub Actions
- GitHub Container Registry
- OWASP ZAP
- Semgrep
- Trivy
- Gitleaks
- Dependabot

## Repository Structure

```text
ICT2216-SSD-08-AegisVault
├── .github/workflows        # CI, CD and security testing workflows
├── backend                  # ASP.NET Core API and backend test project
├── frontend                 # React frontend application
├── database                 # Application/audit schemas and Flyway migrations
├── nginx                    # Nginx reverse proxy configuration
├── docker-compose.yml       # Local Docker stack
├── docker-compose.prod.yml  # Production deployment stack
└── README.md
```

## Running the Project Locally

The recommended way to run AegisVault locally is through Docker Compose. This starts the frontend, backend, Nginx reverse proxy, application database, audit database, Flyway migration containers and Adminer.

### Prerequisites

- Docker Desktop
- Node.js 24 or later, only required for frontend-only development
- .NET 10 SDK, only required for backend-only development

### Run the Full Stack with Docker

From the project root:

```powershell
docker compose up --build
```

After the containers start, open:

```text
Application: https://localhost:8080
Adminer:     http://localhost:8081
```

The application is served through Nginx on port `8080`, mapped to HTTPS port `443` inside the container. The browser may show a certificate warning in local development.

### Stop the Stack

```powershell
docker compose down
```

### Reset Local Databases

Use this only when you want to delete local database data and rebuild the databases from scratch:

```powershell
docker compose down -v
docker compose up --build
```

## Local Environment Variables

The local Docker setup includes development defaults for database passwords. Optional services such as email delivery and blockchain history import require environment variables.

Create a local `.env` file in the project root only when needed:

```env
APP_DB_PASSWORD=devpassword
AUDIT_OWNER_PASSWORD=devauditownerpassword
AUDIT_WRITER_PASSWORD=devauditwriterpassword
AUDIT_READER_PASSWORD=devauditreaderpassword

SMTP_HOST=
SMTP_PORT=587
SMTP_USERNAME=
SMTP_PASSWORD=
SMTP_FROM_ADDRESS=
SMTP_FROM_NAME=AegisVault

ETHERSCAN_API_KEY=
APP_BASE_URL=https://localhost:8080
```

Do **not** commit `.env` files, private keys, certificates, database passwords or API keys.

## Frontend-Only Development

Use this mode when working only on React pages, components or frontend tests.

```powershell
cd frontend
npm ci
npm run dev
```

Vite usually serves the frontend at:

```text
http://localhost:5173
```

Run frontend checks:

```powershell
npm run lint
npm run build
npm test
```

## Backend-Only Development

Use this mode when working on backend controls, services, mappers, controllers or tests.

```powershell
cd backend
dotnet restore
dotnet build
dotnet test
```

## Database and Migrations

AegisVault uses two PostgreSQL databases:

- **Application database** for users, wallets, transactions, trusted recipients, sessions and risk settings.
- **Audit database** for append-only audit records, audit verification and audit-chain evidence.

Flyway migration containers apply the application and audit migrations before the backend starts. The audit database uses separate owner, writer and reader roles to support least privilege and append-only audit enforcement.

## CI/CD Workflows

The repository uses GitHub Actions for automated validation and deployment.

| Workflow | Purpose |
|---|---|
| `ci-checks.yml` | Runs frontend linting, TypeScript checks, backend build/tests, Semgrep, Trivy, NuGet dependency audit, Gitleaks and Flyway migration checks. |
| `cicd.yml` | Builds Docker images, scans them with Trivy, pushes them to GHCR and deploys the production stack by immutable image digest. |
| `zap.yml` | Runs an OWASP ZAP baseline scan against an ephemeral running stack after CI passes on `main`. |
| `zapauthenticated.yml` | Runs a manually triggered authenticated ZAP active scan using Playwright login and TOTP. |

## Testing

### Frontend Tests

```powershell
cd frontend
npm test
```

### Backend Tests

```powershell
cd backend
dotnet test
```

### Full CI Validation

CI is automatically triggered on pushes and pull requests to `main`. The pipeline validates source code, dependency security, secret exposure, database migration safety and web security scanning evidence.

## Production Deployment Summary

Production deployment is handled through GitHub Actions. The deployment workflow builds Docker images, scans them, pushes them to GitHub Container Registry and captures the SHA-256 image digest. The production Docker Compose file references images by immutable digest instead of mutable tags.

Runtime secrets are supplied through GitHub Secrets and written to the production server during deployment. TLS certificates are injected during deployment and mounted read-only into the Nginx container.

## Security Notes

- Do not commit `.env` files, TLS certificates, private keys, database passwords or API keys.
- Use GitHub Secrets for deployment credentials.
- Use the generated backup codes only once and store them safely.
- Admin and Auditor accounts should remain separate to preserve separation of duties.
- The application is designed for secure transaction monitoring and risk review, not for executing blockchain transfers.
