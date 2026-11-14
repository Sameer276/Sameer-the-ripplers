#!/usr/bin/env bash
set -euo pipefail
umask 077
if [[ -n "${PGPASS_SOURCE:-}" ]]; then
  cp "$PGPASS_SOURCE" /tmp/backup-pgpass
  chmod 0600 /tmp/backup-pgpass
  export PGPASSFILE=/tmp/backup-pgpass
  trap 'rm -f /tmp/backup-pgpass' EXIT
fi
case "${1:-}" in
  init) restic init ;;
  backup) /opt/backup/backup.sh ;;
  restore-sandbox) /opt/backup/restore-sandbox.sh ;;
  check) restic check --read-data ;;
  retention)
    [[ "${RETENTION_APPROVED:-false}" == true ]] || { echo 'Retention requires explicit approval.' >&2; exit 1; }
    restic forget --keep-daily 14 --keep-weekly 8 --keep-monthly 12 --tag postgres --prune ;;
  *) echo 'Use init, backup, restore-sandbox, check or retention.' >&2; exit 2 ;;
esac
