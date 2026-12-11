# ProcureMind AI — Deployment, Security and Operations

This is the Phase 9 operations guide: how production configuration differs from
development, how to build and run the containers, how to back up the database, and
what remains before an AWS rollout.

## 1. Configuration model

| Environment | Config source |
| --- | --- |
| Development | `.env` (git-ignored), `appsettings.Development.json`, Vite proxy |
| Tests | in-memory configuration in the integration fixture |
| Production | environment variables only; `appsettings.Production.json` holds non-secret defaults |

`appsettings.json` intentionally has **no connection string and no signing key**. The API
refuses to start outside Development when `Jwt__SigningKey` is missing or still equal to
the development key. The development values live only in `appsettings.Development.json`
and `.env`; neither is used in a published image.

### Required production variables

| Variable | Purpose |
| --- | --- |
| `ConnectionStrings__DefaultConnection` | SQL Server connection string |
| `Jwt__SigningKey` | unique signing key, 32+ characters |
| `Jwt__Issuer`, `Jwt__Audience` | token issuer/audience (defaults `ProcureMind`) |
| `AdminBootstrap__Email`, `AdminBootstrap__Password` | first administrator, used only when it does not exist |
| `Frontend__AllowedOrigins__0..n` | optional; omit for same-origin nginx deployment |
| `AI__PrimaryProvider` | `Groq` (default), `OpenRouter` or `Gemini` |
| `AI__Groq__ApiKey`, `AI__OpenRouter__ApiKey`, `AI__Gemini__ApiKey` | extraction providers; at least one enables AI |
| `Email__Mode`, `Email__Smtp__*`, `Email__FromAddress` | `Demo` or real SMTP |
| `Storage__Provider` | `Local` or `S3` (MinIO is S3-compatible) |
| `Storage__S3__Endpoint`, `__Region`, `__Bucket` | object storage endpoint (for MinIO `http://minio:9000`), region and bucket |
| `Storage__S3__AccessKeyId`, `__SecretAccessKey` | object storage credentials; compose reads them from `S3_ACCESS_KEY_ID` / `S3_SECRET_ACCESS_KEY` |
| `Storage__S3__ForcePathStyle` | `true` for MinIO |
| `DemoData__Enabled`, `DemoData__Password` | opt-in demo dataset and its demo-account password |

Never commit these values, put them in image build args, or bake them into the frontend.
Store them in the platform's secret manager (AWS Secrets Manager, GitHub Environments,
or the orchestrator's secret store) and inject them at runtime.

## 2. Local production-like run

```bash
MSSQL_SA_PASSWORD='<strong password>' \
JWT_SIGNING_KEY='<32+ character secret>' \
ADMIN_EMAIL='admin@example.com' \
ADMIN_PASSWORD='<strong password>' \
S3_ACCESS_KEY_ID='<minio or aws key>' \
S3_SECRET_ACCESS_KEY='<minio or aws secret>' \
S3_BUCKET='procuremind' \
WEB_PORT=8080 \
docker compose -f docker-compose.prod.yml up --build -d
```

The `web` container serves the SPA and proxies `/api`, `/health` and `/swagger` to the
`api` service, so the browser only talks to one origin. The API container runs as the
non-root `app` user on port 8080 and writes documents to the MinIO volume. MinIO's ports are
bound to loopback; only the web port is exposed.

### Smoke checks

Run the repeatable script against the deployed stack:

```bash
ADMIN_PASSWORD='<admin password>' \
BASE_URL=http://127.0.0.1:8090 \
./scripts/smoke-prod.sh
```

It checks `/health`, admin sign-in, the spending report totals (and that the row
values sum to them) and a purchase-order PDF download, exiting non-zero on the first
failure. Defaults match the demo dataset; override `EXPECT_ORDERED`, `EXPECT_BILLED`,
`EXPECT_PAID`, `EXPECT_OUTSTANDING` for other data. See `scripts/README.md`.

Then check manually:

1. Sign in through the UI; the dashboard loads without console errors.
2. Upload an invoice and confirm its document downloads through MinIO.
3. Restart the `api` container; documents and data survive (volumes, not image layer).

Put TLS in front of the web container (ALB, nginx ingress, or a reverse proxy). The API
redirects to HTTPS outside Development; terminate TLS at the edge and forward
`X-Forwarded-Proto`.

## 3. Database migrations and backups

Migrations run automatically at API startup through `IdentityDataSeeder` (`MigrateAsync`).
Keep that behaviour for single-instance deployments; for multi-instance rollouts, run the
API once as a migration job and then start the replicas.

