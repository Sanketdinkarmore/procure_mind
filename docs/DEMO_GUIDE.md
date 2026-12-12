# ProcureMind AI — Demo Guide

The demo dataset is opt-in and safe to reset. It contains only fictional organisations,
people, vendors and documents.

## 1. Enable the dataset

Set these variables before starting the API (compose uses the names on the right):

| API configuration | Compose variable | Value |
| --- | --- | --- |
| `DemoData__Enabled` | `SEED_DEMO_DATA` | `true` |
| `DemoData__Password` | `DEMO_DATA_PASSWORD` | a password for the five demo accounts |

The seeder runs at startup, creates the dataset once, and skips itself when any vendor code
starting with `DEMO-` already exists. Reset by removing the database volume
(`docker compose -p <project> down -v`) and starting again.

## 2. Accounts

All five demo accounts use `DemoData__Password`:

| Email | Role | Use it to |
| --- | --- | --- |
| `demo.requester@procuremind.local` | Requester | Create and follow own requests |
| `demo.manager@procuremind.local` | Department Manager | Approve the pending request |
| `demo.procurement@procuremind.local` | Procurement Officer | Vendors, RFQs, comparisons, POs, receipts |
| `demo.finance@procuremind.local` | Finance Officer | Invoices, matching, payments |
| `demo.admin@procuremind.local` | Admin | Users, departments, approval rules, audit log, AI usage |

The administrator comes from `AdminBootstrap__Email` / `AdminBootstrap__Password`; the
development default is `admin@procuremind.local` / `ChangeMe_Admin!234`.

### Demo sign-in prefill

The landing page **Enter the demo** button opens `/login?demo=1` and fills the email and
the password. The password is a build-time value, so it is inside the browser bundle:

- Docker: `docker compose` passes `DEMO_DATA_PASSWORD` to the web build as
  `VITE_DEMO_PASSWORD` (`docker-compose.prod.yml`, `frontend/Dockerfile`).
- Local dev: put `VITE_DEMO_PASSWORD=<demo password>` in `frontend/.env.local`.

With an empty value only the email is filled, and no password is shipped.

## 3. What the dataset contains

- **Departments:** Engineering, Design, Finance, Operations, Human Resources, IT.
- **Vendors:** Example Technologies, OfficePro Supplies, Prime Electronics, Global
  Industrial Systems, Metro Business Solutions (codes `DEMO-*`).
- **Purchase requests:** laptops (Engineering), monitors (Design), chairs (Operations),
  network switches (IT), a rejected HR request and a pending Design workstation request.
- **Sourcing:** four closed RFQs; the laptop RFQ has three quotations and an explicit
  selection; the chair RFQ has two.
- **Purchase orders:** four issued orders with revisions/communications available.
- **Goods receipts:** four receipts, including a partial delivery of 2 of 4 monitors.
- **Invoices:**
  - `INV-2026-1001` — matched and fully paid (₹13,924).
  - `INV-2026-1002` — quantity discrepancy: 2 monitors accepted, 4 billed (₹9,440).
  - `INV-2026-1003` — quantity discrepancy: 10 chairs billed against 12 ordered
    (₹29,500).
  - `INV-2026-1004` — approved for payment, past due and unpaid (₹17,700).
- **Audit entries:** approvals, rejection, PO issue, invoice match and payment.

### Expected totals

| Measure | Value (INR) |
| --- | --- |
| Ordered (issued POs) | 76,464.00 |
| Billed (non-rejected invoices) | 70,564.00 |
| Paid | 13,924.00 |
| Outstanding | 56,640.00 |

`scripts/smoke-prod.sh` asserts these values by default. If you change the dataset, update
`EXPECT_ORDERED`, `EXPECT_BILLED`, `EXPECT_PAID` and `EXPECT_OUTSTANDING`.

## 4. Suggested walkthrough

1. **Requester:** open Purchase requests — see approved, rejected and pending states;
   open the rejected request for its decision history.
2. **Manager:** open Approvals — the Design workstation request is waiting; approve or
   reject it and watch the request leave the queue.
3. **Procurement:** open the laptop RFQ → Vendor comparison — three quotations, a
   deterministic ranking and the AI recommendation panel. Select a vendor if you want to
   exercise the selection flow.
4. **Procurement:** open PO-2026-1002 — 2 of 4 monitors received, status partially
   received; open Goods receipts for the full register.
5. **Finance:** open Invoices — one paid, two discrepancy invoices and one overdue invoice.
   Open `INV-2026-1003` to see the quantity discrepancy and matching evidence.
6. **Finance:** open Payments — the single payment reference and amount; record another
   payment on an approved invoice to add a row.
7. **Any role:** open Reports — spending by month/vendor, vendor performance (Prime and
   OfficePro show discrepancies) and the discrepancy report; export CSV/PDF.
8. **Any role:** ask the assistant “What is our total procurement spending?” and “Which
   purchase orders are not fully received?”. Answers use backend tools and role scope.
9. **Admin:** open Audit logs — filter by `Invoice` to see matching and payment entries.

## 5. Notes

- Email is in demo mode unless SMTP is configured; notifications show the simulated
  outbox and are labelled as demo.
- Invoices and receipts are seeded with generated PDFs stored in the configured file
  storage (local disk or MinIO).
- The dataset is illustrative, not a benchmark; totals are stable but dates are relative to
  the day it is seeded.
