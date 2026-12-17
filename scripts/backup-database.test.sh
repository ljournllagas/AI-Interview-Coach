#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
script="$repo_root/scripts/backup-database.sh"

work_dir="$(mktemp -d)"
trap 'rm -rf "$work_dir"' EXIT

fake_bin="$work_dir/bin"
mkdir -p "$fake_bin"

cat > "$fake_bin/pg_dump" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
if [ -n "${FAKE_PG_DUMP_LOG:-}" ]; then
  printf '%s\n' "$*" >> "$FAKE_PG_DUMP_LOG"
fi
file=""
prev=""
for arg in "$@"; do
  if [ "$prev" = "--file" ]; then file="$arg"; fi
  prev="$arg"
done
case "${FAKE_PG_DUMP_MODE:-ok}" in
  fail) exit 1 ;;
  empty) : > "$file" ;;
  *) printf '%s' "${FAKE_DUMP_CONTENT:-fake custom dump payload}" > "$file" ;;
esac
EOF

cat > "$fake_bin/pg_restore" <<'EOF'
#!/usr/bin/env bash
if [ "${FAKE_PG_RESTORE_MODE:-ok}" = "fail" ]; then exit 1; fi
echo "Archive listing"
EOF

cat > "$fake_bin/aws" <<'EOF'
#!/usr/bin/env bash
set -euo pipefail
if [ -n "${FAKE_AWS_LOG:-}" ]; then
  printf '%s\n' "$*" >> "$FAKE_AWS_LOG"
fi
if [ "${1:-}" = "s3" ] && [ "${2:-}" = "cp" ]; then
  if [ "${FAKE_AWS_CP_MODE:-ok}" = "fail" ]; then exit 1; fi
  exit 0
fi
if [ "${1:-}" = "s3api" ] && [ "${2:-}" = "head-object" ]; then
  if [ "${FAKE_AWS_HEAD_MODE:-ok}" = "fail" ]; then exit 1; fi
  printf '%s\n' "${FAKE_REMOTE_SIZE:-0}"
  exit 0
fi
exit 1
EOF

chmod +x "$fake_bin/pg_dump" "$fake_bin/pg_restore" "$fake_bin/aws"

fail() {
  echo "FAIL: $*" >&2
  exit 1
}

NEON_URL='postgresql://backupuser:tonsilsupersecret@ep-test.neon.tech/neondb?sslmode=require'
R2_ACCOUNT='acct123456'
R2_BUCKET='interviewcoach-prod'
AWS_KEY='AKIAFAKEBACKUPKEY'
AWS_SECRET='fake-backup-secret-access-key-value'

stdout_file="$work_dir/stdout"
stderr_file="$work_dir/stderr"
aws_log="$work_dir/aws.log"
pg_dump_log="$work_dir/pg_dump.log"

run_backup() {
  local rc
  : > "$aws_log"
  : > "$pg_dump_log"
  set +e
  PATH="$fake_bin:$PATH" \
  NEON_DIRECT_URL="$NEON_URL" \
  R2_ACCOUNT_ID="$R2_ACCOUNT" \
  R2_BUCKET="$R2_BUCKET" \
  AWS_ACCESS_KEY_ID="$AWS_KEY" \
  AWS_SECRET_ACCESS_KEY="$AWS_SECRET" \
  AWS_DEFAULT_REGION="auto" \
  FAKE_AWS_LOG="$aws_log" \
  FAKE_PG_DUMP_LOG="$pg_dump_log" \
  "$script" > "$stdout_file" 2> "$stderr_file"
  rc=$?
  set -e
  return "$rc"
}

assert_no_secrets() {
  local case_name="$1"
  local needle
  for needle in "$NEON_URL" "postgresql://" "tonsilsupersecret" "$AWS_KEY" "$AWS_SECRET" "r2.cloudflarestorage"; do
    if grep -Fq -- "$needle" "$stdout_file" "$stderr_file"; then
      fail "$case_name: output leaked forbidden value: $needle"
    fi
  done
}

assert_stage() {
  local case_name="$1"
  local expected="$2"
  local lines
  lines="$(grep -cE "^backup_stage=${expected}$" "$stdout_file" || true)"
  if [ "$lines" != "1" ]; then
    echo "--- stdout ---" >&2
    cat "$stdout_file" >&2
    echo "--- stderr ---" >&2
    cat "$stderr_file" >&2
    fail "$case_name: expected one backup_stage=${expected} line, got $lines"
  fi
  if grep -qE '^backup_result=' "$stdout_file"; then
    fail "$case_name: failure output must not contain backup_result"
  fi
}

# (a) success
expected_content="fake custom dump payload"
expected_bytes="${#expected_content}"
FAKE_DUMP_CONTENT="$expected_content" FAKE_REMOTE_SIZE="$expected_bytes" run_backup ||
  { cat "$stdout_file" "$stderr_file" >&2; fail "success case exited non-zero"; }

