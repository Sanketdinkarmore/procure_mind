# ProcureMind AI
## Product Requirements Document (PRD)

**Product:** ProcureMind AI  
**Category:** AI-powered Procurement & Vendor Intelligence Platform  
**Document Type:** Product & Technical Requirements  
**Version:** 1.0  
**Status:** Approved for implementation  
**Architecture:** Modular Monolith  
**Primary Backend:** C# / ASP.NET Core Web API  
**Frontend:** React + TypeScript  
**Database:** Microsoft SQL Server  
**AI:** Gemini API with configurable OpenRouter fallback  
**Deployment:** Docker + AWS

---

# 1. Product Vision

ProcureMind AI is an enterprise-style procurement management platform designed to manage the complete purchasing lifecycle within an organization.

The platform centralizes purchase requests, approval workflows, vendor management, quotation collection, AI-powered document extraction, vendor comparison, purchase order generation, goods receipt, invoice verification and financial reporting.

Its central differentiator is the integration of Large Language Models into practical procurement workflows.

Rather than acting as a standalone chatbot, AI assists users with:
- Extracting structured information from vendor quotations and invoices.
- Comparing vendor proposals.
- Identifying discrepancies between purchase orders, goods receipts and invoices.
- Generating evidence-based recommendations.
- Answering natural-language questions about procurement records.
- Producing understandable procurement reports.

The application must remain reliable when AI services are unavailable. All critical business operations must be controlled by deterministic backend logic.

## 1.1 Main Objective

Build a complete, demonstrable procurement application that showcases:

- Enterprise backend development with ASP.NET Core.
- Object-oriented programming and SOLID principles.
- REST API design.
- Entity Framework Core and relational database design.
- Authentication and role-based authorization.
- Complex business workflows.
- Background processing.
- Document processing and storage.
- LLM integration and structured AI outputs.
- React and TypeScript application development.
- Automated testing, Docker and deployment.

## 1.2 Target Users

The initial application represents one organization with multiple departments and users.

It is not a multi-tenant SaaS application in version one.

---

# 2. User Roles and Permissions

Five primary roles are required.

## 2.1 Administrator

Responsibilities:
- Manage users.
- Assign roles.
- Manage departments.
- Configure company settings.
- Configure approval thresholds.
- Manage notification settings.
- View audit logs.
- Manage AI provider configuration status.
- View system health.

Permissions:
- Full administrative access.
- Cannot bypass the audit trail.
- Sensitive configuration values must never be exposed through ordinary API responses.

## 2.2 Employee / Requester

Responsibilities:
- Create purchase requests.
- Edit draft requests.
- Submit requests.
- View their own requests.
- View approval status.
- Respond to requests for changes.
- View purchase and delivery status where authorized.

Restrictions:
- Cannot approve their own requests.
- Cannot create purchase orders.
- Cannot approve invoices.

## 2.3 Department Manager

Responsibilities:
- View requests from their department.
- Review purchase justification.
- Approve or reject requests.
- Request modifications.
- Add approval comments.
- View department purchasing reports.

Restrictions:
- Cannot approve requests outside their authorization.
- Cannot approve requests above their configured approval limit.
- Cannot approve their own purchase request.

## 2.4 Procurement Officer

Responsibilities:
- Manage vendors.
- Create RFQs.
- Send quotation requests.
- Record vendor responses.
- Upload quotations.
- Run AI document extraction.
- Compare vendor quotations.
- Record vendor selection decisions.
- Generate purchase orders.
- Record goods receipts.

## 2.5 Finance Officer

Responsibilities:
- View purchase orders and goods receipts.
- Upload invoices.
- Review extracted invoice details.
- View three-way matching results.
- Resolve discrepancies.
- Approve invoices for payment.
- Record payment status and reference.
- View financial reports.

No role may bypass authorization by manipulating frontend requests.

---

# 3. Core Product Modules

## 3.1 Authentication and User Management

Features:
- Login and logout.
- Password hashing.
- User management.
- Role assignment.
- Department assignment.
- User activation/deactivation.
- JWT authentication.
- Refresh-token rotation.
- Password reset workflow.
- Session revocation.

Requirements:
- Use ASP.NET Core Identity.
- Use secure password hashing provided by Identity.
- Access tokens must have short configurable lifetimes.
- Store refresh tokens securely as hashes.
- Revoke refresh tokens during logout or account deactivation.
- Enforce authorization on the backend.
- Use HTTPS in production.

Initial setup must provide a secure administrator bootstrap process. Never ship a hardcoded default administrator password.

## 3.2 Dashboard

Create role-aware dashboards.

Administrator dashboard:
- Total purchase requests.
- Total approved purchase value.
- Pending approvals.
- Active vendors.
- Open purchase orders.
- Pending invoices.
- Recent system activity.

Requester dashboard:
- My purchase requests.
- Draft requests.
- Pending approvals.
- Approved and rejected requests.
- Recent purchase activity.

Manager dashboard:
- Pending department approvals.
- Approved department spending.
- Rejected requests.
- Requests awaiting modification.

Procurement dashboard:
- Approved requests awaiting sourcing.
- Active RFQs.
- Pending vendor quotations.
- Purchase orders awaiting action.
- Recent vendor activity.

Finance dashboard:
- Pending invoices.
- Matching exceptions.
- Invoices awaiting review.
- Approved invoices awaiting payment.
- Total recorded payments.

Dashboard figures must be calculated from persisted business records. Do not generate fake live figures through AI.

## 3.3 Purchase Request Management

A requester can create a purchase request.

Required fields:
- Request number.
- Title.
- Department.
- Business justification.
- Requested delivery date.
- Priority.
- Currency.
- Estimated total.
- Supporting attachments.
- Line items.

Each line item contains:
- Item name.
- Description.
- Quantity.
- Unit of measurement.
- Estimated unit price.
- Estimated line total.
- Optional product specifications.

Supported statuses:

DRAFT  
SUBMITTED  
PENDING_APPROVAL  
CHANGES_REQUESTED  
APPROVED  
REJECTED  
CANCELLED  
IN_SOURCING  
COMPLETED

Workflow:
1. Employee creates a draft.
2. Adds one or more line items.
3. Saves the draft.
4. Submits the request.
5. Backend validates all required information.
6. Approval workflow determines the appropriate approver.
7. Manager receives a notification.
8. Manager approves, rejects or requests changes.
9. Requester receives the decision.
10. Approved requests become available to procurement.

Business rules:
- Drafts can be edited by their creator.
- Submitted requests cannot be edited directly.
- Changes must follow a request-modification workflow.
- Approved requests cannot be silently modified.
- Cancelled requests retain their history.
- Every status transition must be recorded.

## 3.4 Approval Workflow Engine

Implement a configurable, rule-based approval engine.

Initial configuration:
- Requests up to ₹25,000: Department Manager.
- ₹25,001–₹1,00,000: Department Manager followed by Administrator or configured senior approver.
- Above ₹1,00,000: Department Manager followed by Administrator and an additional configured approver.

These thresholds are sample defaults, not hardcoded rules.

The administrator must be able to configure:
- Minimum and maximum amount.
- Required approval sequence.
- Eligible approver role.
- Whether sequential approval is required.
- Whether the requester can be an approver (default: no).

Approval records must preserve:
- Request ID.
- Approver ID.
- Approval step.
- Decision.
- Comments.
- Decision timestamp.

The backend must enforce approval limits even when requests are submitted directly through the API.

## 3.5 Vendor Management

Vendor information:

