# Database Design

See the product requirements section 5 for the full intended schema (internal document, not in this repository).

## Implemented tables

Phase 0 / 1:

- `AppMeta`
- Identity tables (`AspNetUsers`, `AspNetRoles`, ...), `Departments`, `RefreshTokens`

Phase 2 (`AddProcurementAndAudit` migration):

- `PurchaseRequests` — unique `RequestNumber`, indexed `RequesterId`, `DepartmentId`, `Status`, `CreatedAtUtc`, `RowVersion` concurrency token.
- `PurchaseRequestItems` — cascades from the request, money as `decimal(18,2)`, quantity `decimal(18,3)`.
- `PurchaseRequestStatusHistory` — one row per status transition.
- `ApprovalRules` / `ApprovalRuleSteps` — configurable amount bands; steps store the required role and an optional approver amount limit.
- `ApprovalInstances` / `ApprovalInstanceSteps` — a snapshot of the resolved rule taken at submission, so later rule edits do not change an in-flight approval.
- `ApprovalDecisions` — approver, step, decision, comment, timestamp.
- `AuditLogs` — append-only; written by the application, never updated or deleted from the API.

Timestamps are UTC; monetary values are `decimal`, never floating point.
