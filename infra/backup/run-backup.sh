#!/usr/bin/env bash
set -euo pipefail
# Install on the approved backup host; this script is not started by Compose.
# The environment file contains endpoints/paths only; credentials are mounted files.
mounts=(--mount "type=bind,src=${BACKUP_REPOSITORY_DIR:-/var/lib/ripplers/backups},dst=/repo"
  --mount "type=bind,src=${BACKUP_PGPASS_FILE:-/etc/ripplers/pgpass},dst=/run/secrets/pgpass,readonly"
  --mount "type=bind,src=${BACKUP_PASSWORD_FILE:-/etc/ripplers/restic-password},dst=/run/secrets/restic-password,readonly")
if [[ -n "${BACKUP_PROVIDER_CREDENTIALS:-}" ]]; then
  mounts+=(--mount "type=bind,src=$BACKUP_PROVIDER_CREDENTIALS,dst=/run/secrets/backup-provider,readonly")
fi
networks=(--network "${BACKUP_NETWORK:-bridge}")
if [[ -n "${BACKUP_EGRESS_NETWORK:-}" ]]; then networks+=(--network "$BACKUP_EGRESS_NETWORK"); fi
docker run --rm "${networks[@]}" --read-only --tmpfs /tmp:rw,noexec,nosuid,size=64m --cap-drop ALL \
  --security-opt no-new-privileges:true --env-file "${BACKUP_ENV_FILE:-/etc/ripplers/backup.env}" \
  "${mounts[@]}" "${BACKUP_IMAGE:-ripplers-backup:phase10}" "${1:?Specify backup/check/init/retention}"
