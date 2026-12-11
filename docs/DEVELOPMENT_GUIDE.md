# ProcureMind AI — Development Guide

## 1. Prerequisites

- .NET SDK 10.0
- Node.js 22+ and npm
- Docker Desktop (SQL Server container)
- Git Bash, PowerShell or another shell; commands below use bash syntax
- Optional: an AI provider key (Groq, OpenRouter or Gemini) to exercise extraction and the
  assistant against a real model

## 2. Local setup

```bash
# 1. Configuration
cp .env.example .env
# Edit .env: connection string, JWT key, optional AI/email/storage keys.
# .env is git-ignored. Never commit real credentials.

# 2. SQL Server
docker compose up -d sqlserver

# 3. Database schema
cd backend
dotnet ef database update \
  --project src/ProcureMind.Infrastructure \
  --startup-project src/ProcureMind.API

# 4. API (http profile, from backend/)
dotnet run --project src/ProcureMind.API --launch-profile http

# 5. SPA (second terminal, from frontend/)
npm install
npm run dev
```

- API: http://localhost:5000 (Swagger at `/swagger` in Development)
- SPA: http://localhost:5173 (Vite proxies `/api` and `/health` to the API)
- Local admin: `admin@procuremind.local` / `ChangeMe_Admin!234` (development only)

The full stack can also run in Docker:

```bash
docker compose --profile full up --build
```

## 3. Repository layout

```
backend/
  src/ProcureMind.Domain/          entities, enums, domain rules
  src/ProcureMind.Application/     DTOs, validators, calculators, interfaces
  src/ProcureMind.Infrastructure/  EF Core, services, AI providers, storage, seeders
  src/ProcureMind.API/             controllers, middleware, Program.cs, Dockerfile
  tests/ProcureMind.UnitTests/     deterministic business-logic tests
  tests/ProcureMind.IntegrationTests/ API tests against real SQL Server
frontend/
  src/features/<module>/           page + API client per module
  src/types/                       shared DTO types
  src/lib/                         fetch wrapper, auth storage, formatting
  src/routes/                      router, protected/admin guards
docs/                              PRD, architecture, API, AI, deployment, security, demo
scripts/                           production smoke test
```

Backend flow: controller → application interface → infrastructure service → EF Core.
Controllers stay thin; business rules (approval routing, totals, matching, receipt
quantities) live in application/infrastructure services and are unit tested without HTTP.

## 4. Database migrations

```bash
cd backend
dotnet ef migrations add <Name> \
  --project src/ProcureMind.Infrastructure \
  --startup-project src/ProcureMind.API
dotnet ef database update \
  --project src/ProcureMind.Infrastructure \
  --startup-project src/ProcureMind.API
```

The API applies no migrations at startup; run `database update` as part of deployment.
The integration tests create and clean their own database.

## 5. Tests

```bash
# All backend tests (integration tests need the dev SQL container)
docker compose up -d sqlserver
cd backend
dotnet test ProcureMind.sln

# Focused runs
dotnet test tests/ProcureMind.UnitTests
dotnet test tests/ProcureMind.IntegrationTests

# Frontend typecheck and production build
cd frontend
npm run build
```

Unit tests cover calculators, approval routing/resolution, matching and extraction parsing
with fake providers. Integration tests exercise authentication, role enforcement,
purchase requests, quotations, purchase orders/receipts and invoices against SQL Server.
The production smoke test (`scripts/smoke-prod.sh`) checks a running compose stack.

## 6. Demo dataset

Set `DemoData__Enabled=true` and `DemoData__Password=<password>` before starting the API.
The seeder is idempotent and creates five vendors, six departments, six requests, four POs,
four receipts and four invoices. See `docs/DEMO_GUIDE.md` for the accounts, scenario map
and totals.

## 7. Configuration notes

- `Storage__Provider=Local` writes to `Storage__Local__RootPath`; `S3` uses
  `Storage__S3__*` (MinIO or AWS S3, path-style for MinIO).
- `Email__Mode=Demo` writes notifications to an outbox view; `Real` uses SMTP settings.
- `AI__PrimaryProvider` selects Groq, OpenRouter or Gemini. With no key, extraction falls
  back to deterministic parsing/manual review and the assistant reports that AI is not
  configured.
- Background extraction and comparison jobs run as in-process hosted services with a
  persisted queue, so they recover queued work after a restart.

## 8. Troubleshooting

| Symptom | Cause / fix |
| --- | --- |
| `Login failed for user 'sa'` in integration tests | SQL container not running or still starting: `docker compose up -d sqlserver`, wait ~20 s. |
| API build fails with a locked DLL | A running API process holds the output: stop it, then rebuild. |
| `dotnet ef` cannot find the project | Run from `backend/` and pass both `--project` and `--startup-project`. |
| SPA calls fail with CORS in dev | Use the Vite origin (5173); the proxy keeps calls same-origin. |
| Production API exits at startup | `Jwt__SigningKey` missing, short, or still the development key. |
| AI extraction stays pending | No provider key configured or provider unreachable; check API logs and the AI usage page. |
| Invoice document 404 | Object missing from storage or `Storage__S3__*` points at the wrong bucket/endpoint. |

## 9. Conventions

- Keep controllers thin and services transactional.
- Use decimal for all money; recalculate totals server-side.
- Add a FluentValidation validator for every request DTO.
- Record important mutations through `IAuditService`.
- Add migration + unit test coverage for business-rule changes.
- Never log or commit secrets, tokens or full document text.
