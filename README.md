# ProcureMind AI

AI-assisted procurement and vendor intelligence platform. It follows one purchase from
request to payment: request, approval, RFQ, quotation, purchase order, goods receipt,
invoice, three-way match and payment. An AI assistant answers questions about the data
you are allowed to see.

**Stack:** ASP.NET Core (.NET 10) · React + TypeScript · SQL Server · Docker

![Spending reports](docs/images/reports.png)

| Procurement assistant | Purchase order PDF |
| --- | --- |
| ![Assistant](docs/images/assistant.png) | ![Purchase order](docs/images/purchase-order-pdf.png) |

## Live website

When the stack is deployed (see [Deploy](#deploy)), the app answers at one address:

```
https://procuremind-ai.duckdns.org
```

The landing page is public. The working app is behind `/login` and needs an account.
Use the administrator account you create in `.env.prod`, or the demo accounts below.
The [deploy guide](docs/DEPLOYMENT_EC2.md) has the full server steps.

## What it does

- **Purchase requests** with line items, draft → submit → approve, and an amount-based
  multi-step approval engine.
- **Vendors and RFQs** with invited suppliers, generated RFQ PDFs, demo or SMTP delivery
  and a full communication log.
- **Quotation documents** uploaded as PDF, TXT, Markdown or images. The API reads the
  text, falls back to Gemini OCR for scans, and returns structured data for review.
- **Vendor comparison** with deterministic ranking and an AI explanation that cannot
  change the numbers. A human selects the vendor and records the reason.
- **Purchase orders** with approval, issue, controlled amendments and PDF download.
- **Goods receipts** with partial deliveries and damaged or rejected quantities.
- **Invoices** with AI extraction, duplicate detection, three-way matching and recorded
  discrepancies.
- **Payments** with partial payments and the remaining balance.
- **Reports** for spending, vendor performance and discrepancies, with CSV and PDF
  export. **Assistant** answers questions through a fixed list of backend queries.
- **Audit log**, notifications, a demo email mode and role-based access for Admin,
  Requester, Department Manager, Procurement Officer and Finance Officer.

Every number comes from the database and from backend rules. AI only explains and
extracts; it never approves, selects or pays.

## Run it locally

### Requirements

- .NET 10 SDK — <https://dotnet.microsoft.com/download>
- Node.js 20 or newer — <https://nodejs.org>
- Docker Desktop — <https://www.docker.com/products/docker-desktop>
  (needed for SQL Server on every platform)
- 8 GB of RAM recommended

### Step 1 — Create the environment file

```bash
cp .env.example .env
```

Open `.env` and keep the defaults for a first run. Change two things if you want seeded
demo data and AI features:

```bash
DemoData__Enabled=true
DemoData__Password=Demo-Pass-2026
AI__Groq__ApiKey=<your key>        # optional, AI extraction and assistant
AI__Gemini__ApiKey=<your key>      # optional, used for scanned documents
```

Without an AI key the app still works: extraction and assistant answers report that no
provider is configured, and you can type the values by hand.

### Step 2 — Choose one way to start

**A. Everything in Docker (fastest).** SQL Server, the API and the built frontend start
together:

```bash
docker compose --profile full up -d --build
```

- App: <http://localhost:5173>
- API + Swagger: <http://localhost:5080/swagger>
- Health: <http://localhost:5080/health>

The first build downloads images and NuGet packages, so it takes several minutes. The API
applies the database migrations and creates the administrator on start.

**B. Development mode (hot reload).** Run SQL Server in Docker, then the API and the
frontend on your machine:

```bash
# terminal 1 — database
docker compose up -d sqlserver

# terminal 2 — API (reads .env automatically in Development)
cd backend
dotnet run --project src/ProcureMind.API --launch-profile http

# terminal 3 — frontend
cd frontend
npm install
npm run dev
```

- App: <http://localhost:5173>
- Swagger: <http://localhost:5080/swagger>

Stop the stack with `docker compose down`. Add `-v` only when you want to delete the
database volume and start from an empty database.

### Step 3 — Sign in

Sign in as the demo administrator:

```
demo.admin@procuremind.local
```

The password is the value of `DemoData__Password` (for example `Demo-Pass-2026`). The
demo account opens every screen, including **Users**, departments, approval rules, the
audit log and AI usage. The landing page **Enter the demo** button fills both fields for
you.

With `DemoData__Enabled=true` these accounts use the same `DemoData__Password`:

| Email | Role |
| --- | --- |
| `demo.requester@procuremind.local` | Requester |
| `demo.manager@procuremind.local` | Department Manager |
| `demo.procurement@procuremind.local` | Procurement Officer |
| `demo.finance@procuremind.local` | Finance Officer |
| `demo.admin@procuremind.local` | Admin |

### Step 4 — Use it

1. Sign in as the requester and open **Purchase requests** → **New request**. Add line
   items and submit.
2. Sign in as the manager and open **Approvals**. Approve the request.
3. Sign in as procurement. Open the approved request, create an **RFQ**, invite vendors,
   issue it and download the RFQ PDF. Upload a quotation, run **Extract**, correct the
   result and apply it.
4. Open **Vendor comparison**, read the ranking and the AI notes, then select a vendor
   with a reason.
5. Create the **Purchase order**, approve and issue it, then download its PDF.
6. Record a **Goods receipt** for part of the order.
7. Sign in as finance. Upload an **Invoice**, extract it, run the match, resolve any
   discrepancy and approve it. Record a **Payment**.
8. Open **Reports** for spending, vendor performance and discrepancies. Ask the
   **Assistant** a question such as "Which purchase orders are not fully received?".

`docs/DEMO_GUIDE.md` walks through the same flow with the seeded data and the expected
report totals.

## Repository layout

```
ProcureMind/
├── backend/
│   ├── ProcureMind.sln
│   ├── src/
│   │   ├── ProcureMind.API/
│   │   ├── ProcureMind.Application/
│   │   ├── ProcureMind.Domain/
│   │   ├── ProcureMind.Infrastructure/
│   │   └── Modules/
│   └── tests/
├── frontend/                # React + Vite + TypeScript
├── docs/
├── scripts/                 # smoke-prod.sh
├── docker-compose.yml       # local SQL Server and full local stack
├── docker-compose.prod.yml  # production stack with MinIO
├── .env.example
└── README.md
```

## Useful commands

```bash
# backend build, tests
dotnet build backend/ProcureMind.sln
dotnet test backend/ProcureMind.sln

# frontend build and lint
cd frontend && npm run build
cd frontend && npm run lint

# smoke test a running stack
ADMIN_PASSWORD='...' BASE_URL=http://localhost:5080 ./scripts/smoke-prod.sh
```

## Deploy

The app runs on one Linux virtual machine with Docker Compose, nginx and free TLS. Follow
**[docs/DEPLOYMENT_EC2.md](docs/DEPLOYMENT_EC2.md)** for AWS EC2 or an Azure virtual
machine. It covers the machine, the domain, `.env.prod`, HTTPS, the smoke test and
redeployment.

For production settings, backups and operations see
[docs/DEPLOYMENT.md](docs/DEPLOYMENT.md) and [docs/SECURITY.md](docs/SECURITY.md).

## Documentation

- [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) — layers, modules and request flow
- [docs/DATABASE_DESIGN.md](docs/DATABASE_DESIGN.md) — tables and relationships
- [docs/API_DOCUMENTATION.md](docs/API_DOCUMENTATION.md) — endpoints and payloads
- [docs/AI_DESIGN.md](docs/AI_DESIGN.md) — providers, prompts and safety rules
- [docs/DEVELOPMENT_GUIDE.md](docs/DEVELOPMENT_GUIDE.md) — local setup, migrations, tests
- [docs/DEMO_GUIDE.md](docs/DEMO_GUIDE.md) — demo accounts and walkthrough
- [docs/DEPLOYMENT_EC2.md](docs/DEPLOYMENT_EC2.md) — step-by-step deployment
- [docs/PERFORMANCE.md](docs/PERFORMANCE.md) — performance review
