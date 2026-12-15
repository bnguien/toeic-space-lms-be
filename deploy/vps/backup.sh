#!/usr/bin/env bash
# Nightly logical backup of the five TOEICSpace LMS MySQL databases (cron: /etc/cron.d/toeicspace-lms-backup).
# Output: /var/backups/toeicspace-lms/<UTC timestamp>/<service>.sql.gz (+ a copy of .env, needed to restore),
# 14-day retention. Restore: see /opt/toeicspace-lms/README.md.
set -Eeuo pipefail

PROJECT=toeicspace-lms
DEST_ROOT=/var/backups/toeicspace-lms
RETENTION_DAYS=${RETENTION_DAYS:-14}
STAMP=$(date -u +%Y%m%dT%H%M%SZ)
DEST=$DEST_ROOT/$STAMP

umask 077
mkdir -p "$DEST"
chmod 700 "$DEST_ROOT"

status=0
for svc in identity classroom assessment content notification; do
  container=$PROJECT-$svc-db-1
  if ! docker inspect -f '{{.State.Running}}' "$container" 2>/dev/null | grep -q true; then
    echo "$(date -u +%FT%TZ) $svc: container $container not running" >&2; status=1; continue
  fi
  if docker exec "$container" sh -c 'MYSQL_PWD="$MYSQL_ROOT_PASSWORD" exec mysqldump -uroot \
        --single-transaction --quick --routines --triggers --events --set-gtid-purged=OFF \
        --no-tablespaces --hex-blob --default-character-set=utf8mb4 "$MYSQL_DATABASE"' \
      | gzip -6 > "$DEST/$svc.sql.gz.part" && [[ ${PIPESTATUS[0]} -eq 0 ]]; then
    mv "$DEST/$svc.sql.gz.part" "$DEST/$svc.sql.gz"
    echo "$(date -u +%FT%TZ) $svc: $(du -h "$DEST/$svc.sql.gz" | cut -f1)"
  else
    echo "$(date -u +%FT%TZ) $svc: dump FAILED" >&2; rm -f "$DEST/$svc.sql.gz.part"; status=1
  fi
done
cp -p /opt/toeicspace-lms/.env "$DEST/env.backup"

find "$DEST_ROOT" -mindepth 1 -maxdepth 1 -type d -mtime +"$RETENTION_DAYS" -exec rm -rf {} +
exit $status
