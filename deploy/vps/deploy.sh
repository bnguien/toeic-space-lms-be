#!/usr/bin/env bash
# TOEICSpace LMS backend deploy: pull images -> migrate -> up -d -> health check through nginx -> rollback on failure.
#
#   /opt/toeicspace-lms/deploy.sh <git-sha | sha-xxxxxxx> [--no-migrate] [--build]
#
# Called by GitHub Actions (user `deploy`) after it uploads the matching source tarball to
#   /opt/toeicspace-lms/incoming/src-<short-sha>.tar.gz
# The source tree is needed for the `migrations` tools container (scripts/docker-migrate.sh) and as the
# build fallback. Images: ${LMS_IMAGE_REGISTRY}-<service>:sha-<short-sha> (GHCR, pushed by CI).
#
# Rollback by hand: /opt/toeicspace-lms/deploy.sh sha-<previous> --no-migrate   (see README.md)
set -Eeuo pipefail

ROOT=/opt/toeicspace-lms
PROJECT=toeicspace-lms
SERVICES=(identity-api classroom-api assessment-api content-api notification-api api-gateway)
DATABASES=(identity-db classroom-db assessment-db content-db notification-db)
KEEP_RELEASES=5

log() { printf '%s [deploy] %s\n' "$(date -u +%FT%TZ)" "$*"; }
die() { log "ERROR: $*"; exit 1; }

usage() { echo "usage: $0 <git-sha|sha-xxxxxxx> [--no-migrate] [--build]" >&2; exit 2; }
[[ $# -ge 1 ]] || usage
ARG=$1; shift
MIGRATE=1; FORCE_BUILD=0
for opt in "$@"; do
  case "$opt" in
    --no-migrate) MIGRATE=0 ;;
    --build) FORCE_BUILD=1 ;;
    *) usage ;;
  esac
done