Backup strategy (SQL Server):

1. **Full backup nightly** to a mounted volume or object storage:
   ```bash
   docker exec procuremind-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C \
     -Q "BACKUP DATABASE ProcureMind TO DISK = N'/var/opt/mssql/backup/ProcureMind-full.bak' WITH INIT, COMPRESSION"
   ```
2. **Transaction-log backups** every 15 minutes if point-in-time recovery is required
   (database must use the full recovery model).
3. **Retention**: 7 daily full backups, 4 weekly, 3 monthly; copy off the database host.
4. **Restore drill** quarterly into a scratch instance:
   ```sql
   RESTORE DATABASE ProcureMind_Restore FROM DISK = N'/var/opt/mssql/backup/ProcureMind-full.bak'
     WITH MOVE 'ProcureMind' TO '/var/opt/mssql/data/ProcureMind_Restore.mdf',
          MOVE 'ProcureMind_log' TO '/var/opt/mssql/data/ProcureMind_Restore_log.ldf',
          REPLACE;
   ```
5. Document the storage location, the encryption key owner, and the last successful
   restore date. Never store backups inside the API container.

## 4. AWS deployment outline

The application is container-ready but AWS provisioning is not automated in this repo.

- **Database**: RDS for SQL Server (Multi-AZ); security group reachable only from ECS.
- **API**: ECS Fargate service using the `backend` image; secrets from Secrets Manager;
  target group health check `/health`.
- **Web**: ECS Fargate service using the `frontend` image behind an ALB; ALB routes
  `/api/*`, `/health` and `/swagger/*` to the API target group and everything else to web.
- **Documents**: the `S3FileStorage` adapter speaks the S3 API. Point it at AWS S3
  (IAM credentials, region, optional custom endpoint) or at a self-hosted MinIO server
  (`ForcePathStyle=true`, plain HTTP inside the VPC). No code change is needed to switch.
- **MinIO on EC2/ECS**: run `server /data` with a persistent EBS/EFS volume, expose port
  9000 only inside the VPC and keep the console (9001) private. The compose file uses the
  `docker.io/pgsty/silo` MinIO-compatible image; swap it for `minio/minio` if preferred —
  the API configuration does not change.
- **Logs**: CloudWatch Logs from the container stdout; enable correlation IDs (already
  emitted) when searching.
- **Deployment**: build and push images in CI, then update the ECS services. The CI
  pipeline currently builds and tests code and both Docker images; the deploy job needs
  account-specific role ARNs and is intentionally left out rather than hardcoding them.

## 5. Security checklist

- [x] Authorization is enforced in controllers and again in services; invoice/PO/quotation
      access is scoped by role, department and ownership.
- [x] Reports restricted to Admin, ProcurementOfficer, FinanceOfficer, DepartmentManager;
      AI usage is Admin-only.
- [x] Assistant answers run inside the caller's accessible purchase orders.
- [x] Login rate limited (20 attempts per minute per IP).
- [x] Global exception handler returns ProblemDetails with a correlation id; stack traces
      are not returned to clients.
- [x] CORS is an explicit allowlist; empty in production (same-origin proxy).
- [x] No secrets in `appsettings.json`, images, or the frontend; `.env` is git-ignored.
- [x] Production refuses to start with the development JWT key.
- [x] nginx sends `X-Content-Type-Options`, `X-Frame-Options` and `Referrer-Policy`.
- [ ] Rotate the bootstrap admin password after first sign-in and store it in the secret
      manager, not in compose files.

## 6. Known gaps before a full Phase 9 sign-off

- Object storage is MinIO/S3 only when `Storage__Provider=S3`; the default development
  configuration still writes to `.local-storage`.
- Demo dataset is opt-in (`DemoData__Enabled=true` plus `DemoData__Password`) and the
  compose file enables it with `SEED_DEMO_DATA=true`.
- Hangfire was replaced by the in-process extraction queues; workers run inside the API
  process, so scale the API with that in mind.
- No automated browser end-to-end suite; critical workflows are covered by the real-SQL
  integration tests (`backend/tests/ProcureMind.IntegrationTests`).
- AWS deployment workflow requires account-specific configuration (roles, cluster names,
  secret ARNs) that must not be invented here.
- Multi-instance deployments should move the startup migration into a separate job.
- The demo seeder creates demo accounts with the password from `DemoData__Password`;
  never enable it in a production tenant.
