# Scripts

## `smoke-prod.sh`

Repeatable smoke test for the production compose stack. It checks the proxied
health endpoint, admin sign-in, the spending report totals (and that row values sum
to them) and a purchase-order PDF download.

```bash
ADMIN_PASSWORD='<admin password>' \
BASE_URL=http://127.0.0.1:8090 \
./scripts/smoke-prod.sh
```

Defaults match the opt-in demo dataset (`SEED_DEMO_DATA=true`). For another
dataset, override `EXPECT_ORDERED`, `EXPECT_BILLED`, `EXPECT_PAID` and
`EXPECT_OUTSTANDING`. `ADMIN_EMAIL` defaults to `admin@procuremind.local`.

The script exits non-zero on the first failure, so it can run after a deployment
or in CI.