ARG=${ARG#sha-}
[[ $ARG =~ ^[0-9a-f]{7,40}$ ]] || die "expected a git sha, got '$ARG'"
SHORT=${ARG:0:7}
TAG=sha-$SHORT

cd "$ROOT"
mkdir -p state incoming src
exec 9>"$ROOT/state/deploy.lock"
flock -n 9 || die "another deploy is running"

env_value() { sed -n "s/^$1=//p" "$ROOT/.env" | tail -n1 | sed "s/^'\(.*\)'$/\1/"; }
REGISTRY=$(env_value LMS_IMAGE_REGISTRY); REGISTRY=${REGISTRY:-ghcr.io/bnguien/toeic-space-lms-be}
BUILD_FALLBACK=${LMS_BUILD_FALLBACK:-1}

compose() {
  docker compose -p "$PROJECT" --project-directory "$ROOT/app" --env-file "$ROOT/.env" \
    -f "$ROOT/app/docker-compose.yml" -f "$ROOT/app/docker-compose.production.yml" \
    -f "$ROOT/docker-compose.server.yml" --profile full "$@"
}

PREV_TAG=$(cat state/current_tag 2>/dev/null || true)
PREV_APP=$(readlink app 2>/dev/null || true)
log "deploying $TAG (current: ${PREV_TAG:-none})"

# ---- 1. Source tree for this commit -------------------------------------------------------------------
SRC_DIR="$ROOT/src/$TAG"
if [[ -f incoming/src-$SHORT.tar.gz ]]; then
  rm -rf "$SRC_DIR.tmp"; mkdir -p "$SRC_DIR.tmp"
  tar -xzf "incoming/src-$SHORT.tar.gz" -C "$SRC_DIR.tmp"
  rm -rf "$SRC_DIR"; mv "$SRC_DIR.tmp" "$SRC_DIR"
  rm -f "incoming/src-$SHORT.tar.gz"
fi
[[ -f $SRC_DIR/docker-compose.yml ]] || die "no source for $TAG: upload incoming/src-$SHORT.tar.gz first"

switch_app() { ln -sfn "$1" "$ROOT/app.tmp" && mv -Tf "$ROOT/app.tmp" "$ROOT/app"; }
switch_app "$SRC_DIR"

# ---- 2. Images ---------------------------------------------------------------------------------------
if [[ -f $ROOT/secrets/ghcr.env ]]; then
  # Private GHCR packages: secrets/ghcr.env (chmod 600) holds GHCR_USER and GHCR_TOKEN (read:packages PAT).
  # shellcheck disable=SC1091
  ( set -a; . "$ROOT/secrets/ghcr.env"; set +a
    printf '%s' "$GHCR_TOKEN" | docker login ghcr.io -u "$GHCR_USER" --password-stdin >/dev/null ) \
    && log "logged in to ghcr.io" || log "WARNING: ghcr.io login failed"
fi

export LMS_IMAGE_TAG=$TAG
images_present() {
  local s; for s in "${SERVICES[@]}"; do docker image inspect "$REGISTRY-$s:$TAG" >/dev/null 2>&1 || return 1; done
}
build_images() {
  log "building images locally from $SRC_DIR (one at a time to bound memory)"
  local s; for s in "${SERVICES[@]}"; do compose build "$s"; done
}

if (( FORCE_BUILD )); then
  build_images
elif compose pull --quiet "${SERVICES[@]}"; then
  log "pulled $TAG from $REGISTRY"
elif images_present; then
  log "pull failed; using images already on this host"
elif (( BUILD_FALLBACK )); then
  log "pull failed; falling back to a local build"
  build_images
else
  switch_app "$PREV_APP"
  die "images for $TAG are unavailable (pull failed, LMS_BUILD_FALLBACK=0)"
fi

# ---- 3. Infrastructure + migrations --------------------------------------------------------------------
compose up -d --wait --wait-timeout 180 "${DATABASES[@]}" redis messagebroker
if (( MIGRATE )); then
  log "running EF migrations (All)"
  if ! compose --profile tools run --rm --no-deps migrations All; then
    switch_app "$PREV_APP"
    die "migrations failed; services were not touched (still on ${PREV_TAG:-none})"
  fi
fi

# ---- 4. Start / update everything ----------------------------------------------------------------------
compose up -d --remove-orphans

# ---- 5. Health check through host nginx -----------------------------------------------------------------
code() { curl -s -o /dev/null -m 10 -w '%{http_code}' "$@" || true; }
healthy() {
  local c
  [[ $(code http://127.0.0.1/) == 200 ]] || { echo "spa"; return 1; }
  c=$(code -X POST -H 'Content-Type: application/json' -d '{}' http://127.0.0.1/identity/api/auth/login)
  [[ $c == 400 || $c == 429 ]] || { echo "identity=$c"; return 1; }
  c=$(code http://127.0.0.1/notification/health); [[ $c == 200 ]] || { echo "notification=$c"; return 1; }
  for p in /assessment/api/v1/tests /classroom/api/v1/classes /content/api/v1/courses; do
    c=$(code "http://127.0.0.1$p"); [[ $c =~ ^[1-4][0-9][0-9]$ ]] || { echo "$p=$c"; return 1; }
  done
  [[ -z $(compose ps --status restarting -q) && -z $(compose ps --status exited -q) ]] || { echo "containers"; return 1; }
}
wait_healthy() {
  local reason
  for _ in $(seq 1 30); do
    if reason=$(healthy); then return 0; fi
    sleep 5
  done
  log "health check failed: $reason"
  return 1
}

if wait_healthy; then
  [[ -n $PREV_TAG && $PREV_TAG != "$TAG" ]] && echo "$PREV_TAG" > state/previous_tag
  echo "$TAG" > state/current_tag
  echo "$(date -u +%FT%TZ) $TAG ok" >> state/history.log
  log "deploy of $TAG succeeded"
else
  echo "$(date -u +%FT%TZ) $TAG failed" >> state/history.log
  compose ps
  compose logs --tail 40 "${SERVICES[@]}" | grep -viE 'password|secret|token' | tail -120 || true
  if [[ -n $PREV_TAG && $PREV_TAG != "$TAG" ]]; then
    log "rolling back to $PREV_TAG"
    [[ -n $PREV_APP ]] && switch_app "$PREV_APP"
    LMS_IMAGE_TAG=$PREV_TAG compose up -d --remove-orphans
    if LMS_IMAGE_TAG=$PREV_TAG wait_healthy; then log "rollback to $PREV_TAG is healthy"; else log "rollback is NOT healthy"; fi
  fi
  die "deploy of $TAG failed"
fi

# ---- 6. Housekeeping: keep the last $KEEP_RELEASES source trees and image tags ---------------------------
mapfile -t keep_tags < <(awk '$3=="ok"{print $2}' state/history.log | tac | awk '!seen[$0]++' | head -n "$KEEP_RELEASES")
keep_tags+=("$TAG")
for dir in src/sha-*; do
  t=${dir#src/}
  [[ " ${keep_tags[*]} " == *" $t "* ]] || rm -rf "$dir"
done
for s in "${SERVICES[@]}"; do
  docker image ls "$REGISTRY-$s" --format '{{.Tag}}' | while read -r t; do
    [[ $t == sha-* && " ${keep_tags[*]} " != *" $t "* ]] && docker image rm "$REGISTRY-$s:$t" >/dev/null 2>&1 || true
  done
done
docker image prune -f >/dev/null 2>&1 || true
# Local fallback builds leave BuildKit cache behind; keep at most ~2 GB of it.
docker builder prune -f --reserved-space 2GB >/dev/null 2>&1 || docker builder prune -f >/dev/null 2>&1 || true
log "done"
