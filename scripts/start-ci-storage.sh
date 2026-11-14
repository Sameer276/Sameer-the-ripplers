#!/usr/bin/env bash
set -euo pipefail
# Disposable storage credentials only; never application administrator credentials.
storage_key="GK$(openssl rand -hex 16)"
storage_secret="$(openssl rand -hex 32)"
storage_rpc="$(openssl rand -hex 32)"
storage_admin="$(openssl rand -hex 32)"
for value in "$storage_key" "$storage_secret" "$storage_rpc" "$storage_admin"; do echo "::add-mask::$value"; done
export GARAGE_DEFAULT_ACCESS_KEY="$storage_key" GARAGE_DEFAULT_SECRET_KEY="$storage_secret" GARAGE_RPC_SECRET="$storage_rpc" GARAGE_ADMIN_TOKEN="$storage_admin" GARAGE_DEFAULT_BUCKET=ripplers-media
docker run -d --name ripplers-ci-storage -p 127.0.0.1:3900:3900 -p 127.0.0.1:3903:3903 \
  -e GARAGE_DEFAULT_ACCESS_KEY -e GARAGE_DEFAULT_SECRET_KEY -e GARAGE_RPC_SECRET -e GARAGE_ADMIN_TOKEN -e GARAGE_DEFAULT_BUCKET \
  -v "$PWD/infra/garage/garage.toml:/etc/garage.toml:ro" dxflrs/garage:v2.5.0 /garage server --single-node --default-bucket
for attempt in $(seq 1 60); do if curl -fsS http://127.0.0.1:3903/health >/dev/null; then break; fi; sleep 1; done
curl -fsS http://127.0.0.1:3903/health >/dev/null
{
  printf 'ObjectStorage__ServiceUrl=http://127.0.0.1:3900\n'
  printf 'ObjectStorage__AccessKey=%s\n' "$storage_key"
  printf 'ObjectStorage__SecretKey=%s\n' "$storage_secret"
} >> "$GITHUB_ENV"
