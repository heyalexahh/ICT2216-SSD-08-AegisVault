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

## Local Frontend Development

Install frontend dependencies inside `frontend/`:

```powershell
cd frontend
npm ci
```

After dependencies are installed, start the React Vite dev server from the repository root:

```powershell
npm run dev
```

You can also run it directly from the frontend directory:

```powershell
cd frontend
npm run dev
```

The local frontend URL is `http://localhost:5173/` unless Vite selects another port.
