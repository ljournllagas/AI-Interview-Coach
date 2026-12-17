#!/usr/bin/env bash
set -euo pipefail
umask 077

fail() {
  local stage="$1"
  printf 'backup_stage=%s\n' "$stage"
  printf 'backup failed at stage: %s\n' "$stage" >&2
  exit 1
}

for name in NEON_DIRECT_URL R2_ACCOUNT_ID R2_BUCKET AWS_ACCESS_KEY_ID AWS_SECRET_ACCESS_KEY; do
  if [ -z "${!name:-}" ]; then
    fail config
  fi
done
export AWS_DEFAULT_REGION="${AWS_DEFAULT_REGION:-auto}"

work_dir="$(mktemp -d)"
trap 'rm -rf "$work_dir"' EXIT

stamp="$(date -u +%Y%m%dT%H%M%SZ)"
key="backups/postgres/${stamp:0:4}/${stamp:4:2}/${stamp}.dump"
dump="$work_dir/$stamp.dump"
endpoint="https://$R2_ACCOUNT_ID.r2.cloudflarestorage.com"

# Command output is discarded so nothing echoed by pg_dump or aws (connection URL, credentials) reaches logs.
if ! pg_dump --format=custom --no-owner --no-privileges --file "$dump" --dbname "$NEON_DIRECT_URL" >/dev/null 2>&1; then
  fail pg_dump
fi

if ! pg_restore --list "$dump" >/dev/null 2>&1; then
  fail validate
fi
if [ ! -s "$dump" ]; then
  fail validate
fi

bytes="$(wc -c < "$dump" | tr -d ' ')"
if [ -z "$bytes" ] || [ "$bytes" -le 0 ] 2>/dev/null; then
  fail validate
fi

if ! aws s3 cp "$dump" "s3://$R2_BUCKET/$key" \
  --endpoint-url "$endpoint" --region auto --only-show-errors >/dev/null 2>&1; then
  fail upload
fi

remote_bytes="$(aws s3api head-object --bucket "$R2_BUCKET" --key "$key" \
  --endpoint-url "$endpoint" --region auto --query ContentLength --output text 2>/dev/null)" || fail verify
if [ "$remote_bytes" != "$bytes" ]; then
  fail verify
fi

printf 'backup_result=key=%s bytes=%s\n' "$key" "$bytes"
