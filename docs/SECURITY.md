# ProcureMind AI — Security

This document describes the security controls implemented in version 1, the known
limitations, and the checklist to run before exposing a deployment. It reflects the code
in this repository; it is not a claim of certification.

## 1. Authentication

- ASP.NET Core Identity stores users and hashed passwords. Password policy: at least 8
  characters with upper case, lower case, digit and non-alphanumeric characters.
- The API issues short-lived JWT access tokens (issuer, audience, signing key and lifetime
  are validated) and long-lived refresh tokens.
- Refresh tokens are stored only as SHA-256 hashes. Each refresh rotates the token and
  revokes the previous one; sign-out revokes the stored refresh token.
- Sign-in, refresh and password flows are rate limited to 20 requests per minute per
  client IP (`429` with a correlation ID).
- Sign-in, failed sign-in, refresh, logout and password changes are written to the audit
  log.

### Not implemented in version 1

- Multi-factor authentication.
- Account lockout after repeated failures (rate limiting is the only throttle).
- SSO / OIDC / SAML.
- Email confirmation is not required for sign-in.
- Production JWT signing uses a symmetric key from configuration; key rotation is a
  deployment task, not automated.

## 2. Authorization

Roles: `Admin`, `Requester`, `DepartmentManager`, `ProcurementOfficer`, `FinanceOfficer`.

| Capability | Admin | Requester | Dept. Manager | Procurement | Finance |
| --- | --- | --- | --- | --- | --- |
| Own purchase requests | yes | yes | yes | yes | yes |
| Approve requests / POs | yes | no | yes | no | no |
| Vendors, RFQs, quotations, selections | yes | read | read | yes | read |
| Purchase orders and goods receipts | yes | own/dept | own/dept | yes | yes |
| Invoice upload, matching, approval | yes | no | no | no | yes |
| Record payments | yes | no | no | no | yes |
| Payment register (`/api/v1/payments`) | yes | no | no | no | yes |
| Reports and AI assistant | yes | scoped | scoped | yes | yes |
| Users, departments, approval rules | yes | no | no | no | no |
| Audit log viewer | yes | no | no | no | no |

- Every controller requires authentication unless it is explicitly anonymous (health,
  sign-in, refresh, forgot/reset password).
- Role checks are enforced on the API, not only in the SPA. The frontend route guards are
  a usability aid.
- Row-level access is enforced in the services: requesters see their own requests,
  department managers see their department, and procurement/finance/admin see the
  procurement scope. Client-supplied IDs are always re-checked against that scope.
- Mutating endpoints validate ownership and status transitions (for example, an issued PO
  can only change through a recorded amendment, and an approved invoice cannot be edited).

## 3. Secrets and configuration

- The repository contains no connection strings, JWT keys, SMTP passwords, storage keys or
  AI provider keys. `.env` files are git-ignored; only `.env.example` is committed.
- Production configuration comes from environment variables. The API refuses to start
  outside Development when `Jwt__SigningKey` is missing, too short, or still the
  development key.
- Production CORS is empty by default (same-origin nginx), and an empty allow-list denies
  cross-origin browser calls rather than allowing everything.
- Do not put secrets in frontend build variables, Docker build arguments or image layers.

## 4. Input handling and uploads

- DTOs use FluentValidation; errors are returned as Problem Details with a correlation ID.
- EF Core parameterizes SQL. The AI assistant never executes generated SQL.
- Uploads are limited to 25 MB at nginx and by `[RequestSizeLimit]` in the API. Quotation
  and invoice uploads accept only documented text, PDF and image types.
- Stored file names are generated server-side and scoped by key; invoice content is served
  through an authorized endpoint, not a public bucket URL.
- Uploaded invoices keep a SHA-256 hash and a normalized invoice number for duplicate
  detection.
- The nginx frontend adds `X-Content-Type-Options`, `X-Frame-Options`, a referrer policy
  and a content security policy suitable for the built SPA.

## 5. AI-specific controls

- AI is used for extraction, comparison commentary and assistant intent/replies only.
  Monetary calculations, matching, approvals and payments are deterministic backend code.
- Extracted values are parsed and validated; invalid output is rejected or marked for
  review, and a failed provider call does not fail the request that queued it.
- Prompts treat document text as data. The assistant maps a question to an allow-listed
  query tool, applies the caller's role scope inside that tool, and never sends raw rows
  or provider output to the database.
- Provider API keys stay server-side. AI usage is logged with provider, model, token and
  duration metadata for cost review.

## 6. Audit and logging

- `AuditLog` is append-only from the application: the API records entries and exposes no
  update or delete endpoint. Admin users can read it at `/audit-logs`.
- Records include actor, action, entity type and ID, before/after JSON where relevant,
  reason, correlation ID and timestamp.
- Passwords, tokens, API keys and full document contents are never written to audit
  payloads.
- The API logs request correlation IDs and error details without request bodies or
  credentials.

## 7. Production checklist

1. Generate a unique 32+ character `Jwt__SigningKey`; never reuse the development key.
2. Set the admin bootstrap password to a strong, unique value and rotate it after first
   sign-in.
3. Terminate TLS at the load balancer or reverse proxy and redirect HTTP to HTTPS.
4. Keep SQL Server and MinIO on private networks; only the web port is public.
5. Store all secrets in the platform secret manager, not in compose files or images.
6. Use a dedicated, least-privilege database login instead of `sa` where the platform
   allows it.
7. Enable database backups and test a restore (see `DEPLOYMENT.md`).
8. Configure `Frontend__AllowedOrigins__*` only if the SPA is served from a different
   origin; otherwise leave it empty.
9. Point AI provider keys at a funded account with usage limits, and monitor the AI usage
   page.
10. Review the audit log after deployment and confirm sign-in entries appear.
11. Run `scripts/smoke-prod.sh` against the deployed origin after every release.
12. Keep dependencies patched; CI builds and tests the backend and frontend on each change.

## 8. Reporting a vulnerability

Do not open a public issue containing exploit details or credentials. Report the issue
privately to the repository owner with reproduction steps, affected endpoint and impact.
