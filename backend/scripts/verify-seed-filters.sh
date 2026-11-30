#!/usr/bin/env bash
# Checks the list filters against the seeded data (backend/scripts/seed-users.sql): for each query, the API's
# totalItems must match a count made directly in PostgreSQL with days in Brasília time. The "utc" column shows
# what a filter that used UTC days would return, so a difference there proves the query crosses midnight.
# Run from the repository root, with the API and the database up, passing an access token of any profile:
#   TOKEN=<access token> bash backend/scripts/verify-seed-filters.sh
set -uo pipefail
: "${TOKEN:?Set TOKEN to an access token; every API route requires one.}"
API_URL="${API_URL:-http://127.0.0.1:5080}"
sql() { docker compose exec -T postgres sh -c "psql -U \"\$POSTGRES_USER\" -d \"\$POSTGRES_DB\" -At -c \"$1\""; }
api() { curl -s -H "Authorization: Bearer $TOKEN" "$API_URL/api/users?pageSize=1&$1" | grep -o '"totalItems":[0-9]*' | cut -d: -f2; }
brt="(created_at AT TIME ZONE 'America/Sao_Paulo')::date"
utc="(created_at AT TIME ZONE 'UTC')::date"
ok=0; bad=0; differ=0
VERBOSE=""
check() { # label, query string, where clause
  local a b u
  a=$(api "$2"); b=$(sql "SELECT count(*) FROM users WHERE $3"); u=$(sql "SELECT count(*) FROM users WHERE ${3//$brt/$utc}")
  [ "$b" != "$u" ] && differ=$((differ+1))
  if [ "$a" = "$b" ]; then ok=$((ok+1)); else bad=$((bad+1)); echo "DIVERGES $1: api=$a brasilia=$b utc=$u"; fi
  [ -n "$VERBOSE" ] && printf '%-48s api=%-5s brasilia=%-5s utc=%s\n' "$1" "$a" "$b" "$u"
}
# 40 single days spread over the range, including the first and last days.
for d in $(sql "SELECT to_char(d, 'YYYY-MM-DD') FROM generate_series(date '2025-06-01', date '2026-11-30', interval '14 days') d"); do
  check "day $d" "createdFrom=$d&createdTo=$d" "$brt = date '$d'"
done
VERBOSE=1  # From here on, print every comparison.
check "day 2025-06-01 (first)" "createdFrom=2025-06-01&createdTo=2025-06-01" "$brt = date '2025-06-01'"
check "day 2026-11-29 (last full day)" "createdFrom=2026-11-29&createdTo=2026-11-29" "$brt = date '2026-11-29'"
check "October 2026" "createdFrom=2026-10-01&createdTo=2026-10-31" "$brt BETWEEN date '2026-10-01' AND date '2026-10-31'"
check "from 2026-11-01" "createdFrom=2026-11-01" "$brt >= date '2026-11-01'"
check "until 2025-06-30" "createdTo=2025-06-30" "$brt <= date '2025-06-30'"
check "new year 12-31 to 01-01" "createdFrom=2025-12-31&createdTo=2026-01-01" "$brt BETWEEN date '2025-12-31' AND date '2026-01-01'"
check "inactive in October 2026" "status=inactive&createdFrom=2026-10-01&createdTo=2026-10-31" "status='inactive' AND $brt BETWEEN date '2026-10-01' AND date '2026-10-31'"
check "name joão in November 2026" "name=jo%C3%A3o&createdFrom=2026-11-01&createdTo=2026-11-30" "full_name ILIKE '%joão%' AND $brt BETWEEN date '2026-11-01' AND date '2026-11-30'"
check "e-mail @parceiro, active" "email=%40parceiro&status=active" "email ILIKE '%@parceiro%' AND status='active'"
check "e-mail with a literal _" "email=_" "position('_' in email) > 0"
check "name ARAÚJO (upper case)" "name=ARA%C3%9AJO" "full_name ILIKE '%araújo%'"
check "name araujo (no accent)" "name=araujo" "full_name ILIKE '%araujo%'"
echo "matching: $ok | diverging: $bad | queries where UTC days would give another count: $differ"
[ "$bad" -eq 0 ]
