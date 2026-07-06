# Auditor Feature

Purpose: read-only visual skeleton for audit overview, logs, event details, chain verification and evidence export.

Main components: `AuditPages.tsx` and shared audit table primitives.

Service interface: `auditService`.

Mock implementation: `mocks/appFixtures.ts` and `services/appServices.ts`.

Expected API integration: connect to read-only audit endpoints and export/verification request endpoints.

Security constraints: no edit, delete, repair or override controls are permitted for original audit records.

TODOs:
- TODO(D2-AUDIT): Replace mock verification progress with backend polling endpoint.
- TODO(D2-AUDIT): Replace mock export generation with tamper-evident export API.