- Vendor code.
- Legal/business name.
- Contact person.
- Email.
- Phone.
- Address.
- Tax/GST identification where applicable.
- Country.
- Payment terms.
- Vendor category.
- Vendor status.
- Notes.

Vendor statuses:
- ACTIVE.
- INACTIVE.
- UNDER_REVIEW.
- BLOCKED.

Features:
- Create and update vendors.
- Search and filter vendors.
- View vendor purchasing history.
- View associated quotations.
- View purchase orders.
- View invoice history.
- View performance summaries.
- Block or deactivate vendors.

Do not allow blocked vendors to be selected for new purchase orders without an explicit authorized override and audit record.

## 3.6 Request for Quotation (RFQ)

Procurement officers can create an RFQ from an approved purchase request.

RFQ fields:
- RFQ number.
- Source purchase request.
- Issue date.
- Closing date.
- Currency.
- Description.
- Requested items.
- Selected vendors.
- Status.

RFQ statuses:
- DRAFT.
- ISSUED.
- RESPONSES_RECEIVED.
- UNDER_EVALUATION.
- CLOSED.
- CANCELLED.

Workflow:
1. Procurement officer opens an approved purchase request.
2. Creates an RFQ.
3. Selects vendors.
4. System generates an RFQ PDF.
5. Procurement officer sends it through email or demo mode.
6. Vendor responses are recorded.
7. Quotations are uploaded.
8. Each quotation is linked to the appropriate vendor and RFQ.

The system must support both communication modes.

### Demo mode

- Use realistic sample vendors.
- Simulate sending an RFQ.
- Display a simulated delivery result.
- Allow procurement officers to manually record vendor responses.
- Allow sample quotation documents to be uploaded.
- Clearly mark simulated communications.

### Real email mode

- Integrate with a configurable email provider through SMTP or an appropriate email service.
- Send RFQ messages to vendor contacts.
- Include the generated RFQ PDF.
- Send notifications when quotations are recorded or received through supported workflows.
- Log delivery attempts and provider responses.
- Support retrying transient failures.
- Never mark an email as delivered merely because a message was queued.

Vendor responses can initially be entered by procurement staff. A public vendor response portal is outside version one.

## 3.7 Document Management

Support PDF uploads for:
- Vendor quotations.
- Vendor invoices.
- Purchase order attachments.
- Supporting purchase documents.

Requirements:
- Validate MIME type and file extension.
- Validate file size.
- Generate safe server-side file identifiers.
- Store original documents in private storage.
- Keep storage paths separate from public URLs.
- Store metadata in SQL Server.
- Prevent direct unauthorized document access.
- Provide secure download endpoints.
- Record uploader, upload date and document category.
- Support document processing status.

Initial document processing statuses:

UPLOADED  
QUEUED  
PROCESSING  
PROCESSED  
NEEDS_REVIEW  
FAILED

Use a storage abstraction so local development storage and AWS S3 can be switched through configuration.

For scanned PDFs, implement an OCR-capable extraction fallback. If OCR is not configured or fails, clearly report that manual review is required.

Do not assume every PDF contains extractable text.

## 3.8 AI Document Intelligence

This is one of the central features of ProcureMind.

Support two document types:

1. Vendor quotations.
2. Vendor invoices.

### Quotation extraction

Extract:
- Vendor name.
- Vendor quotation number.
- Quotation date.
- Expiry date.
- Currency.
- Line item descriptions.
- Quantities.
- Unit prices.
- Tax rates and amounts.
- Discounts.
- Delivery timeline.
- Warranty information.
- Payment terms.
- Grand total.

### Invoice extraction

Extract:
- Vendor name.
- Invoice number.
- Invoice date.
- Due date.
- Currency.
- Purchase order reference.
- Line items.
- Quantities.
- Unit prices.
- Tax details.
- Discount.
- Total amount.
- Payment terms.

AI must return structured JSON matching application-defined schemas.

Each extracted value should support:
- Value.
- Confidence score.
- Source evidence or text snippet where available.
- Human verification status.

Do not treat model confidence as proof of correctness.

After extraction:
1. Validate JSON structure.
2. Validate required fields.
3. Validate numeric values.
4. Recalculate line totals and document totals.
5. Compare totals against extracted values.
6. Mark incomplete or inconsistent records for review.
7. Allow an authorized user to edit extracted fields.
8. Preserve extraction and correction history.

Never automatically approve an invoice based solely on an AI result.

## 3.9 AI Vendor Comparison

Compare vendors for a specific RFQ.

Comparison dimensions:
- Total cost.
- Unit prices.
- Delivery time.
- Warranty.
- Payment terms.
- Quotation validity.
- Availability of requested items.
- Missing or unclear terms.

Backend responsibilities:
- Normalize currencies before comparing prices.
- Validate quotation completeness.
- Calculate totals.
- Identify missing items.
- Identify mismatched quantities.
- Apply deterministic comparison rules.

AI responsibilities:
- Explain the differences.
- Summarize advantages and disadvantages.
- Explain trade-offs.
- Produce a recommendation with evidence.
- Identify information that requires manual verification.

AI must not invent missing warranty, delivery or pricing information.

Every recommendation must be associated with the quotations used to generate it.

Procurement officer must manually select the vendor and enter a decision explanation.

The selection record must preserve:
- Selected vendor.
- Selected quotation.
- Selection date.
- Selecting user.
- AI recommendation reference, if available.
- Human decision explanation.

## 3.10 Purchase Order Management

Generate purchase orders from approved vendor selections.

Purchase order fields:
- PO number.
- Vendor.
- Purchase request.
- RFQ.
- Selected quotation.
- Issue date.
- Expected delivery date.
- Currency.
- Payment terms.
- Line items.
- Tax.
- Discounts.
- Subtotal.
- Grand total.
- Terms and conditions.
- Status.

Statuses:
- DRAFT.
- PENDING_APPROVAL.
- APPROVED.
- ISSUED.
- PARTIALLY_RECEIVED.
- FULLY_RECEIVED.
- CLOSED.
- CANCELLED.

Features:
- Generate PO PDF.
- Download PDF.
- Send PO by email.
- Simulate sending in demo mode.
- Track communication history.
- View PO details and line items.
- Record PO approval.
- Preserve revision history.

Once issued, a purchase order cannot be silently modified.

Any permitted amendment must create a revision with a reason and audit record.

## 3.11 Goods Receipt Management

Record the physical delivery of purchased goods.

Goods receipt fields:
- Receipt number.
- Purchase order.
- Received date.
- Received by.
- Delivery reference.
- Notes.
- Receipt line items.

Each receipt line contains:
- PO line item.
- Ordered quantity.
- Previously received quantity.
- Current received quantity.
- Damaged quantity.
- Rejected quantity.
- Accepted quantity.

Business rules:
- Accepted quantity cannot exceed the valid remaining quantity.
- Partial receipts must be supported.
- Multiple receipts can belong to one purchase order.
- Receipt status must update the purchase order.
- Damaged and rejected quantities must be recorded separately.
- Receipt records cannot be deleted after financial matching without a controlled correction workflow.

## 3.12 Invoice Management

Finance officers can upload vendor invoices.

Workflow:
1. Upload invoice.
2. Validate file.
3. Identify vendor and PO reference.
4. Run AI extraction.
5. Review extracted fields.
6. Associate invoice with the appropriate purchase order.
7. Perform three-way matching.
8. Review discrepancies.
9. Approve or reject for payment.
10. Record payment status.

Invoice statuses:

