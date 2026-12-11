#!/usr/bin/env bash
# Smoke test for the production compose stack.
#
#   ADMIN_PASSWORD='...' BASE_URL=http://127.0.0.1:8090 ./scripts/smoke-prod.sh
#
# Checks: health, sign-in, spending report totals (against the seeded demo
# dataset unless overridden) and a purchase-order PDF download. Exits non-zero
# on the first failure, so it can be used in CI or after a deployment.
set -euo pipefail

BASE_URL="${BASE_URL:-http://127.0.0.1:8090}"
ADMIN_EMAIL="${ADMIN_EMAIL:-admin@procuremind.local}"
: "${ADMIN_PASSWORD:?set ADMIN_PASSWORD to the admin account password}"

# DemoDataSeeder totals. Override these for a different dataset.
EXPECT_ORDERED="${EXPECT_ORDERED:-76464.00}"
EXPECT_BILLED="${EXPECT_BILLED:-70564.00}"
EXPECT_PAID="${EXPECT_PAID:-13924.00}"
EXPECT_OUTSTANDING="${EXPECT_OUTSTANDING:-56640.00}"

WORKDIR="$(mktemp -d)"
trap 'rm -rf "$WORKDIR"' EXIT

step() { printf '\n== %s\n' "$1"; }
pass() { printf '  ok   %s\n' "$1"; }
fail() { printf '  FAIL %s\n' "$1" >&2; exit 1; }

step "Health"
health_code="$(curl -sS -o /dev/null -w '%{http_code}' "$BASE_URL/health" || true)"
[ "$health_code" = "200" ] || fail "GET /health returned $health_code"
pass "/health returned 200"

step "Sign in"
login_json="$(
  curl -sS -X POST "$BASE_URL/api/v1/auth/login" \
    -H 'Content-Type: application/json' \
    --data "$(printf '{"email":"%s","password":"%s"}' "$ADMIN_EMAIL" "$ADMIN_PASSWORD")"
)"
token="$(printf '%s' "$login_json" | sed -n 's/.*"accessToken":"\([^"]*\)".*/\1/p')"
[ -n "$token" ] || fail "sign-in failed: $(printf '%s' "$login_json" | head -c 200)"
pass "signed in as $ADMIN_EMAIL"

step "Spending report totals"
report="$(curl -sS -H "Authorization: Bearer $token" "$BASE_URL/api/v1/reports/spending")"
[ -n "$report" ] || fail "spending report was empty"

numbers_of() {
  printf '%s' "$report" | grep -o "\"$1\":[0-9.]*" | cut -d: -f2 || true
}
total_of() { numbers_of "$1" | tail -1; }
sum_of() { numbers_of "$1" | awk '{ total += $1 } END { printf "%.2f", total }'; }

ordered="$(total_of totalAmount)"
billed="$(total_of totalBilled)"
paid="$(total_of totalPaid)"
outstanding="$(total_of totalOutstanding)"

[ "$ordered" = "$EXPECT_ORDERED" ] || fail "ordered total $ordered != $EXPECT_ORDERED"
[ "$billed" = "$EXPECT_BILLED" ] || fail "billed total $billed != $EXPECT_BILLED"
[ "$paid" = "$EXPECT_PAID" ] || fail "paid total $paid != $EXPECT_PAID"
[ "$outstanding" = "$EXPECT_OUTSTANDING" ] || fail "outstanding total $outstanding != $EXPECT_OUTSTANDING"

[ "$(sum_of billedAmount)" = "$billed" ] || fail "row billed amounts do not sum to $billed"
[ "$(sum_of paidAmount)" = "$paid" ] || fail "row paid amounts do not sum to $paid"
pass "ordered $ordered, billed $billed, paid $paid, outstanding $outstanding"

step "Purchase order PDF"
orders="$(curl -sS -H "Authorization: Bearer $token" "$BASE_URL/api/v1/purchase-orders")"
po_id="$(printf '%s' "$orders" | grep -o '"id":"[^"]*"' | head -1 | cut -d'"' -f4)"
[ -n "$po_id" ] || fail "no purchase order available to download"

meta="$(
  curl -sS -H "Authorization: Bearer $token" \
    -o "$WORKDIR/po.pdf" -w '%{http_code} %{content_type}' \
    "$BASE_URL/api/v1/purchase-orders/$po_id/pdf"
)"
code="${meta%% *}"
content_type="${meta#* }"

[ "$code" = "200" ] || fail "PO PDF returned HTTP $code"
[[ "$content_type" == application/pdf* ]] || fail "PO PDF content type was $content_type"
[ "$(head -c 5 "$WORKDIR/po.pdf")" = "%PDF-" ] || fail "PO download is not a PDF"
pass "PO $po_id downloaded as application/pdf"

printf '\nSmoke test passed.\n'
