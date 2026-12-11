# ProcureMind AI — Performance Review

This review covers the read paths used by the UI, the report queries, pagination, database
indexes and the background AI work. It records what was measured for version 1 and what to
change when data grows. It is not a load test.

## 1. Method

- Stack: production compose (`API` + `nginx` + SQL Server + MinIO) on the reviewer's
  Windows machine, demo dataset seeded (6 requests, 4 POs, 4 receipts, 4 invoices, 5
  vendors).
- Tool: 30 sequential `curl` requests per endpoint after one warm-up request, timing the
  full HTTP response (`time_total`), authenticated as admin. No concurrency, no external
  load generator, no profiling of SQL Server.
- Percentiles are computed from those 30 samples; they show local responsiveness at demo
  scale, not production capacity.

## 2. Measured latency (local compose)

| Endpoint | Median | p95 |
| --- | --- | --- |
| `GET /api/v1/reports/spending` | 40 ms | 103 ms |
| `GET /api/v1/purchase-orders` | 45 ms | 102 ms |
| `GET /api/v1/invoices` | 47 ms | 107 ms |
| `GET /api/v1/goods-receipts` | 37 ms | 64 ms |
| `GET /api/v1/audit-logs` | 48 ms | 78 ms |

`GET /health` answered in tens of milliseconds. The first request after a container start
was slower (cold EF Core model, JIT, TLS setup); subsequent requests were stable. PDF
generation and AI calls are not included because they are asynchronous user actions, not
list reads.

## 3. Query and index review

- All list endpoints paginate (`page`/`pageSize`, capped at 100) and return a total count.
- Frequently filtered columns are indexed: request number/status/requester/department,
  RFQ status/closing date, vendor code/name/status/category, quotation and selection keys,
  PO vendor/status, receipt PO/item, invoice vendor/PO/status/due date, payment invoice/date,
  notification user/read state, audit timestamp/entity.
- Lists project to summary DTOs and batch-load related names (vendors, users, PO numbers)
  with dictionary lookups instead of per-row queries.
- Spending reports load the filtered POs and their invoices once, group in memory, and
  reconcile outstanding against non-rejected invoices. At demo scale this is a single
  round trip per table; it is the first query to revisit at large volumes.
- Vendor performance and discrepancy reports load matching results and discrepancies with
  `Include`, so a vendor's history is computed without N+1 queries.
- Invoice and quotation document downloads stream through storage; list responses never
  include file bytes.
- The new payment and receipt registers use the same pattern: filtered/paged query plus
  batched lookups for names and numbers.

## 4. Background work

- Quotation extraction, invoice extraction and AI comparison run on hosted services with a
  persisted queue. They are processed outside the request that queues them, so a slow
  provider does not block the API request.
- Processing is in-process and single-node. If the API restarts, queued items are recovered
  from the database; horizontal scaling would need a distributed queue or a worker role.
- AI calls have provider timeouts and fallbacks. Provider failure marks the item for review
  rather than retrying indefinitely.

## 5. Capacity notes

- The SPA is a single Vite bundle (~627 KB JS, ~160 KB gzipped at the time of review).
  Code-splitting per feature is the easiest first win if startup time matters on slow
  networks.
- PDF generation runs synchronously inside the request that asks for it. That is fine for
  occasional documents; batch generation would belong in a background job.
- SQL Server and MinIO run as single containers in the compose setup. Production should use
  managed or replicated services and a connection pool sized to the API instance count.

## 6. Recommendations (not required for v1 demo scale)

1. Cache report results briefly (or add covering indexes on invoice date/vendor/status) if
   reports are opened frequently at larger volumes.
2. Move background processing to a durable queue/worker if the API is scaled beyond one
   instance.
3. Add response compression/code-splitting for the SPA once the feature set grows.
4. Re-run these measurements after any report or list query change, using a warm stack and
   the same dataset so numbers stay comparable.

No performance regression was observed in this review; no optimization was applied because
the measured latencies already meet interactive use at the current data size.