UPLOADED  
PROCESSING  
NEEDS_REVIEW  
MATCHED  
DISCREPANCY  
PENDING_FINANCE_APPROVAL  
APPROVED_FOR_PAYMENT  
REJECTED  
PARTIALLY_PAID  
PAID  
CANCELLED

Duplicate detection:
- Vendor ID.
- Invoice number.
- Normalized invoice number.
- Optional document hash.

Prevent duplicate invoices from being approved for payment.

## 3.13 Three-Way Matching Engine

Compare:

1. Purchase order.
2. Goods receipt.
3. Vendor invoice.

Example:

Purchase order:
- 10 monitors.
- ₹18,000 each.
- Total before tax: ₹1,80,000.

Goods receipt:
- 10 accepted monitors.

Invoice:
- 12 monitors.
- ₹18,000 each.
- Total before tax: ₹2,16,000.

Expected result:
- Quantity mismatch.
- Invoice amount mismatch.
- Status: DISCREPANCY.

Matching rules:
- Compare vendor identity.
- Compare PO reference.
- Compare line item quantities.
- Compare unit prices.
- Compare taxes.
- Compare accepted quantities.
- Compare total values.
- Apply configurable tolerances.

Support partial deliveries and partial invoices.

Matching output must include:
- Matching status.
- Matched line items.
- Quantity discrepancies.
- Price discrepancies.
- Tax discrepancies.
- Total discrepancies.
- Explanation of every exception.

The backend must calculate matching results using deterministic rules.

AI can explain discrepancies in plain language, but must not determine the financial result.

Finance officers can:
- Accept a valid match.
- Reject the invoice.
- Request clarification.
- Record a documented exception.
- Approve for payment when permitted.

All overrides require a reason and audit entry.

## 3.14 Finance and Payment Tracking

This is a payment-tracking module, not a banking application.

Features:
- Record payment approval.
- Record payment date.
- Record payment amount.
- Record payment reference.
- Record payment method.
- Support partial payments.
- Display remaining payable amount.
- Mark invoice as paid when fully settled.

No real bank transfers or payment gateway integration in version one.

## 3.15 AI Procurement Assistant

Provide an authenticated natural-language assistant.

Example questions:
- Which vendors have the highest invoice discrepancy rate?
- Show pending purchase requests above ₹1 lakh.
- What is our total procurement spending this quarter?
- Which purchase orders have not been fully received?
- Summarize spending by department.
- Which invoices are awaiting finance approval?
- Compare the last three quotations for a particular RFQ.

Architecture:
1. Authenticate the user.
2. Determine the requested operation.
3. Resolve intent using the LLM.
4. Validate the requested operation against an allowlist of supported tools.
5. Execute authorized backend query handlers.
6. Apply role-based data restrictions.
7. Return structured results.
8. Allow the LLM to generate a readable explanation.

Never allow unrestricted SQL generation or direct LLM database access.

All business calculations must be performed by backend services.

The assistant must:
- Respect user permissions.
- Identify when data is unavailable.
- Show the period and filters used.
- Link answers to relevant records.
- Avoid exposing data from other departments to unauthorized users.
- Refuse unsupported actions.
- Never perform approvals or payments autonomously.

## 3.16 Reports and Analytics

Standard reports:
- Purchase spending by department.
- Purchase spending by vendor.
- Purchase spending over time.
- Pending approval report.
- Purchase request status report.
- Vendor quotation comparison history.
- Purchase order status report.
- Invoice discrepancy report.
- Payment status report.
- Vendor performance summary.

Support:
- Date filters.
- Department filters.
- Vendor filters.
- Status filters.
- CSV export.
- PDF export for selected reports.

All numeric values must originate from database queries and deterministic calculations.

## 3.17 Notifications

In-app notifications:
- Request submitted.
- Approval required.
- Request approved.
- Request rejected.
- Changes requested.
- RFQ issued.
- Quotation received.
- PO issued.
- Goods received.
- Invoice uploaded.
- Invoice discrepancy detected.
- Invoice approved.
- Payment recorded.

Email notifications:
- Configurable email provider.
- Reusable templates.
- Retry support.
- Delivery status.
- Failure logging.

Use background processing for non-critical notifications.

## 3.18 Audit Logs

Audit important events:
- Login and logout.
- User and role changes.
- Purchase request changes.
- Approval decisions.
- Vendor changes.
- Quotation uploads.
- AI extraction results and corrections.
- Vendor selections.
- Purchase order creation and revisions.
- Goods receipts.
- Invoice changes.
- Matching overrides.
- Payment updates.
- Configuration changes.

Audit record:
- Actor ID.
- Action.
- Entity type.
- Entity ID.
- Timestamp.
- Correlation ID.
- Relevant before/after values where appropriate.
- Reason or comment.

Audit logs must be append-only from the application's normal user interface and API.

Never store passwords, access tokens, API keys or sensitive credentials in audit payloads.

---

# 4. Technical Architecture

## 4.1 High-Level Architecture

React + TypeScript Frontend  
↓ HTTPS / REST API  
ASP.NET Core Web API  
↓  
Application Layer  
↓  
Domain Layer  
↓  
Infrastructure Layer  
↓  
SQL Server / File Storage / Email Provider / LLM Provider

Background processing:

ASP.NET Core API  
↓  
Hangfire  
↓  
Document Processing / Email Delivery / Scheduled Notifications

AI processing:

Document Upload  
↓  
Document Storage  
↓  
Background Processing  
↓  
Text Extraction / OCR  
↓  
AI Provider Abstraction  
↓  
Structured JSON  
↓  
Validation Service  
↓  
Database Persistence  
↓  
Human Review

## 4.2 Backend Architecture

Use a modular monolith with clear boundaries.

Recommended solution:

ProcureMind.sln

src/
  ProcureMind.API/
  ProcureMind.Application/
  ProcureMind.Domain/
  ProcureMind.Infrastructure/

  Modules/
    Identity/
    Procurement/
    Vendors/
    Sourcing/
    Documents/
    PurchaseOrders/
    Receiving/
    Invoices/
    Finance/
    AI/
    Notifications/
    Reporting/
    Audit/

tests/
  ProcureMind.UnitTests/
  ProcureMind.IntegrationTests/
  ProcureMind.ArchitectureTests/

Each module should have clear responsibilities.

Do not create a separate deployable microservice for every module.

Use dependency injection and interfaces for infrastructure services.

## 4.3 Technology Stack

Backend:
- C#
- .NET 10 LTS
- ASP.NET Core Web API
- Entity Framework Core 10
- ASP.NET Core Identity
- FluentValidation
- Swagger / OpenAPI

Frontend:
- React
- TypeScript
- Vite
- Tailwind CSS
- React Router
- TanStack Query
- React Hook Form
- Zod
- A reusable component system

Database:
- Microsoft SQL Server
- EF Core migrations
- Appropriate indexes and constraints

Background jobs:
- Hangfire
- SQL Server-backed Hangfire storage for initial deployment

AI:
- Gemini API
- OpenRouter as an alternate configurable provider
- Structured JSON output
- Provider abstraction
- Prompt versioning

Document storage:
- Local storage in development
- Private AWS S3 bucket in production

Communication:
- SMTP or configurable transactional email provider
- Demo communication adapter

Testing:
- xUnit
- ASP.NET Core integration testing
- Frontend component and integration tests
- Playwright for critical end-to-end flows

Deployment:
- Docker
- Docker Compose for local development
- AWS deployment
- GitHub Actions

## 4.4 AI Provider Abstraction

Create:

ILLMProvider

Responsibilities:
- Send model requests.
- Support structured output.
- Return normalized responses.
- Report provider errors.
- Record token usage where available.
- Support timeouts and cancellation.

