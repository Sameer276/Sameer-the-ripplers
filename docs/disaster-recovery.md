# Backup and disaster recovery preparation

No real development database was overwritten. Only generated `ripplers_test_*`
and `ripplers_restore_*` databases were used for the Phase 10 recovery drill.
The live application database remains unchanged.

## Proposed objectives and retention

Proposed RPO: one hour for PostgreSQL and associated media. Proposed RTO: four
hours after incident declaration. These are **unapproved planning values**, not
business commitments or demonstrated capacity. The tiny local restore measurement
does not establish a production RTO. Owner approval, representative data volumes,
off-host bandwidth and repeated drills are required.

Proposed retention: 14 daily, 8 weekly and 12 monthly recovery points. Store an
authenticated encrypted independent off-host copy with restricted deletion rights
and an approved immutable/versioned retention mechanism. A same-host encrypted
repository survives neither host loss nor an attacker with the same permissions.
The provider/location and actual automation remain launch conditions.

## PostgreSQL tooling

`infra/backup/Dockerfile` supplies PostgreSQL 18 clients and restic. `backup.sh`
streams a custom-format dump directly to authenticated encrypted restic storage;
no plaintext dump is written to disk. Restic credentials and libpq's passfile are
mounted separately. The entrypoint copies the latter into a private temporary
file with mode `0600` and removes it at exit. No password is passed as a CLI
argument or emitted in backup output.

Install `infra/backup/run-backup.sh` as `/opt/ripplers/run-backup` on the approved
backup host. Prepare a protected non-secret environment file using
`backup.env.example`, a dedicated least-privilege PostgreSQL backup account,
passfile, restic password file and repository directory owned by the backup
container account. Use explicit TLS verification for remote PostgreSQL/storage.
The default helper assumes an approved reachable database endpoint and host paths;
the operator must configure private routing and egress before installation.
For a same-host preparation job using the `postgres` DNS name, set
`BACKUP_NETWORK=ripplers-production-preparation_data`. A separately approved
off-host repository also needs an approved `BACKUP_EGRESS_NETWORK` or equivalent
private routing; an internal-only Docker network deliberately cannot reach it.

Initialize an approved empty repository explicitly with `run-backup init`, then
run `backup`, `check` and an isolated restore drill before enabling the proposed
cron entries. Cron is a prepared file only; no real backup schedule was installed.
Jobs use a host lock to avoid overlapping schedules. `retention` additionally
requires `RETENTION_APPROVED=true`; pruning was not run against real backups.
`check` reads repository data, so schedule and capacity must account for its I/O.
Alert on failure or stale last-success and test encryption-key recovery separately.

The backup password is essential for recovery. Escrow it separately from the
repository, with restricted access and an approved rotation/recovery procedure.
Back up PostgreSQL roles/grants, infrastructure configuration, Data Protection keys
and their key-encryption certificate/password through separately secured controls.
Do not assume a database dump contains roles, object bytes or key-encryption keys.

## Guarded database restore

`restore-sandbox.sh` only accepts a newly created empty database named
`ripplers_restore_<32 lowercase hexadecimal characters>`. It refuses all other
names **before connecting** and refuses nonempty targets. It restores through
`pg_restore --single-transaction --exit-on-error --no-owner --no-privileges`,
without `--clean` or overwriting any existing schema.

An operator creates that disposable database with the approved migration/test
identity, supplies its name and a selected snapshot, invokes the backup image's
`restore-sandbox` action, and validates applied migrations, constraints, counts,
order totals, stock/reservations, movement history and required media keys. Check
the restored app on an isolated network with delivery/checkout disabled. Reapply
approved runtime grants because the dump intentionally excludes ownership/ACLs.
Only remove that verified disposable database after checking its exact generated
name; never point recovery tooling at `ripplers`.

The automated test performs encryption/integrity check, refuses a real database
name, restores nine migrations plus synthetic stock/reservation/movement records,
verifies their values, refuses a second overwrite, and safely removes both owned
databases and temporary credential/repository files. Measurements are recorded
in [phase-10-recovery.json](verification/phase-10-recovery.json).

## Garage media and coordinated recovery

Garage replication is availability, not protection from deletion or corruption.
The single-node template does not provide host-failure resilience. Select an
independent approved encrypted S3 backup target with versioning/immutability and
restricted write/delete roles. Back up original object keys and bytes, including
private masters, public derivatives and their checksums; never publish masters or
make the backup bucket anonymous. Database rows are needed to authorize visibility.

Before a coordinated application snapshot, pause admin/CMS uploads and media
cleanup, record a database/media checkpoint, export the database, and copy the
complete corresponding key manifest/bytes to the independent encrypted target.
Keep immutable object versions long enough to cover every retained database
snapshot; verify manifest counts and hashes before accepting a recovery point.
Resume writers only after the checkpoint is durably recorded. An approved provider
adapter or operator S3 replication/export job must implement and test this workflow;
it was not activated by Phase 10. Do not copy live LMDB files without a supported
consistent snapshot or a clean service stop.

During an incident, provision an isolated Garage target, restore its layout/keys
and verified object versions, restore the matching database and Data Protection
keys/certificate, rebuild Redis from database-backed caches, and test image access,
draft isolation, orders and inventory before an explicitly approved cutover.
External notification outbox jobs can represent deliveries already accepted by a
provider: reconcile durable delivery IDs with the provider before resuming workers.
Never blindly replay order events or live marketing after a restore.

**Remaining blocker:** a complete off-host database + Garage + Data Protection
disaster restore, production-scale recovery timing and operator handover have not
been verified. The local PostgreSQL drill does not remove that launch requirement.
