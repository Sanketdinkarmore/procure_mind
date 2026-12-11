# API Documentation

Base route: `/api/v1`. Interactive docs: Swagger UI at `/swagger` when the API is running locally.

## Conventions

- All protected endpoints require `Authorization: Bearer {accessToken}`.
- Errors use RFC 7807 Problem Details (`application/problem+json`) with `title`, `status`, `detail`, `instance`, `traceId` and `correlationId`.
- Validation failures return `400` with an `errors` map keyed by property name. FluentValidation validators run for every action argument.
- Requests may send `X-Correlation-Id`; the value is echoed back and stored on audit records.
- Collections are paginated (`page`, `pageSize`) and support sorting/filtering where documented.
- Enums serialize as PRD wire names, e.g. `PENDING_APPROVAL`, `CHANGES_REQUESTED`.
- Auth endpoints are rate limited (20 requests/minute per IP); exceeding it returns `429`.

## Authentication

- `POST /api/v1/auth/login`
- `POST /api/v1/auth/refresh`
- `POST /api/v1/auth/logout`
- `POST /api/v1/auth/forgot-password` — always returns `202`; for an active account it generates a reset token and sends a link to `{Frontend:BaseUrl}/reset-password?email=…&token=…` through the configured email transport.
- `POST /api/v1/auth/reset-password` — body `{ "email", "token", "newPassword" }`; revokes every active refresh token and writes an audit record.
- `GET /api/v1/auth/me`

## Users and departments

- `GET /api/v1/users` (Admin)
- `POST /api/v1/users` (Admin)
- `GET /api/v1/users/{id}` (Admin)
- `PUT /api/v1/users/{id}` (Admin)
- `PATCH /api/v1/users/{id}/status` (Admin)
- `PUT /api/v1/users/{id}/roles` (Admin)
- `GET /api/v1/departments`
- `GET /api/v1/departments/{id}`
- `POST /api/v1/departments` (Admin)
- `PUT /api/v1/departments/{id}` (Admin)

## Purchase requests

- `GET /api/v1/purchase-requests` — filters: `search`, `status`, `departmentId`, `requesterId`, `awaitingMyAction`; paging: `page`, `pageSize`; sorting: `sortBy`, `sortDescending`.
- `POST /api/v1/purchase-requests`
- `GET /api/v1/purchase-requests/{id}`
- `PUT /api/v1/purchase-requests/{id}` — only `DRAFT` or `CHANGES_REQUESTED`, owner or Admin.
- `POST /api/v1/purchase-requests/{id}/submit` — resolves the amount-based approval rule and creates the approval instance.
- `POST /api/v1/purchase-requests/{id}/cancel`
- `POST /api/v1/purchase-requests/{id}/request-changes` — body `{ "reason": "..." }`; equivalent to a `CHANGES_REQUESTED` decision at the current approval step.
- `GET /api/v1/purchase-requests/{id}/approvals` — approval timeline.
- `POST /api/v1/purchase-requests/{id}/approvals/decision` — body `{ "decision": "Approved|Rejected|ChangesRequested", "comments": "..." }`.

Scope: requesters see their own requests, department managers see their own plus their department's, and Admin / ProcurementOfficer / FinanceOfficer see all.

## Approval rules

- `GET /api/v1/approval-rules` (Admin)
- `POST /api/v1/approval-rules` (Admin)
- `PUT /api/v1/approval-rules/{id}` (Admin)

Default bands are seeded as configuration rows: up to 25,000 (DepartmentManager), 25,001–1,00,000 (DepartmentManager, Admin), above 1,00,000 (DepartmentManager, Admin, Admin).

## Vendors

- `GET /api/v1/vendors` — filters: `search`, `status`, `category`; paging: `page`, `pageSize`.
- `POST /api/v1/vendors` (Admin, ProcurementOfficer)
- `GET /api/v1/vendors/{id}`
- `PUT /api/v1/vendors/{id}` (Admin, ProcurementOfficer)
- `GET /api/v1/vendors/{id}/history` — RFQs the vendor was invited to, with communication status.