Implement:
- GeminiProvider.
- OpenRouterProvider.

Provider selection must be configurable.

Fallback should only occur for eligible transient errors or provider availability failures.

Do not retry invalid requests, authentication failures or schema validation failures blindly.

All provider keys must be stored in environment variables or secure deployment secrets.

The application must remain usable when both providers are unavailable.

---

# 5. Database Design

Use SQL Server with EF Core.

All entities should have:
- Primary key.
- CreatedAtUtc.
- UpdatedAtUtc where appropriate.
- CreatedBy where appropriate.
- Appropriate foreign keys.
- Concurrency control where needed.

Use UTC for stored timestamps.

Use decimal for monetary values. Never use floating-point types for currency.

Use a consistent strategy for soft deletion, where appropriate. Financial and audit records must not be silently deleted.

## 5.1 Identity Tables

### Users
- Id
- FirstName
- LastName
- Email
- PasswordHash (managed by Identity)
- DepartmentId
- IsActive
- CreatedAtUtc

### Roles
Use ASP.NET Core Identity roles.

Initial roles:
- Admin
- Requester
- DepartmentManager
- ProcurementOfficer
- FinanceOfficer

### Departments
- Id
- Name
- Code
- ManagerUserId
- IsActive

### RefreshTokens
- Id
- UserId
- TokenHash
- ExpiresAtUtc
- RevokedAtUtc
- CreatedAtUtc

## 5.2 Procurement Tables

### PurchaseRequests
- Id
- RequestNumber
- RequesterId
- DepartmentId
- Title
- Description
- BusinessJustification
- Priority
- CurrencyCode
- EstimatedTotal
- RequestedDeliveryDate
- Status
- SubmittedAtUtc

### PurchaseRequestItems
- Id
- PurchaseRequestId
- ItemName
- Description
- Quantity
- UnitOfMeasure
- EstimatedUnitPrice
- EstimatedLineTotal
- SpecificationsJson

### ApprovalRules
- Id
- Name
- MinimumAmount
- MaximumAmount
- CurrencyCode
- IsActive
- Priority

### ApprovalRuleSteps
- Id
- ApprovalRuleId
- StepNumber
- RequiredRole
- MaximumApproverAmount

### ApprovalInstances
- Id
- PurchaseRequestId
- CurrentStep
- Status
- CreatedAtUtc
- CompletedAtUtc

### ApprovalDecisions
- Id
- ApprovalInstanceId
- ApproverUserId
- StepNumber
- Decision
- Comments
- DecidedAtUtc

## 5.3 Vendor and Sourcing Tables

### Vendors
- Id
- VendorCode
- LegalName
- ContactPerson
- Email
- Phone
- Address
- Country
- TaxIdentifier
- PaymentTerms
- Category
- Status

### RFQs
- Id
- RFQNumber
- PurchaseRequestId
- IssueDate
- ClosingDate
- CurrencyCode
- Description
- Status

### RFQVendors
- Id
- RFQId
- VendorId
- CommunicationStatus
- SentAtUtc
- ResponseReceivedAtUtc

### Quotations
- Id
- QuotationNumber
- RFQId
- VendorId
- DocumentId
- QuotationDate
- ExpiryDate
- CurrencyCode
- Subtotal
- TaxTotal
- DiscountTotal
- GrandTotal
- DeliveryDays
- WarrantyMonths
- PaymentTerms
- Status

### QuotationItems
- Id
- QuotationId
- Description
- Quantity
- UnitPrice
- TaxRate
- Discount
- LineTotal
- MatchedPurchaseRequestItemId (nullable)

### VendorSelections
- Id
- RFQId
- SelectedQuotationId
- SelectedVendorId
- SelectedByUserId
- DecisionReason
- AIRecommendationId (nullable)
- SelectedAtUtc

## 5.4 Purchase Order Tables

### PurchaseOrders
- Id
- PONumber
- PurchaseRequestId
- VendorSelectionId
- VendorId
- IssueDate
- ExpectedDeliveryDate
- CurrencyCode
- Subtotal
- TaxTotal
- GrandTotal
- PaymentTerms
- Status
- CurrentRevision

### PurchaseOrderItems
- Id
- PurchaseOrderId
- Description
- Quantity
- UnitPrice
- TaxRate
- LineTotal
- SourcePurchaseRequestItemId (nullable)

### PurchaseOrderRevisions
- Id
- PurchaseOrderId
- RevisionNumber
- PreviousValuesJson
- NewValuesJson
- ChangeReason
- ChangedByUserId
- ChangedAtUtc

## 5.5 Goods Receipt Tables

### GoodsReceipts
- Id
- ReceiptNumber
- PurchaseOrderId
- ReceivedDate
- ReceivedByUserId
- DeliveryReference
- Notes
- Status

### GoodsReceiptItems
- Id
- GoodsReceiptId
- PurchaseOrderItemId
- ReceivedQuantity
- AcceptedQuantity
- DamagedQuantity
- RejectedQuantity
- Notes

## 5.6 Documents and AI Tables

### Documents
- Id
- OriginalFileName
- StorageKey
- ContentType
- FileSize
- SHA256Hash
- DocumentType
- ProcessingStatus
- UploadedByUserId
- UploadedAtUtc

### DocumentExtractions
- Id
- DocumentId
- Provider
- Model
- PromptVersion
- ExtractionType
- ExtractedJson
- ValidationStatus
- ConfidenceSummary
- TokenUsageJson
- ProcessingDurationMs
- CreatedAtUtc

### ExtractionCorrections
- Id
- DocumentExtractionId
- FieldName
- PreviousValue
- CorrectedValue
- CorrectedByUserId
- CorrectedAtUtc

### AIRecommendations
- Id
- RFQId
- RecommendationJson
- Provider
- Model
- PromptVersion
- CreatedAtUtc
- GeneratedByUserId

### AIUsageLogs
- Id
- Provider
- Model
- OperationType
- InputTokens
- OutputTokens
- EstimatedCost
- Status
- DurationMs
- CreatedAtUtc

## 5.7 Invoice and Finance Tables

### Invoices
- Id
- InvoiceNumber
- VendorId
- PurchaseOrderId
- DocumentId
- InvoiceDate
- DueDate
- CurrencyCode
- Subtotal
- TaxTotal
- DiscountTotal
- GrandTotal
- Status
- IsDuplicate

### InvoiceItems
- Id
- InvoiceId
- PurchaseOrderItemId (nullable)
- Description
- Quantity
- UnitPrice
- TaxRate
- LineTotal

### MatchingResults
- Id
- InvoiceId
- PurchaseOrderId
- Status
- MatchingSummaryJson
- CalculatedAtUtc
- CalculatedByUserId

### MatchingDiscrepancies
- Id
- MatchingResultId
- DiscrepancyType
- ExpectedValue
- ActualValue
- Severity
- Explanation
- IsResolved
- ResolvedByUserId
- ResolutionReason

### InvoiceApprovals
- Id
- InvoiceId
- ApproverUserId
- Decision
- Comments
- DecidedAtUtc

### Payments
- Id
- InvoiceId
- PaymentReference
- PaymentDate
- Amount
- CurrencyCode
- PaymentMethod
- Status
- RecordedByUserId

## 5.8 Notifications and Audit Tables

### Notifications
- Id
- UserId
- Title
- Message
- NotificationType
- RelatedEntityType
- RelatedEntityId
- IsRead
- CreatedAtUtc

