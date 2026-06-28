# AegisVault

## Problem Statement
Digital wallets are now essential for users such as gig workers, students, small merchants, and cross-border senders. However, their accessibility makes them frequent targets of account takeover, social engineering transfer fraud, and session hijacking. Because blockchain transactions are irreversible, users often have no recovery path once fraud occurs.

## Project Description
AegisVault is a secure web application (with mobile browser support and a companion Android app extension) focused on crypto wallet transaction monitoring and risk-based decision support.

Users can:
- Register wallet profiles
- Manage trusted recipient wallet addresses
- Submit transaction records
- Review high-risk transactions before approval

The platform does **not** execute blockchain transfers or store private keys. Instead, it evaluates transaction risk using configurable rules, including:
- Recipients outside trusted lists
- Amounts above user-defined thresholds
- Repeated high-value activity in short time windows

High-risk actions require explicit user re-authentication before approval.

Security is built in through secure authentication, bcrypt password hashing, JWT-based session handling, role-based access control, server-side input validation, CSRF protection, and audit logging. Sensitive events are also written to a hash-chained log that is periodically anchored to a local proof-of-work blockchain to support tamper-evident auditing.

## Tech Stack
**Frontend**
- React (web)
- React Native (mobile)

**Backend**
- C# and ASP.NET Core
- PostgreSQL (application data and audit chain in separate databases with restricted credentials)
- BCrypt.Net-Next
- JWT
- System.Security.Cryptography
- NSec.Cryptography (Ed25519 signatures for audit log entries)

## Full Stack Local Development (Docker)

This runs the complete stack: frontend, backend, and both PostgreSQL databases. The database schema is applied automatically on first start.

### Prerequisites
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)
- Node.js v20.19+ or v22.12+ (only needed for frontend-only mode below)

### Running the full stack

```powershell
docker compose up --build
```

- App: http://localhost:8080
- DB GUI (Adminer): http://localhost:8081

On first run, Docker will automatically create all database tables from the SQL schema files in `database/`.



## Local Frontend Development

For frontend skeleton review, use the Vite development server instead of Docker/nginx.

1. Install frontend dependencies:

```powershell
cd frontend
npm ci
```

2. Enable frontend mock mode:

```powershell
$env:VITE_USE_MOCK_API="true"
```

3. Start Vite and open the local URL:

```powershell
npm run dev
```

Vite serves the frontend at `http://localhost:5173/` unless it selects another port. The Development Preview buttons for Standard User, Administrator and Auditor only appear on the Vite development server with mock mode enabled.
