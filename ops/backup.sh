#!/usr/bin/env bash
# Daily backup: database dump + receipts, encrypted with age, uploaded with rclone.
# Run from the project folder on the server. Not tested end to end yet: try it before relying on it.
# Keeps 14 daily and 8 weekly copies remotely, and the last 3 locally.
set -euo pipefail

cd "$(dirname "$0")/.."
# Read only the backup settings. The file is written for Docker Compose, where values may hold spaces without
# quotes, so it must not be executed as a shell script.
setting() { sed -n "s/^$1=//p" "${ENV_FILE:-./.env}" | tail -n 1 | tr -d '\r' | sed -e 's/^"\(.*\)"$/\1/' -e "s/^'\(.*\)'\$/\1/"; }
BACKUP_AGE_RECIPIENT="$(setting BACKUP_AGE_RECIPIENT)"
BACKUP_REMOTE="$(setting BACKUP_REMOTE)"
BACKUP_HEALTHCHECK_URL="$(setting BACKUP_HEALTHCHECK_URL)"
: "${BACKUP_AGE_RECIPIENT:?Set BACKUP_AGE_RECIPIENT in .env}"
: "${BACKUP_REMOTE:?Set BACKUP_REMOTE in .env}"

COMPOSE="docker compose -f docker-compose.prod.yml"
LOCAL_DIR="${BACKUP_LOCAL_DIR:-/var/backups/leavenops}"
STAMP="$(date -u +%Y%m%d-%H%M)"
NAME="leavenops-${STAMP}.tar.age"
WORK="$(mktemp -d)"

ping_check() { [ -n "${BACKUP_HEALTHCHECK_URL:-}" ] && curl -fsS -m 10 --retry 3 "${BACKUP_HEALTHCHECK_URL}$1" >/dev/null || true; }
fail() { ping_check /fail; rm -rf "$WORK"; echo "Backup FAILED" >&2; }
trap fail ERR
ping_check /start

# 1. Consistent dump of the database (custom format, compressed) and a copy of the receipts.
$COMPOSE exec -T db pg_dump -U leavenops -d leavenops -Fc > "$WORK/db.dump"
$COMPOSE exec -T api tar czf - -C /data/attachments . > "$WORK/attachments.tgz"
test -s "$WORK/db.dump"

# 2. One encrypted file: only the holder of the private age key can open it.
mkdir -p "$LOCAL_DIR"
tar cf - -C "$WORK" db.dump attachments.tgz | age -r "$BACKUP_AGE_RECIPIENT" -o "$LOCAL_DIR/$NAME"
rm -rf "$WORK"

# 3. Upload: every day to daily/, on Sundays also to weekly/. Then prune old copies.
rclone copy "$LOCAL_DIR/$NAME" "$BACKUP_REMOTE/daily/"
if [ "$(date -u +%u)" = "7" ]; then rclone copy "$LOCAL_DIR/$NAME" "$BACKUP_REMOTE/weekly/"; fi
rclone delete --min-age 15d "$BACKUP_REMOTE/daily/"
rclone delete --min-age 57d "$BACKUP_REMOTE/weekly/"
ls -1t "$LOCAL_DIR"/leavenops-*.tar.age | tail -n +4 | xargs -r rm --

trap - ERR
ping_check ""
echo "Backup OK: $NAME"
