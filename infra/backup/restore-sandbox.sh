#!/usr/bin/env bash
set -euo pipefail
: "${PGHOST:?}" "${PGDATABASE:?}" "${PGUSER:?}"
[[ "$PGDATABASE" =~ ^ripplers_restore_[a-f0-9]{32}$ ]] || { echo 'Restore target must be a newly created disposable ripplers_restore_<UUID> database.' >&2; exit 1; }
objects=$(psql -At -v ON_ERROR_STOP=1 -c "SELECT count(*) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname NOT LIKE 'pg_%' AND n.nspname <> 'information_schema'")
[[ "$objects" == 0 ]] || { echo 'Restore target is not empty; refusing to overwrite it.' >&2; exit 1; }
restic dump "${RESTORE_SNAPSHOT:-latest}" postgres.dump |
  pg_restore --dbname="$PGDATABASE" --single-transaction --exit-on-error --no-owner --no-privileges
echo 'Disposable restore completed; verify application invariants before removing the sandbox.'
