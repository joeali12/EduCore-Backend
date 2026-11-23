#!/usr/bin/env bash
set -euo pipefail

if [[ "${1:-}" != "--apply-local-synthetic-data" ]]; then
  echo "Refusing to run without the explicit --apply-local-synthetic-data flag." >&2
  exit 2
fi

container="educore-postgres"
image="$(docker inspect --format '{{.Config.Image}}' "$container" 2>/dev/null || true)"
if [[ "$image" != "postgres:17-alpine" ]]; then
  echo "Refusing to seed: expected the local Docker container $container running postgres:17-alpine." >&2
  exit 3
fi

db_check="$(docker exec "$container" psql -U postgres -d educore -Atc \
  "select current_database() || ':' || coalesce(inet_server_addr()::text,'local-socket') || ':' || current_user")"
if [[ "$db_check" != "educore:local-socket:postgres" ]]; then
  echo "Refusing to seed unexpected database connection: $db_check" >&2
  exit 4
fi

echo "This creates 50,000 synthetic students and related attendance, exam, and finance rows in the local Docker database."
echo "The demo owners use example.invalid emails and a local-only test password. No providers are called."
read -r -p "Type SEED LOCAL EDUCORE to continue: " confirmation
if [[ "$confirmation" != "SEED LOCAL EDUCORE" ]]; then
  echo "Cancelled."
  exit 5
fi

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
docker exec -i "$container" psql -v ON_ERROR_STOP=1 -U postgres -d educore \
  < "$root/tools/performance/seed-local.sql"
