#!/usr/bin/env bash
set -euo pipefail
umask 077
: "${PGHOST:?}" "${PGDATABASE:?}" "${PGUSER:?}" "${RESTIC_REPOSITORY:?}" "${RESTIC_PASSWORD_FILE:?}"
# A custom-format dump travels directly into authenticated encrypted restic
# storage. No plaintext database dump is written to local disk.
restic snapshots --json >/dev/null
pg_dump --format=custom --no-owner --no-privileges --lock-wait-timeout=10s |
  restic backup --stdin --stdin-filename postgres.dump --tag postgres --host ripplers --quiet
echo 'Encrypted PostgreSQL snapshot completed.'
