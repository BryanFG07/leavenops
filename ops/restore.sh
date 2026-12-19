#!/usr/bin/env bash
# Restores an encrypted backup made by ops/backup.sh.
#
#   ops/restore.sh --test  <file.tar.age> <age-private-key-file>
#       Restores into a temporary database, checks it and drops it. Production is not touched.
#   ops/restore.sh --apply <file.tar.age> <age-private-key-file>
#       REPLACES the production database and receipts with the backup. Asks for confirmation.
#
# Get a file from the remote first, e.g.: rclone copy b2:bucket/leavenops/daily/leavenops-20270101-0900.tar.age .
set -euo pipefail

MODE="${1:-}"; FILE="${2:-}"; KEY="${3:-}"
if [[ "$MODE" != "--test" && "$MODE" != "--apply" ]] || [ ! -f "$FILE" ] || [ ! -f "$KEY" ]; then
  sed -n '2,10p' "$0"; exit 2
fi

cd "$(dirname "$0")/.."
COMPOSE="docker compose -f docker-compose.prod.yml"
WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT

age -d -i "$KEY" "$FILE" | tar xf - -C "$WORK"
test -s "$WORK/db.dump"
tar tzf "$WORK/attachments.tgz" > /dev/null
echo "Backup decrypted: $(du -h "$WORK/db.dump" | cut -f1) database, $(tar tzf "$WORK/attachments.tgz" | grep -vc '/$') receipt files."

psql() { $COMPOSE exec -T db psql -U leavenops -v ON_ERROR_STOP=1 "$@"; }

if [ "$MODE" = "--test" ]; then
  TEST_DB="leavenops_restore_test"
  psql -d postgres -c "DROP DATABASE IF EXISTS $TEST_DB" -c "CREATE DATABASE $TEST_DB"
  $COMPOSE exec -T db pg_restore -U leavenops -d "$TEST_DB" --no-owner --exit-on-error < "$WORK/db.dump"
  echo "Restored into $TEST_DB:"
  psql -d "$TEST_DB" -tA -c "SELECT 'migrations: ' || count(*) FROM \"__EFMigrationsHistory\"" \
    -c "SELECT 'users: ' || count(*) FROM users" -c "SELECT 'sales: ' || count(*) FROM sales" \
    -c "SELECT 'purchases: ' || count(*) FROM purchases" -c "SELECT 'expenses: ' || count(*) FROM expenses"
  psql -d "$TEST_DB" -tA -c "SELECT 'ingredient stock matches its movements: ' || bool_and(i.current_stock = coalesce(m.total, 0))
    FROM ingredients i LEFT JOIN (SELECT ingredient_id, sum(quantity) total FROM inventory_movements GROUP BY ingredient_id) m
    ON m.ingredient_id = i.id"
  psql -d postgres -c "DROP DATABASE $TEST_DB"
  echo "Restore test OK. Production was not touched."
  exit 0
fi

echo "This REPLACES the production database and receipts with $FILE."
read -r -p "Type RESTAURAR to continue: " answer
[ "$answer" = "RESTAURAR" ] || { echo "Cancelled."; exit 1; }

$COMPOSE stop api
psql -d postgres -c "DROP DATABASE leavenops WITH (FORCE)" -c "CREATE DATABASE leavenops"
$COMPOSE exec -T db pg_restore -U leavenops -d leavenops --no-owner --exit-on-error < "$WORK/db.dump"
$COMPOSE run --rm --no-deps -T --user root --entrypoint sh api \
  -c 'find /data/attachments -mindepth 1 -delete && tar xzf - -C /data/attachments && chown -R "$APP_UID" /data/attachments' \
  < "$WORK/attachments.tgz"
$COMPOSE start api
echo "Restore applied. Check the system and run /api/inventory/verify and /api/product-stock/verify as admin."