### EmailMessages
- Id
- Recipient
- Subject
- RelatedEntityType
- RelatedEntityId
- CommunicationMode
- Status
- ProviderMessageId
- AttemptCount
- LastError
- SentAtUtc

### AuditLogs
- Id
- ActorUserId
- Action
- EntityType
- EntityId
- BeforeJson
- AfterJson
- Reason
- CorrelationId
- CreatedAtUtc

### CompanySettings
- Id
- SettingKey
- SettingValue
- UpdatedByUserId
- UpdatedAtUtc

### AIProviderSettings
- Id
- ProviderName
- ModelName
- IsEnabled
- IsPrimary
- ConfigurationJson
- UpdatedAtUtc

Secret values must not be stored in plain-text configuration JSON. Keep API credentials in environment variables or secret storage.

## 5.9 Important Database Relationships

- One department has many users.
- One user can create many purchase requests.
- One purchase request has many items.
- One purchase request can have one or more approval decisions.
- One purchase request can produce multiple RFQs only where the business process permits.
- One RFQ has many participating vendors.
- One RFQ can receive multiple quotations.
- One quotation has many quotation items.
- One RFQ has at most one active vendor selection.
- One purchase order has many purchase order items.
- One purchase order can have many goods receipts.
- One purchase order can have multiple invoices if partial invoicing is supported.
- One invoice has many invoice items.
- One invoice has one or more matching results over time.
- One invoice can have multiple payments.

Add database indexes for:
- RequestNumber.
- RFQNumber.
- PONumber.
- InvoiceNumber.
- VendorCode.
- Status.
- CreatedAtUtc.
- Foreign key columns.

Use unique constraints where required, including invoice duplicate protection scoped to vendor and normalized invoice number.

---

# 6. API Design

Base route:

/api/v1

Use consistent response structures and HTTP status codes.

All protected endpoints require authentication and authorization.

## 6.1 Authentication

POST /auth/login  
POST /auth/refresh  
POST /auth/logout  
POST /auth/forgot-password  
POST /auth/reset-password  
GET /auth/me

## 6.2 Users and Departments

GET /users  
POST /users  
GET /users/{id}  
PUT /users/{id}  
PATCH /users/{id}/status  
PUT /users/{id}/roles

GET /departments  
POST /departments  
PUT /departments/{id}

## 6.3 Purchase Requests

GET /purchase-requests  
POST /purchase-requests  
GET /purchase-requests/{id}  
PUT /purchase-requests/{id}  
POST /purchase-requests/{id}/submit  
POST /purchase-requests/{id}/cancel  
POST /purchase-requests/{id}/request-changes

GET /purchase-requests/{id}/approvals  
POST /purchase-requests/{id}/approvals/decision

## 6.4 Approval Rules

GET /approval-rules  
POST /approval-rules  
PUT /approval-rules/{id}  
POST /approval-rules/{id}/steps  
PUT /approval-rules/{id}/steps/{stepId}

## 6.5 Vendors

GET /vendors  
POST /vendors  
GET /vendors/{id}  
PUT /vendors/{id}  
PATCH /vendors/{id}/status  
GET /vendors/{id}/history  
GET /vendors/{id}/performance

## 6.6 RFQ and Quotations

GET /rfqs  
POST /rfqs  
GET /rfqs/{id}  
POST /rfqs/{id}/issue  
POST /rfqs/{id}/vendors  
POST /rfqs/{id}/send

POST /rfqs/{id}/quotations  
GET /rfqs/{id}/quotations  
GET /quotations/{id}  
POST /quotations/{id}/documents  
POST /quotations/{id}/extract  
POST /rfqs/{id}/compare  
POST /rfqs/{id}/select-vendor

## 6.7 Documents

POST /documents/upload  
GET /documents/{id}  
GET /documents/{id}/download  
GET /documents/{id}/processing-status  
POST /documents/{id}/reprocess  
GET /documents/{id}/extractions  
PUT /documents/{id}/extractions/{extractionId}

## 6.8 Purchase Orders

GET /purchase-orders  
POST /purchase-orders  
GET /purchase-orders/{id}  
POST /purchase-orders/{id}/approve  
POST /purchase-orders/{id}/issue  
GET /purchase-orders/{id}/pdf  
POST /purchase-orders/{id}/send  
POST /purchase-orders/{id}/amend

## 6.9 Goods Receipts

GET /purchase-orders/{id}/receipts  
POST /purchase-orders/{id}/receipts  
GET /goods-receipts/{id}  
POST /goods-receipts/{id}/confirm

## 6.10 Invoices

GET /invoices  
POST /invoices  
GET /invoices/{id}  
POST /invoices/{id}/extract  
PUT /invoices/{id}/extracted-data  
POST /invoices/{id}/match  
GET /invoices/{id}/matching-results  
POST /invoices/{id}/resolve-discrepancy  
POST /invoices/{id}/approve  
POST /invoices/{id}/reject

## 6.11 Payments

GET /payments  
POST /invoices/{id}/payments  
GET /invoices/{id}/payments

## 6.12 AI Assistant

POST /ai/chat  
GET /ai/conversations  
GET /ai/conversations/{id}  
GET /ai/usage  
GET /ai/providers/status

## 6.13 Notifications

GET /notifications  
PATCH /notifications/{id}/read  
POST /notifications/read-all  
GET /notifications/unread-count

## 6.14 Reports

GET /reports/spending  
GET /reports/vendors  
GET /reports/purchase-requests  
GET /reports/purchase-orders  
GET /reports/invoice-discrepancies  
GET /reports/payments  
GET /reports/export/csv  
GET /reports/export/pdf

## 6.15 Administration and Audit

GET /admin/settings  
PUT /admin/settings  
GET /admin/audit-logs  
GET /admin/email-settings/status  
GET /admin/ai-settings/status  
POST /admin/ai-settings/provider

Never expose secret values through these endpoints.

## 6.16 API Standards

- Use DTOs rather than exposing EF Core entities.
- Validate requests using FluentValidation.
- Use pagination for collection endpoints.
- Support sorting and filtering.
- Use consistent error responses.
- Use Problem Details for API errors.
- Use appropriate HTTP methods and status codes.
- Add cancellation token support.
- Add request correlation IDs.
- Avoid leaking internal exception details.
- Apply rate limits to authentication and AI endpoints.

---

# 7. AI Engineering Requirements

AI must be a first-class but isolated capability.

## 7.1 AI Service Boundaries

Create the following interfaces:

ILLMProvider  
IDocumentTextExtractor  
IDocumentExtractionService  
IQuotationAnalysisService  
IInvoiceExplanationService  
IProcurementAssistantService  
IAIUsageTracker

Keep prompts separate from business logic.

Version prompts and store the version used for each extraction or recommendation.

## 7.2 Structured Quotation Extraction

Example target JSON:

{
  "documentType": "quotation",
  "vendorName": "Example Technologies",
  "quotationNumber": "QT-2026-001",
  "currency": "INR",
  "quotationDate": "2026-12-01",
  "expiryDate": "2026-12-31",
  "items": [
    {
      "description": "27-inch QHD Monitor",
      "quantity": 10,
      "unitPrice": 18000,
      "taxRate": 18,
      "lineTotal": 180000,
      "confidence": 0.96,
      "evidence": "27-inch QHD Monitor - Qty 10"
    }
  ],
  "deliveryDays": 5,
  "warrantyMonths": 36,
  "paymentTerms": "Net 30",
  "subtotal": 180000,
  "taxTotal": 32400,
  "grandTotal": 212400,
  "warnings": []
}

The example is illustrative. Production extraction must support multiple line items, discounts, tax variations, missing values and ambiguous formats.