## RFQs

- `GET /api/v1/rfqs` — filters: `search`, `status`; paging.
- `POST /api/v1/rfqs` — body `{ "purchaseRequestId", "closingDate", "description", "vendorIds" }`; the source request must be `APPROVED`.
- `GET /api/v1/rfqs/{id}`
- `POST /api/v1/rfqs/{id}/send` — generates the RFQ PDF, records communications and outbox emails.
- `GET /api/v1/rfqs/{id}/quotations` — quotations received for the RFQ.
- `POST /api/v1/rfqs/{id}/quotations` — record a quotation manually (`VendorId`, dates, currency, optional declared totals, delivery/warranty/payment terms, line items).

## Quotations and documents

- `GET /api/v1/quotations/{id}`
- `GET /api/v1/quotations/{id}/documents` — documents with the latest extraction run.
- `POST /api/v1/quotations/{id}/documents` — multipart upload (`file`); PDF, TXT, Markdown, PNG or JPEG up to 10 MB.
- `GET /api/v1/quotations/{id}/documents/{documentId}/download`
- `POST /api/v1/quotations/{id}/documents/{documentId}/extract` — queues extraction and returns `202` with a `PENDING` run; the result is read from the documents list.
- `POST /api/v1/quotations/{id}/documents/{documentId}/apply` — applies a reviewed/corrected extraction: header fields plus replacement line items. Totals are recalculated server-side and the change is audited.

Extraction runs in the background, survives an API restart through Pending rows, uses Gemini and/or OpenRouter with automatic fallback, and records provider, model, prompt version, token usage and duration. A failure is stored on the run and never blocks the manual quotation flow.

## Notifications and email

- `GET /api/v1/notifications` — filters: `unreadOnly`; paging.
- `GET /api/v1/notifications/unread-count` — `{ "count": n }`.
- `POST /api/v1/notifications/{id}/read`
- `POST /api/v1/notifications/read-all`
- `GET /api/v1/notifications/outbox` (Admin) — recorded email attempts, delivery status and last error.
- `GET /api/v1/notifications/email-mode` — `DEMO` or `REAL`, so simulated delivery is never presented as real.

## Quotation comparison and vendor selection

- `GET /api/v1/rfqs/{id}/comparison` — deterministic comparison: per-quotation totals, delivery, warranty, payment terms, expiry, item matrix, missing-information lists, comparable/ranked flags, the lowest compliant total, the active selection and the latest AI run.
- `POST /api/v1/rfqs/{id}/comparison/recommendation` (Admin, ProcurementOfficer) — queues an AI explanation and returns `202` with a `PENDING` run. Poll `GET .../comparison`. Without configured keys the run is stored as `FAILED` with an explanatory message; the deterministic comparison is unaffected.
- `POST /api/v1/rfqs/{id}/select-vendor` (Admin, ProcurementOfficer) — body `{ "quotationId", "decisionReason", "aiRecommendationId" }`; `decisionReason` is required (10–2000 chars). Records the human decision, supersedes the previous active selection, marks the quotation `SELECTED`, moves the RFQ to `UNDER_EVALUATION` and writes an audit record.
- `GET /api/v1/rfqs/{id}/selections` — selection history, newest first, with `supersededAtUtc` marking replaced decisions.

Rules: amounts are never converted between currencies (a mismatch is a warning and blocks comparability), quotation `grandTotal` must agree with its line items, expired/withdrawn quotations are excluded from ranking, and the AI answer is rejected unless it references a quotation of this RFQ — it is explanation only, never a source of values.

## AI usage

- `GET /api/v1/ai/usage?recent=20` (Admin) — totals, per-provider/model runs and statuses, token usage and the most recent extraction runs.