line_count="$(wc -l < "$stdout_file" | tr -d ' ')"
if [ "$line_count" != "1" ]; then
  cat "$stdout_file" >&2
  fail "success case must print exactly one stdout line, got $line_count"
fi
result_line="$(cat "$stdout_file")"
if ! [[ "$result_line" =~ ^backup_result=key=(backups/postgres/([0-9]{4})/([0-9]{2})/([0-9]{8}T[0-9]{6}Z)\.dump)\ bytes=([0-9]+)$ ]]; then
  cat "$stdout_file" >&2
  fail "success case line does not match contract: $result_line"
fi
key="${BASH_REMATCH[1]}"
year="${BASH_REMATCH[2]}"
month="${BASH_REMATCH[3]}"
stamp="${BASH_REMATCH[4]}"
bytes="${BASH_REMATCH[5]}"
if [ "$year" != "${stamp:0:4}" ] || [ "$month" != "${stamp:4:2}" ]; then
  fail "success case key year/month segments do not match stamp: $key"
fi
if [ "$bytes" != "$expected_bytes" ]; then
  fail "success case bytes=$bytes expected=$expected_bytes"
fi

grep -Fq -- "--format=custom --no-owner --no-privileges" "$pg_dump_log" ||
  fail "success case pg_dump missing custom/no-owner/no-privileges flags"
grep -Fq -- "--dbname $NEON_URL" "$pg_dump_log" ||
  fail "success case pg_dump missing dbname argument"

endpoint="https://$R2_ACCOUNT.r2.cloudflarestorage.com"
grep -Eq -- "s3 cp .*\\.dump s3://$R2_BUCKET/$key --endpoint-url $endpoint --region auto --only-show-errors$" "$aws_log" ||
  fail "success case missing upload"
grep -Fq -- "s3://$R2_BUCKET/$key --endpoint-url $endpoint --region auto --only-show-errors" "$aws_log" ||
  fail "success case upload args do not match contract"
grep -Fq -- "s3api head-object --bucket $R2_BUCKET --key $key --endpoint-url $endpoint --region auto --query ContentLength --output text" "$aws_log" ||
  fail "success case head-object args do not match contract"
assert_no_secrets "success"

# (b) pg_restore --list failure: no upload
if FAKE_PG_RESTORE_MODE="fail" run_backup; then
  fail "pg_restore failure must exit non-zero"
fi
assert_stage "pg_restore-fail" "validate"
if grep -Fq "s3 cp" "$aws_log"; then
  fail "pg_restore failure must not upload"
fi
assert_no_secrets "pg_restore-fail"

# (c) empty dump failure
if FAKE_PG_DUMP_MODE="empty" run_backup; then
  fail "empty dump must exit non-zero"
fi
assert_stage "empty-dump" "validate"
if grep -Fq "s3 cp" "$aws_log"; then
  fail "empty dump must not upload"
fi
assert_no_secrets "empty-dump"

# (d) remote size mismatch
if FAKE_REMOTE_SIZE="$((expected_bytes + 1))" run_backup; then
  fail "size mismatch must exit non-zero"
fi
assert_stage "size-mismatch" "verify"
if ! grep -Fq "s3 cp" "$aws_log"; then
  fail "size mismatch case must still have uploaded"
fi
assert_no_secrets "size-mismatch"

# pg_dump failure stage
if FAKE_PG_DUMP_MODE="fail" run_backup; then
  fail "pg_dump failure must exit non-zero"
fi
assert_stage "pg_dump-fail" "pg_dump"
assert_no_secrets "pg_dump-fail"

# upload failure stage
if FAKE_AWS_CP_MODE="fail" FAKE_REMOTE_SIZE="$expected_bytes" run_backup; then
  fail "upload failure must exit non-zero"
fi
assert_stage "upload-fail" "upload"
assert_no_secrets "upload-fail"

# head-object failure stage
if FAKE_AWS_HEAD_MODE="fail" FAKE_DUMP_CONTENT="$expected_content" run_backup; then
  fail "head-object failure must exit non-zero"
fi
assert_stage "head-fail" "verify"
assert_no_secrets "head-fail"

# missing config stage
if env -u NEON_DIRECT_URL PATH="$fake_bin:$PATH" \
  R2_ACCOUNT_ID="$R2_ACCOUNT" R2_BUCKET="$R2_BUCKET" \
  AWS_ACCESS_KEY_ID="$AWS_KEY" AWS_SECRET_ACCESS_KEY="$AWS_SECRET" \
  "$script" > "$stdout_file" 2> "$stderr_file"; then
  fail "missing NEON_DIRECT_URL must exit non-zero"
fi
assert_stage "missing-config" "config"
assert_no_secrets "missing-config"

echo "PASS: backup-database.sh contract"