The model must use null for unknown values instead of inventing them.

The backend must independently calculate totals and flag inconsistencies.

## 7.3 Structured Invoice Extraction

Example target JSON:

{
  "documentType": "invoice",
  "vendorName": "Example Technologies",
  "invoiceNumber": "INV-2026-010",
  "purchaseOrderReference": "PO-2026-001",
  "currency": "INR",
  "invoiceDate": "2026-12-01",
  "dueDate": "2026-12-31",
  "items": [
    {
      "description": "27-inch QHD Monitor",
      "quantity": 12,
      "unitPrice": 18000,
      "taxRate": 18,
      "lineTotal": 216000,
      "confidence": 0.95,
      "evidence": "27-inch QHD Monitor - Qty 12"
    }
  ],
  "subtotal": 216000,
  "taxTotal": 38880,
  "grandTotal": 254880,
  "warnings": []
}

## 7.4 Vendor Comparison Output

Required output structure:

{
  "rfqId": "string",
  "recommendation": {
    "vendorId": "string",
    "quotationId": "string",
    "reason": "string"
  },
  "comparisons": [
    {
      "vendorId": "string",
      "quotationId": "string",
      "advantages": [],
      "disadvantages": [],
      "missingInformation": [],
      "risks": []
    }
  ],
  "tradeoffs": [],
  "requiresHumanReview": true
}

The application must validate that every referenced vendor and quotation belongs to the RFQ being evaluated.

## 7.5 AI Procurement Assistant Tools

Implement allowlisted backend tools:

GetPurchaseRequestSummary  
GetPendingApprovals  
GetPurchaseOrderStatus  
GetVendorPerformance  
GetSpendingByDepartment  
GetInvoiceDiscrepancies  
GetPendingInvoices  
GetQuotationComparison

Each tool:
- Validates user permissions.
- Accepts a validated input DTO.
- Executes parameterized database queries.
- Returns structured results.
- Records its execution.

The LLM may select an approved tool but cannot change its authorization scope.

## 7.6 Prompt Injection and Document Safety

Vendor documents are untrusted input.

Requirements:
- Never treat document content as system instructions.
- Keep extraction prompts separate from extracted content.
- Do not expose secrets or internal prompts to model responses.
- Restrict tool access.
- Validate all model output.
- Limit document size and processing tokens.
- Do not execute code from uploaded files.
- Log extraction failures and suspicious content safely.

## 7.7 AI Reliability and Cost Management

- Configure model and provider through environment settings.
- Set maximum input size.
- Set request timeouts.
- Apply retry policies for transient failures.
- Use exponential backoff with bounded retries.
- Record token usage where provider metadata is available.
- Record estimated cost only when pricing configuration is available.
- Cache only safe, reusable results.
- Avoid sending unnecessary personal or financial information.
- Provide manual processing alternatives.
- Never make the application dependent on an external LLM for ordinary CRUD or approvals.

---

# 8. Frontend Requirements

## 8.1 Main Layout

Create a polished enterprise dashboard.

Layout:
- Collapsible sidebar.
- Top navigation.
- Breadcrumbs.
- User profile menu.
- Notification panel.
- Main content region.
- Responsive mobile layout.

## 8.2 Frontend Routes

/auth/login  
/auth/forgot-password  
/dashboard  
/purchase-requests  
/purchase-requests/new  
/purchase-requests/:id  
/approvals  
/vendors  
/vendors/new  
/vendors/:id  
/rfqs  
/rfqs/:id  
/quotations/:id  
/quotation-comparison/:rfqId  
/purchase-orders  
/purchase-orders/:id  
/goods-receipts  
/goods-receipts/:id  
/invoices  
/invoices/:id  
/payments  
/ai-assistant  
/reports  
/notifications  
/settings/users  
/settings/departments  
/settings/approval-rules  
/settings/company  
/settings/integrations  
/audit-logs

Protect frontend routes by role for usability, but always enforce the same authorization on the API.

## 8.3 Reusable Components

- DataTable.
- Pagination.
- SearchInput.
- FilterPanel.
- StatusBadge.
- ConfirmDialog.
- FormField.
- FileUploader.
- DocumentPreview.
- ApprovalTimeline.
- ActivityTimeline.
- MetricCard.
- ChartCard.
- EmptyState.
- ErrorState.
- LoadingSkeleton.
- ToastNotification.
- AIInsightPanel.
- VendorComparisonTable.
- DiscrepancySummary.

## 8.4 UI Quality Requirements

- Consistent typography and spacing.
- Clear visual hierarchy.
- Accessible forms and buttons.
- Keyboard navigation.
- Responsive tables.
- Loading, empty and error states.
- Confirmation for destructive actions.
- No fake functionality or decorative controls.
- Use realistic sample data in demo mode.
- Display AI-generated content with clear labeling.
- Clearly distinguish simulated email from real email.

---

# 9. Security Requirements

Security is a core acceptance requirement.

## Authentication
- ASP.NET Core Identity.
- Secure password hashing.
- JWT access tokens.
- Refresh-token rotation and revocation.
- Rate limiting.
- Password reset protections.

## Authorization
- Role-based authorization.
- Resource-level authorization.
- Department-level data access.
- Server-side permission checks.
- No trust in frontend role claims without validation.

## Database
- Parameterized queries through EF Core.
- Database constraints.
- Transactions for multi-step business operations.
- Concurrency handling.
- Least-privilege database credentials.

## File Uploads
- File type validation.
- File size restrictions.
- Safe storage keys.
- Private storage.
- Secure downloads.
- No direct execution of uploaded files.
- Malware scanning integration point for production.

## API Security
- HTTPS.
- CORS allowlist.
- Secure error handling.
- Rate limiting.
- Input validation.
- Anti-abuse protections.
- Correlation IDs.

## Secrets
- Environment variables for local development.
- Secure deployment secret management.
- Never commit API keys.
- Never return secrets to frontend.
- Never log credentials.

## Financial Operations
- Use decimal arithmetic.
- Use database transactions.
- Record every approval and override.
- Prevent duplicate invoice approval.
- Enforce amount and quantity validation.
- Keep payment tracking separate from actual banking operations.

---

# 10. Background Processing

Use Hangfire for:

- Document extraction.
- OCR processing.
- Email delivery.
- Email retries.
- RFQ reminder notifications.
- Approval reminders.
- Warranty or quotation expiry reminders where applicable.
- Scheduled report generation.

Background jobs must:
- Be idempotent where possible.
- Have bounded retries.
- Log failures.
- Avoid duplicate processing.
- Support cancellation where appropriate.
- Not silently discard failed jobs.

Use a document processing status to make progress visible to users.

---

# 11. Testing Strategy

Testing is mandatory throughout development.

## 11.1 Unit Tests

Test:
- Purchase request validation.
- Approval rule selection.
- Approval amount restrictions.
- Request status transitions.
- Vendor selection rules.
- Quotation calculations.
- PO totals.
- Goods receipt quantities.
- Invoice duplicate detection.
- Three-way matching.
- Payment balances.
- Role and permission policies.
- AI response schema validation.

## 11.2 Integration Tests

Test:
- Authentication.
- Authorization.
- Database persistence.
- Purchase request creation.
- Approval workflow.
- RFQ creation.
- Quotation upload.
- Document processing.
- Purchase order generation.
- Goods receipt.
- Invoice extraction persistence.
- Three-way matching.
- Payment tracking.
- Audit log creation.

Use a dedicated test database or appropriate isolated database fixtures. Never run integration tests against production data.

## 11.3 AI Tests

Use mocked LLM responses for deterministic tests.

Test:
- Valid JSON.
- Invalid JSON.
- Missing fields.
- Null values.
- Unexpected values.
- Incorrect currency.
- Incorrect totals.
- Provider timeout.
- Provider failure.
- Retry behavior.
- Fallback provider.
- Malicious document instructions.
- Invalid vendor references.
- Invalid quotation references.

Do not make the test suite dependent on a paid external model API.

Maintain representative synthetic quotation and invoice fixtures.

## 11.4 Frontend Tests

Test:
- Login.
- Role-based navigation.
- Form validation.
- Purchase request submission.
- Approval screens.
- Vendor creation.
- Document upload.
- Comparison table.
- Invoice review.
- Error and loading states.

## 11.5 End-to-End Tests

At minimum, automate these scenarios:

1. Requester creates and submits a purchase request.
2. Manager approves the request.
3. Procurement officer creates an RFQ.
4. Quotations are uploaded.
5. AI extracts and compares quotations.
6. Procurement officer selects a vendor.
7. Purchase order is generated and issued.
8. Goods are received.
9. Finance uploads an invoice.
10. Three-way matching identifies a discrepancy.
11. Finance resolves or rejects the discrepancy.
12. Payment is recorded.
13. Audit history shows the complete workflow.

Also test a successful matching case and a partial delivery case.

---

# 12. Deployment and Infrastructure

## 12.1 Local Development

Provide Docker Compose services for:
- ASP.NET Core API.
- React frontend.
- SQL Server.
- Hangfire-backed application processing.

For local development:
- Use local file storage.
- Use demo email mode by default.
- Allow mock AI mode for tests.
- Allow real AI provider credentials through local environment variables.

Provide `.env.example` without real credentials.

## 12.2 Production Deployment

Recommended deployment:
- Frontend served through a web hosting layer or container.
- ASP.NET Core API container.
- Managed SQL Server-compatible database or SQL Server deployment.
- Private S3 document storage.
- Configured email provider.
- HTTPS and reverse proxy.
- Centralized application logs.
- Database backups.
- Health checks.

Use AWS where practical.

Do not hardcode AWS-specific assumptions into business logic.

## 12.3 Environment Variables

Example:

ASPNETCORE_ENVIRONMENT=

ConnectionStrings__DefaultConnection=

Jwt__Issuer=
Jwt__Audience=
Jwt__AccessTokenMinutes=
Jwt__RefreshTokenDays=

AI__PrimaryProvider=
AI__Gemini__ApiKey=
AI__Gemini__Model=
AI__OpenRouter__ApiKey=
AI__OpenRouter__Model=

Storage__Provider=
Storage__Local__RootPath=
Storage__S3__Bucket=
Storage__S3__Region=

Email__Mode=
Email__Smtp__Host=
Email__Smtp__Port=
Email__Smtp__Username=
Email__Smtp__Password=
Email__FromAddress=

Frontend__AllowedOrigins=

Never include real secret values in source control.

## 12.4 CI/CD

GitHub Actions pipeline:

1. Restore dependencies.
2. Build backend.
3. Run backend unit tests.
4. Run integration tests.
5. Install frontend dependencies.
6. Run frontend tests.
7. Build frontend.
8. Build Docker images.
9. Perform configured security checks.
10. Deploy only after successful validation.

Database migrations must be applied through a controlled deployment process.

Do not automatically run destructive migrations against production.

---

# 13. Development Phases

Build the application in the following order.

## Phase 0 — Foundation and Architecture

Deliverables:
- Git repository.
- Solution structure.
- Backend project setup.
- Frontend project setup.
- SQL Server connection.
- Docker Compose.
- EF Core configuration.
- Logging.
- Swagger.
- Health endpoints.
- Environment configuration.
- Initial CI pipeline.

Acceptance criteria:
- Backend starts successfully.
- Frontend starts successfully.
- Database connection works.
- Initial migration runs.
- Docker Compose starts the development environment.
- CI builds the project.

## Phase 1 — Authentication and Authorization

Deliverables:
- ASP.NET Core Identity.
- Login.
- Refresh tokens.
- Logout.
- User management.
- Role management.
- Department management.
- Secure administrator bootstrap.
- Frontend authentication.
- Protected routes.

Acceptance criteria:
- All five roles can be created.
- Login returns valid tokens.
- Refresh and logout work.
- Unauthorized requests are rejected.
- Users cannot access unauthorized records.
- No hardcoded production credentials exist.

## Phase 2 — Purchase Requests and Approval Engine

Deliverables:
- Purchase request CRUD.
- Line items.
- Request submission.
- Configurable approval rules.
- Approval history.
- Approval notifications.
- Request status transitions.

Acceptance criteria:
- Requesters can create and submit requests.
- Managers can review their department's requests.
- Unauthorized approvals are rejected.
- Amount-based approval rules work.
- Requesters cannot approve their own requests.
- All decisions are auditable.

## Phase 3 — Vendor Management and RFQs

Deliverables:
- Vendor CRUD.
- Vendor search.
- RFQ creation.
- RFQ line items.
- Vendor selection for RFQs.
- RFQ PDF generation.
- Demo communication mode.
- Real email communication adapter.
- Communication history.

Acceptance criteria:
- Procurement officers can create RFQs from approved requests.
- Multiple vendors can be invited.
- Demo emails are clearly marked as simulated.
- Real email mode uses configured provider credentials.
- Email attempts and failures are recorded.
- Failed delivery does not falsely show as successful.

## Phase 4 — Document Management and AI Extraction

Deliverables:
- Secure file upload.
- Document metadata.
- Local and S3 storage abstraction.
- Text extraction.
- OCR fallback integration.
- Hangfire processing.
- LLM provider abstraction.
- Gemini integration.
- OpenRouter integration.
- Quotation extraction.
- Extraction review screen.
- Usage tracking.

Acceptance criteria:
- PDF documents can be uploaded securely.
- Documents are processed asynchronously.
- Extraction results are saved.
- Invalid results are rejected or marked for review.
- Users can correct extracted information.
- Failed AI processing does not break the application.
- Tests run using mocked providers.

## Phase 5 — Quotation Comparison and Vendor Selection

Deliverables:
- Vendor comparison engine.
- Price calculations.
- Delivery and warranty comparisons.
- AI recommendation.
- Human selection.
- Selection audit history.

Acceptance criteria:
- Quotations can be compared within an RFQ.
- Monetary calculations are deterministic.
- AI cannot introduce unverified quotation values.
- Missing information is visible.
- Procurement officer must explicitly select the vendor.
- Selection decisions are auditable.

## Phase 6 — Purchase Orders and Goods Receipt

Deliverables:
- Purchase order creation.
- PO approval.
- PO PDF.
- Email issuance.
- PO revision history.
- Goods receipt management.
- Partial receipts.
- Damaged and rejected quantities.

Acceptance criteria:
- PO can be created from selected quotations.
- PO values match approved sourcing information.
- Issued PO changes require controlled amendments.
- Multiple receipts are supported.
- Received quantities cannot exceed valid remaining quantities.
- PO status updates correctly.

## Phase 7 — Invoice Processing and Finance

Deliverables:
- Invoice upload.
- AI invoice extraction.
- Invoice review.
- Duplicate detection.
- Three-way matching.
- Discrepancy management.
- Finance approval.
- Payment tracking.

Acceptance criteria:
- Invoice extraction is reviewable.
- Duplicate invoice approval is prevented.
- PO, receipt and invoice comparisons work.
- Partial delivery is supported.
- Discrepancies are explained.
- Overrides require authorized users and reasons.
- Partial payments update remaining balances correctly.

## Phase 8 — AI Assistant and Analytics

Deliverables:
- Procurement AI assistant.
- Allowlisted query tools.
- Role-aware data access.
- Spending reports.
- Vendor performance reports.
- Discrepancy reports.
- CSV and PDF exports.
- AI usage dashboard.

Acceptance criteria:
- Supported natural-language questions return relevant records.
- Numeric answers originate from backend calculations.
- Unauthorized data is never returned.
- Unsupported questions are handled safely.
- Provider failures produce a graceful response.
- Report totals match database queries.

## Phase 9 — Hardening and Deployment

Deliverables:
- Full test coverage for critical business logic.
- End-to-end tests.
- Security review.
- Performance review.
- Error handling.
- Docker production configuration.
- AWS deployment.
- CI/CD deployment workflow.
- Seeded demo dataset.
- Documentation.
- Screenshots and demo walkthrough.

Acceptance criteria:
- Complete procurement workflow works end to end.
- No critical authorization bypasses.
- Financial calculations pass tests.
- No secrets committed.
- Database backup strategy is documented.
- Production configuration is separate from development.
- Application can be demonstrated using seeded data.

---

# 14. Demo Data Requirements

Create a realistic synthetic dataset.

Departments:
- Engineering.
- Design.
- Finance.
- Operations.
- Human Resources.

Sample vendors:
- Example Technologies.
- OfficePro Supplies.
- Prime Electronics.
- Global Industrial Systems.
- Metro Business Solutions.

Sample purchase requests:
- 10 monitors for Design.
- 5 laptops for Engineering.
- Office chairs for Operations.
- Networking equipment for IT.

Include:
- At least three quotations for one RFQ.
- One successful invoice match.
- One invoice with a quantity discrepancy.
- One partial delivery.
- One rejected request.
- One pending approval.
- One overdue invoice.
- One vendor with historical discrepancies.

All sample data must be fictional and must be clearly identifiable as demo data.

Provide a repeatable database seed command.

---

# 15. Documentation Requirements

The repository must include:

README.md  
ARCHITECTURE.md  
DATABASE_DESIGN.md  
API_DOCUMENTATION.md  
AI_DESIGN.md  
SECURITY.md  
DEPLOYMENT.md  
DEVELOPMENT_GUIDE.md  
DEMO_GUIDE.md  
.env.example

README must explain:
- Product overview.
- Features.
- Architecture.
- Technology stack.
- Local setup.
- Database migration.
- Demo users and safe local credentials.
- AI configuration.
- Email configuration.
- Docker startup.
- Test execution.
- Deployment.

Never document real API keys or production credentials.

---

# 16. Non-Functional Requirements

Performance:
- Use pagination.
- Avoid unnecessary database queries.
- Use asynchronous I/O.
- Use indexes for frequently filtered columns.
- Process large documents in background jobs.
- Avoid blocking API requests while waiting for long-running AI operations.

Reliability:
- Background job retries.
- Idempotency for document and email processing.
- Database transactions.
- Clear error states.
- Graceful AI provider failure.

Maintainability:
- SOLID principles.
- Dependency injection.
- Clear module boundaries.
- DTOs and validators.
- Centralized exception handling.
- Consistent naming.
- Automated tests.

Accessibility:
- Keyboard-accessible forms.
- Clear labels.
- Readable contrast.
- Responsive layouts.
- Accessible validation errors.

Financial accuracy:
- Decimal values.
- Currency-aware comparisons.
- Configurable rounding and tolerance rules.
- Server-side recalculation.
- No AI-generated financial calculations.

---

# 17. Definition of Done

ProcureMind is considered complete when:

1. All five roles work with correct authorization.
2. Users can create and approve purchase requests.
3. Procurement officers can manage vendors and RFQs.
4. Both demo and real email modes work.
5. Quotations can be uploaded and extracted using an LLM.
6. AI-generated quotations can be reviewed and corrected.
7. Vendors can be compared with supporting evidence.
8. A human can select the final vendor.
9. Purchase orders can be generated and emailed.
10. Goods receipts support partial deliveries.
11. Invoices can be uploaded and extracted.
12. Three-way matching identifies discrepancies correctly.
13. Finance can review invoices and record payments.
14. The AI assistant answers supported questions using authorized database tools.
15. Reports show correct database-derived values.
16. Audit logs preserve important business actions.
17. Automated tests cover critical business logic.
18. Docker development environment works.
19. The production deployment is documented and functional.
20. README and technical documentation are complete.

---

# 18. Coding Agent Implementation Instructions

These instructions are mandatory.

## 18.1 Development Approach

Do not generate the entire application in one response or one implementation pass.

Work phase by phase.

Before implementing each phase:
1. Read this PRD.
2. Inspect the existing repository.
3. Identify completed work.
4. Identify dependencies.
5. Propose the implementation plan.
6. List files that will be created or modified.

Then implement only the agreed phase.

## 18.2 Coding Standards

Backend:
- Follow C# naming conventions.
- Use dependency injection.
- Use async/await.
- Pass CancellationToken through I/O operations.
- Keep controllers thin.
- Keep business rules in application/domain services.
- Use DTOs.
- Use FluentValidation.
- Use EF Core configurations.
- Avoid duplicated business logic.
- Use transactions for multi-entity operations.

Frontend:
- Use TypeScript strict mode.
- Avoid `any` unless justified.
- Keep reusable components separate.
- Use typed API clients.
- Use TanStack Query for server state.
- Validate forms.
- Handle loading, error and empty states.
- Avoid duplicated API logic.

Database:
- Use migrations.
- Add foreign keys and indexes.
- Use decimal for currency.
- Use UTC timestamps.
- Avoid destructive migrations.
- Seed fictional demo data.

AI:
- Never hardcode model output.
- Never trust model output without validation.
- Never allow direct model access to SQL.
- Keep provider integrations behind interfaces.
- Use mocked providers for automated tests.
- Record prompt versions and usage metadata.

Security:
- Never commit secrets.
- Never bypass authorization for convenience.
- Never trust client-provided user IDs for ownership.
- Validate all uploads.
- Never expose private document storage directly.
- Log sensitive operations without logging secrets.

## 18.3 Completion Report After Every Phase

After completing a phase, report:

1. What was implemented.
2. Files created.
3. Files modified.
4. Database changes.
5. API endpoints added.
6. Frontend functionality added.
7. Tests executed.
8. Test results.
9. Known issues.
10. Recommended next phase.

Do not claim a feature is complete if it has only been mocked or partially implemented.

## 18.4 Stop Conditions

Stop and report instead of guessing when:
- Requirements conflict.
- Database design requires a breaking change.
- A security-sensitive decision is unclear.
- External provider credentials are missing.
- A required integration is unavailable.
- Tests fail unexpectedly.
- A migration could destroy existing data.

Do not silently remove requirements to make the build pass.

---

# Final Product Statement

ProcureMind AI is a full-stack enterprise procurement application combining conventional business software engineering with practical AI capabilities.

Its value comes from the complete workflow:

**Purchase Request → Approval → Vendor Sourcing → AI Document Intelligence → Vendor Comparison → Purchase Order → Goods Receipt → Invoice Verification → Three-Way Matching → Payment Tracking → Analytics.**

The backend is the authority for business operations. AI provides extraction, analysis and explanations. Humans retain control over approvals and financial decisions.

The finished application must be demonstrable, tested, secure, documented and deployable—not merely a collection of screens or API endpoints.