import { spawnSync } from 'node:child_process';
import { randomUUID } from 'node:crypto';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

export const ENTITY_TYPES = ['interview', 'job_description', 'resume', 'certificate', 'all', 'account'];
export const LEGACY_OWNER_ID = '00000000-0000-0000-0000-000000000001';

const SEGMENT_BY_TYPE = {
  interview: 'interviews',
  job_description: 'job-descriptions',
  resume: 'resumes',
  certificate: 'certificates',
  all: 'all',
  account: 'accounts',
};

const TYPE_BY_SEGMENT = Object.fromEntries(
  Object.entries(SEGMENT_BY_TYPE).map(([type, segment]) => [segment, type]),
);

const TYPE_RANK = { interview: 0, job_description: 1, resume: 2, certificate: 3, account: 4 };

const UUID_PATTERN = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/;
const LEDGER_KEY_PATTERN = /^deletion-ledger\/\d{4}\/\d{2}\/(interviews|job-descriptions|resumes|certificates|all|accounts)\/[0-9a-f-]{36}\.json$/;
const RESUME_KEY_PATTERN = /^resumes\/[0-9a-f-]{36}\/[0-9a-f-]{36}\.(pdf|docx)$/;
const PROTECTED_KEY_PREFIXES = ['backups/postgres/', 'deletion-ledger/'];
const ISO_PATTERN = /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2}):(\d{2})(?:\.\d{1,9})?(?:Z|[+-](\d{2}):(\d{2}))$/;

const REQUIRED_ENV = [
  'DATABASE_URL',
  'R2_ACCOUNT_ID',
  'R2_BUCKET',
  'AWS_ACCESS_KEY_ID',
  'AWS_SECRET_ACCESS_KEY',
  'AWS_DEFAULT_REGION',
];

export const USAGE =
  'usage: node scripts/replay-tombstones.mjs --backup-time <ISO-8601 UTC> [--dry-run] [--prune-orphan-resumes]';

function parseIsoInstant(value, label) {
  if (typeof value !== 'string') {
    throw new Error(`${label} must be an ISO-8601 timestamp with a UTC offset`);
  }
  const match = ISO_PATTERN.exec(value);
  if (!match) {
    throw new Error(`${label} must be an ISO-8601 timestamp with a UTC offset`);
  }
  const year = Number(match[1]);
  const month = Number(match[2]);
  const day = Number(match[3]);
  const hour = Number(match[4]);
  const minute = Number(match[5]);
  const second = Number(match[6]);
  const offsetHour = match[7] === undefined ? 0 : Number(match[7]);
  const offsetMinute = match[8] === undefined ? 0 : Number(match[8]);
  if (month < 1 || month > 12 || day < 1 || day > 31 || hour > 23 || minute > 59 || second > 59
    || offsetHour > 23 || offsetMinute > 59) {
    throw new Error(`${label} is not a valid timestamp`);
  }
  const calendar = new Date(Date.UTC(year, month - 1, day));
  if (calendar.getUTCFullYear() !== year
    || calendar.getUTCMonth() !== month - 1
    || calendar.getUTCDate() !== day) {
    throw new Error(`${label} is not a valid timestamp`);
  }
  const ms = Date.parse(value);
  if (!Number.isFinite(ms)) {
    throw new Error(`${label} is not a valid timestamp`);
  }
  return { ms, iso: new Date(ms).toISOString() };
}

export function parseArgs(argv) {
  const parsed = {
    backupTimeIso: null,
    backupTimeMs: null,
    dryRun: false,
    pruneOrphanResumes: false,
    help: false,
  };

  for (let index = 0; index < argv.length; index += 1) {
    const arg = argv[index];
    if (arg === '--help' || arg === '-h') {
      parsed.help = true;
      continue;
    }
    if (arg === '--dry-run') {
      parsed.dryRun = true;
      continue;
    }
    if (arg === '--prune-orphan-resumes') {
      parsed.pruneOrphanResumes = true;
      continue;
    }
    if (arg === '--backup-time' || arg.startsWith('--backup-time=')) {
      if (parsed.backupTimeIso !== null) {
        throw new Error('--backup-time may only be given once');
      }
      let value;
      if (arg === '--backup-time') {
        value = argv[index + 1];
        index += 1;
        if (value === undefined || value.startsWith('--')) {
          throw new Error('--backup-time requires a value');
        }
      } else {
        value = arg.slice('--backup-time='.length);
        if (value.length === 0) {
          throw new Error('--backup-time requires a value');
        }
      }
      const instant = parseIsoInstant(value, '--backup-time');
      parsed.backupTimeIso = instant.iso;
      parsed.backupTimeMs = instant.ms;
      continue;
    }
    throw new Error(`unknown argument: ${arg}`);
  }

  if (!parsed.help && parsed.backupTimeIso === null) {
    throw new Error('--backup-time is required');
  }

  return parsed;
}

export function validateLedgerKey(key) {
  if (typeof key !== 'string') {
    throw new Error('ledger key must be a string');
  }
  const match = LEDGER_KEY_PATTERN.exec(key);
  if (!match) {
    throw new Error(`invalid ledger object key: ${key}`);
  }
  const segment = match[1];
  return { key, segment, entityType: TYPE_BY_SEGMENT[segment] };
}

export function validateResumeKey(key) {
  if (typeof key !== 'string') {
    throw new Error('resume object key must be a string');
  }
  for (const prefix of PROTECTED_KEY_PREFIXES) {
    if (key.startsWith(prefix)) {
      throw new Error(`refusing to touch protected object key: ${key}`);
    }
  }
  if (!RESUME_KEY_PATTERN.test(key)) {
    throw new Error(`invalid resume object key: ${key}`);
  }
  return key;
}

export function validateTombstone(payload, ledgerKey) {
  const { entityType: keyType } = validateLedgerKey(ledgerKey);
  if (payload === null || typeof payload !== 'object' || Array.isArray(payload)) {
    throw new Error(`malformed ledger payload: ${ledgerKey}`);
  }
  const { entityType, entityId, deletedAt, userId } = payload;
  if (!ENTITY_TYPES.includes(entityType)) {
    throw new Error(`unsupported entityType in ${ledgerKey}`);
  }
  if (entityType !== keyType) {
    throw new Error(`ledger key segment does not match entityType in ${ledgerKey}`);
  }
  if (typeof entityId !== 'string' || !UUID_PATTERN.test(entityId)) {
    throw new Error(`invalid entityId in ${ledgerKey}`);
  }
  if (entityType === 'account' && (typeof userId !== 'string' || !UUID_PATTERN.test(userId))) {
    throw new Error(`account tombstone requires userId in ${ledgerKey}`);
  }
  const resolvedUserId = userId === undefined ? LEGACY_OWNER_ID : userId;
  if (typeof resolvedUserId !== 'string' || !UUID_PATTERN.test(resolvedUserId)) {
    throw new Error(`invalid userId in ${ledgerKey}`);
  }
  if (entityType === 'account' && entityId !== resolvedUserId) {
    throw new Error(`account tombstone entityId must equal userId in ${ledgerKey}`);
  }
  const instant = parseIsoInstant(deletedAt, `deletedAt in ${ledgerKey}`);
  return {
    entityType,
    entityId,
    userId: resolvedUserId,
    deletedAt: instant.iso,
    deletedAtMs: instant.ms,
    ledgerKey,
  };
}

function compareText(left, right) {
  if (left < right) {
    return -1;
  }
  return left > right ? 1 : 0;
}

function compareAll(left, right) {
  return (left.deletedAtMs - right.deletedAtMs)
    || compareText(left.entityId, right.entityId)
    || compareText(left.ledgerKey, right.ledgerKey);
}

function compareIndividual(left, right) {
  return (left.deletedAtMs - right.deletedAtMs)
    || (TYPE_RANK[left.entityType] - TYPE_RANK[right.entityType])
    || compareText(left.entityType, right.entityType)
    || compareText(left.entityId, right.entityId)
    || compareText(left.ledgerKey, right.ledgerKey);
}

function toBackupMs(backupTime) {
  if (typeof backupTime === 'number') {
    if (!Number.isFinite(backupTime)) {
      throw new Error('invalid backup time');
    }
    return backupTime;
  }
  if (backupTime instanceof Date) {
    const ms = backupTime.getTime();
    if (!Number.isFinite(ms)) {
      throw new Error('invalid backup time');
    }
    return ms;
  }
  return parseIsoInstant(backupTime, 'backup time').ms;
}

export function selectTombstones(tombstones, backupTime) {
  if (!Array.isArray(tombstones)) {
    throw new Error('tombstones must be an array');
  }
  const backupMs = toBackupMs(backupTime);
  const newer = tombstones.filter((item) => item.deletedAtMs > backupMs);
  return {
    all: newer.filter((item) => item.entityType === 'all').sort(compareAll),
    individual: newer.filter((item) => item.entityType !== 'all').sort(compareIndividual),
  };
}

export function planReplay({ tombstones, backupTime, dryRun = false, pruneOrphanResumes = false }) {
  const selected = selectTombstones(tombstones, backupTime);
  return {
    backupTime: typeof backupTime === 'number' || backupTime instanceof Date
      ? new Date(backupTime).toISOString()
      : parseIsoInstant(backupTime, 'backup time').iso,
    dryRun: Boolean(dryRun),
    pruneOrphanResumes: Boolean(pruneOrphanResumes),
    resetAll: selected.all.length > 0,
    all: selected.all,
    individual: selected.individual,
  };
}

function sqlLiteral(value) {
  if (typeof value !== 'string' || !/^[A-Za-z0-9._:/-]+$/.test(value)) {
    throw new Error('refusing to interpolate unsafe SQL value');
  }
  return `'${value}'`;
}

function auditDescriptor(tombstone) {
  switch (tombstone.entityType) {
    case 'all':
      return { eventType: 'data.deleted', subjectType: 'all', subjectId: tombstone.entityId };
    case 'interview':
      return { eventType: 'interview.deleted', subjectType: 'interview', subjectId: tombstone.entityId };
    case 'job_description':
      return { eventType: 'document.deleted', subjectType: 'job_description', subjectId: tombstone.entityId };
    case 'resume':
      return { eventType: 'document.deleted', subjectType: 'resume', subjectId: tombstone.entityId };
    case 'certificate':
      return { eventType: 'certificate.deleted', subjectType: 'certificate', subjectId: tombstone.entityId };
    case 'account':
      return { eventType: 'account.deleted', subjectType: 'account', subjectId: tombstone.entityId };
    default:
      throw new Error('unsupported entityType');
  }
}

function tombstoneCte(tombstone, newId) {
  return `tombstone_insert AS (
    INSERT INTO deletion_tombstones (id, user_id, entity_type, entity_id, deleted_at, r2_ledger_key)
    VALUES (${sqlLiteral(newId())}, ${sqlLiteral(tombstone.userId)}, ${sqlLiteral(tombstone.entityType)}, ${sqlLiteral(tombstone.entityId)}, ${sqlLiteral(tombstone.deletedAt)}::timestamptz, ${sqlLiteral(tombstone.ledgerKey)})
    ON CONFLICT (entity_type, entity_id) DO NOTHING
    RETURNING id
)`;
}

function auditInsert(tombstone, newId) {
  const audit = auditDescriptor(tombstone);
  return `INSERT INTO audit_events (id, user_id, event_type, subject_type, subject_id, metadata, created_at)
SELECT ${sqlLiteral(newId())}, ${sqlLiteral(tombstone.userId)}, ${sqlLiteral(audit.eventType)}, ${sqlLiteral(audit.subjectType)}, ${sqlLiteral(audit.subjectId)}, '{}'::jsonb, ${sqlLiteral(tombstone.deletedAt)}::timestamptz
WHERE EXISTS (SELECT 1 FROM tombstone_insert)`;
}

function buildAllTombstoneSql(tombstone, newId) {
  return `WITH ${tombstoneCte(tombstone, newId)}
${auditInsert(tombstone, newId)};`;
}

export function buildAllResetSql(userId) {
  const user = sqlLiteral(userId);
  return `UPDATE ai_usage_ledger AS ledger
SET reservation_status = 'released',
    actual_cost_php = COALESCE((
        SELECT SUM(spend.estimated_cost_php)
        FROM ai_usage_ledger AS spend
        WHERE spend.user_id = ${user}
            AND (spend.operation_id LIKE 'interview:' || interview.id::text || ':turn:%'
                OR spend.operation_id LIKE 'interview:' || interview.id::text || ':eval:%'
                OR spend.operation_id LIKE 'interview:' || interview.id::text || ':report:%'
                OR spend.operation_id LIKE 'interview:' || interview.id::text || ':live:%'
                OR spend.operation_id LIKE 'interview:' || interview.id::text || ':hint:%')
    ), 0),
    reconciled_at = now()
FROM interviews AS interview
WHERE interview.reservation_ledger_entry_id = ledger.id
    AND interview.user_id = ${user}
    AND ledger.user_id = ${user}
    AND ledger.reservation_status = 'reserved';

DELETE FROM practice_drills WHERE user_id = ${user};
DELETE FROM prep_briefs WHERE user_id = ${user};
DELETE FROM skill_assessments WHERE user_id = ${user};
INSERT INTO coding_solution_views (user_id, career_profile_key, challenge_key, first_viewed_at)
SELECT DISTINCT user_id, career_profile_key, challenge_key, now()
FROM coding_attempts
WHERE user_id = ${user} AND status = 'passed' AND passed_tests = total_tests
ON CONFLICT DO NOTHING;
DELETE FROM rival_challenges WHERE sender_user_id = ${user} OR receiver_user_id = ${user};
DELETE FROM leaderboard_kudos WHERE giver_user_id = ${user};
DELETE FROM leaderboard_follows WHERE follower_user_id = ${user};
DELETE FROM leaderboard_blocks WHERE blocker_user_id = ${user};
DELETE FROM score_events WHERE user_id = ${user};
DELETE FROM leaderboard_name_reports WHERE reporter_user_id = ${user};
DELETE FROM coding_attempts WHERE user_id = ${user};
DELETE FROM learning_recommendation_sources WHERE user_id = ${user};
DELETE FROM learning_recommendations WHERE user_id = ${user};
DELETE FROM learning_plan_items WHERE user_id = ${user};
DELETE FROM study_workspaces WHERE user_id = ${user};
DELETE FROM interview_drill_progress WHERE user_id = ${user};
DELETE FROM interview_drill_drafts WHERE user_id = ${user};
DELETE FROM prep_bank_progress WHERE user_id = ${user};
DELETE FROM project_progress_items WHERE user_id = ${user};
DELETE FROM knowledge_check_attempts WHERE user_id = ${user};
DELETE FROM certificates WHERE user_id = ${user};
DELETE FROM glossary_term_progress WHERE user_id = ${user};
DELETE FROM answer_coach_evaluations WHERE user_id = ${user};
DELETE FROM answer_coach_attempts WHERE user_id = ${user};
DELETE FROM review_completions WHERE user_id = ${user};
DELETE FROM content_reports WHERE user_id = ${user};
DELETE FROM interviews WHERE user_id = ${user};
DELETE FROM job_interview_questions WHERE user_id = ${user};
DELETE FROM job_interviews WHERE user_id = ${user};
DELETE FROM job_descriptions WHERE user_id = ${user};
DELETE FROM resumes WHERE user_id = ${user};
DELETE FROM document_analysis_cache WHERE user_id = ${user};
DELETE FROM user_career_profiles WHERE user_id = ${user};
DELETE FROM user_gemini_api_keys WHERE user_id = ${user};

UPDATE leaderboard_members
SET name_option = 'generated',
    nickname = NULL,
    name_change_window_start = NULL,
    notice_seen_at = NULL,
    name_change_count = 0,
    name_reset_pending = FALSE,
    updated_at = now()
WHERE user_id = ${user};

UPDATE developer_profile
SET display_name = NULL,
    "current_role" = NULL,
    years_experience = NULL,
    default_target_level = NULL,
    updated_at = now()
WHERE user_id = ${user};

UPDATE app_settings
SET theme_preference = 'system',
    monthly_budget_php = 1000,
    default_duration_minutes = 30,
    ai_consent_at = NULL,
    ai_consent_version = NULL,
    ai_consent_withdrawn_at = NULL,
    voice_consent_at = NULL,
    voice_consent_version = NULL,
    voice_consent_withdrawn_at = NULL,
    tour_seen_at = NULL,
    whats_new_seen_id = NULL,
    updated_at = now()
WHERE user_id = ${user};

UPDATE users
SET limited_mode_acknowledged_at = NULL,
    onboarding_completed_at = NULL,
    app_managed_key_enabled = is_legacy_owner,
    updated_at = now()
WHERE id = ${user};`;
}

function buildInterviewTombstoneSql(tombstone, newId) {
  const id = sqlLiteral(tombstone.entityId);
  const user = sqlLiteral(tombstone.userId);
  return `WITH target AS (
    SELECT job_description_version_id, resume_version_id
    FROM interviews
    WHERE id = ${id} AND user_id = ${user}
),
deleted AS (
    DELETE FROM interviews
    WHERE id = ${id} AND user_id = ${user}
    RETURNING id
),
cleared_job_versions AS (
    UPDATE job_description_versions AS version
    SET used_at = NULL
    WHERE version.user_id = ${user}
        AND version.used_at IS NOT NULL
        AND version.id IN (
            SELECT job_description_version_id FROM target WHERE job_description_version_id IS NOT NULL
        )
        AND NOT EXISTS (
            SELECT 1 FROM interviews AS other
            WHERE other.id <> ${id} AND other.user_id = ${user} AND other.job_description_version_id = version.id
        )
),
cleared_resume_versions AS (
    UPDATE resume_versions AS version
    SET used_at = NULL
    WHERE version.user_id = ${user}
        AND version.used_at IS NOT NULL
        AND version.id IN (
            SELECT resume_version_id FROM target WHERE resume_version_id IS NOT NULL
        )
        AND NOT EXISTS (
            SELECT 1 FROM interviews AS other
            WHERE other.id <> ${id} AND other.user_id = ${user} AND other.resume_version_id = version.id
        )
),
${tombstoneCte(tombstone, newId)}
${auditInsert(tombstone, newId)};`;
}

function buildJobDescriptionTombstoneSql(tombstone, newId) {
  const id = sqlLiteral(tombstone.entityId);
  const user = sqlLiteral(tombstone.userId);
  return `WITH target_versions AS (
    SELECT text_hash
    FROM job_description_versions
    WHERE job_description_id = ${id} AND user_id = ${user} AND text_hash IS NOT NULL
),
purged_cache AS (
    DELETE FROM document_analysis_cache
    WHERE user_id = ${user} AND kind = 'job_description'
        AND text_hash IN (SELECT text_hash FROM target_versions)
),
deleted AS (
    DELETE FROM job_descriptions
    WHERE id = ${id} AND user_id = ${user}
    RETURNING id
),
${tombstoneCte(tombstone, newId)}
${auditInsert(tombstone, newId)};`;
}

function buildResumeTombstoneSql(tombstone, newId) {
  const id = sqlLiteral(tombstone.entityId);
  const user = sqlLiteral(tombstone.userId);
  return `WITH target_versions AS (
    SELECT text_hash
    FROM resume_versions
    WHERE resume_id = ${id} AND user_id = ${user} AND text_hash IS NOT NULL
),
purged_cache AS (
    DELETE FROM document_analysis_cache
    WHERE user_id = ${user} AND kind = 'resume'
        AND text_hash IN (SELECT text_hash FROM target_versions)
),
deleted AS (
    DELETE FROM resumes
    WHERE id = ${id} AND user_id = ${user}
    RETURNING id
),
${tombstoneCte(tombstone, newId)}
${auditInsert(tombstone, newId)};`;
}

function buildCertificateTombstoneSql(tombstone, newId) {
  const id = sqlLiteral(tombstone.entityId);
  const user = sqlLiteral(tombstone.userId);
  return `WITH deleted AS (
    DELETE FROM certificates
    WHERE id = ${id} AND user_id = ${user}
    RETURNING id
),
${tombstoneCte(tombstone, newId)}
${auditInsert(tombstone, newId)};`;
}

function buildAccountTombstoneSql(tombstone, newId) {
  const user = sqlLiteral(tombstone.userId);
  return `WITH deleted AS (
    DELETE FROM users
    WHERE id = ${user}
    RETURNING id
),
${tombstoneCte(tombstone, newId)}
${auditInsert(tombstone, newId)};`;
}

export function buildReplaySql(plan, options = {}) {
  const newId = options.newId ?? (() => randomUUID());
  const statements = [];

  if (plan.resetAll) {
    const byUser = new Map();
    for (const tombstone of plan.all) {
      const group = byUser.get(tombstone.userId) ?? [];
      group.push(tombstone);
      byUser.set(tombstone.userId, group);
    }
    for (const [userId, tombstones] of byUser) {
      statements.push(buildAllResetSql(userId));
      for (const tombstone of tombstones) {
        statements.push(buildAllTombstoneSql(tombstone, newId));
      }
    }
  }

  for (const tombstone of plan.individual) {
    switch (tombstone.entityType) {
      case 'interview':
        statements.push(buildInterviewTombstoneSql(tombstone, newId));
        break;
      case 'job_description':
        statements.push(buildJobDescriptionTombstoneSql(tombstone, newId));
        break;
      case 'resume':
        statements.push(buildResumeTombstoneSql(tombstone, newId));
        break;
      case 'certificate':
        statements.push(buildCertificateTombstoneSql(tombstone, newId));
        break;
      case 'account':
        statements.push(buildAccountTombstoneSql(tombstone, newId));
        break;
      default:
        throw new Error('unsupported entityType');
    }
  }

  return statements.length === 0 ? '' : `${statements.join('\n\n')}\n`;
}

export function defaultCommandRunner(command, args, options = {}) {
  const result = spawnSync(command, args, {
    encoding: 'utf8',
    input: options.input,
    stdio: ['pipe', 'pipe', 'pipe'],
    env: options.env ?? process.env,
  });
  if (result.error) {
    return { status: 127, stdout: '', stderr: '' };
  }
  return {
    status: result.status ?? 1,
    stdout: result.stdout ?? '',
    stderr: result.stderr ?? '',
  };
}

function validateEnvironment(env) {
  const missing = REQUIRED_ENV.filter((name) => typeof env[name] !== 'string' || env[name].trim() === '');
  if (missing.length > 0) {
    throw new Error(`missing required environment: ${missing.join(', ')}`);
  }
  return {
    databaseUrl: env.DATABASE_URL,
    accountId: env.R2_ACCOUNT_ID,
    bucket: env.R2_BUCKET,
  };
}

function r2Endpoint(config) {
  return `https://${config.accountId}.r2.cloudflarestorage.com`;
}

function listObjectKeys({ runCommand, awsBin, config, prefix }) {
  const keys = [];
  let token = null;
  for (;;) {
    const args = [
      's3api', 'list-objects-v2',
      '--bucket', config.bucket,
      '--prefix', prefix,
      '--endpoint-url', r2Endpoint(config),
      '--region', 'auto',
      '--output', 'json',
    ];
    if (token !== null) {
      args.push('--continuation-token', token);
    }
    const result = runCommand(awsBin, args, {});
    if (result.status !== 0) {
      throw new Error(`r2 list failed for prefix ${prefix}`);
    }
    let page;
    try {
      page = JSON.parse(result.stdout || '{}');
    } catch {
      throw new Error(`invalid r2 list response for prefix ${prefix}`);
    }
    const contents = Array.isArray(page.Contents) ? page.Contents : [];
    for (const item of contents) {
      if (item === null || typeof item !== 'object' || typeof item.Key !== 'string') {
        throw new Error(`invalid r2 list entry for prefix ${prefix}`);
      }
      keys.push(item.Key);
    }
    const nextToken = page.NextContinuationToken;
    if (typeof nextToken !== 'string' || nextToken.length === 0) {
      break;
    }
    if (nextToken === token) {
      throw new Error(`invalid r2 continuation token for prefix ${prefix}`);
    }
    token = nextToken;
  }
  return keys;
}

function readObject({ runCommand, awsBin, config, key }) {
  const result = runCommand(awsBin, [
    's3', 'cp',
    `s3://${config.bucket}/${key}`,
    '-',
    '--endpoint-url', r2Endpoint(config),
    '--region', 'auto',
    '--only-show-errors',
  ], {});
  if (result.status !== 0) {
    throw new Error(`r2 read failed for ${key}`);
  }
  return result.stdout;
}

function deleteObject({ runCommand, awsBin, config, key }) {
  validateResumeKey(key);
  const result = runCommand(awsBin, [
    's3', 'rm',
    `s3://${config.bucket}/${key}`,
    '--endpoint-url', r2Endpoint(config),
    '--region', 'auto',
    '--only-show-errors',
  ], {});
  if (result.status !== 0) {
    throw new Error(`r2 delete failed for ${key}`);
  }
}

function queryRows({ runCommand, psqlBin, databaseUrl, sql }) {
  const result = runCommand(psqlBin, [
    databaseUrl,
    '--single-transaction',
    '-v', 'ON_ERROR_STOP=1',
    '-At',
    '-c', sql,
  ], {});
  if (result.status !== 0) {
    throw new Error('database query failed');
  }
  return result.stdout
    .split(/\r?\n/)
    .map((line) => line.trim())
    .filter((line) => line.length > 0);
}

function collectResumeKeysToDelete({ plan, runCommand, psqlBin, databaseUrl }) {
  const keys = [];
  const userIds = new Set([
    ...plan.all.map((tombstone) => tombstone.userId),
    ...plan.individual.filter((tombstone) => tombstone.entityType === 'account').map((tombstone) => tombstone.userId),
  ]);
  if (userIds.size > 0) {
    const ids = [...userIds].map(sqlLiteral).join(', ');
    const sql = `SELECT r2_object_key FROM resume_versions WHERE user_id IN (${ids}) ORDER BY r2_object_key;`;
    keys.push(...queryRows({ runCommand, psqlBin, databaseUrl, sql }));
  }
  for (const tombstone of plan.individual) {
    if (tombstone.entityType !== 'resume') {
      continue;
    }
    const sql = `SELECT r2_object_key FROM resume_versions WHERE resume_id = ${sqlLiteral(tombstone.entityId)} AND user_id = ${sqlLiteral(tombstone.userId)} ORDER BY r2_object_key;`;
    keys.push(...queryRows({ runCommand, psqlBin, databaseUrl, sql }));
  }
  const unique = [...new Set(keys)];
  for (const key of unique) {
    validateResumeKey(key);
  }
  return unique.sort(compareText);
}

function resolveReferencedResumeKeys({ plan, dryRun, runCommand, psqlBin, databaseUrl }) {
  if (plan.resetAll && dryRun) {
    return new Set();
  }
  let sql = 'SELECT r2_object_key FROM resume_versions';
  if (dryRun) {
    const resumeIds = plan.individual
      .filter((tombstone) => tombstone.entityType === 'resume')
      .map((tombstone) => sqlLiteral(tombstone.entityId));
    const accountUserIds = plan.individual
      .filter((tombstone) => tombstone.entityType === 'account')
      .map((tombstone) => sqlLiteral(tombstone.userId));
    const filters = [];
    if (resumeIds.length > 0) {
      filters.push(`resume_id NOT IN (${resumeIds.join(', ')})`);
    }
    if (accountUserIds.length > 0) {
      filters.push(`user_id NOT IN (${accountUserIds.join(', ')})`);
    }
    if (filters.length > 0) {
      sql += ` WHERE ${filters.join(' AND ')}`;
    }
  }
  sql += ' ORDER BY r2_object_key;';
  return new Set(queryRows({ runCommand, psqlBin, databaseUrl, sql }));
}

function pruneOrphanResumes({
  plan, args, config, runCommand, awsBin, psqlBin, databaseUrl, out, plannedDeleteKeys,
}) {
  const referenced = resolveReferencedResumeKeys({
    plan,
    dryRun: args.dryRun,
    runCommand,
    psqlBin,
    databaseUrl,
  });
  const objectKeys = listObjectKeys({
    runCommand,
    awsBin,
    config,
    prefix: 'resumes/',
  });
  for (const key of objectKeys) {
    validateResumeKey(key);
  }
  const orphans = [...new Set(objectKeys)]
    .filter((key) => !referenced.has(key) && !plannedDeleteKeys.has(key))
    .sort(compareText);
  for (const key of orphans) {
    if (args.dryRun) {
      out(`plan orphan_delete key=${key}`);
    } else {
      deleteObject({ runCommand, awsBin, config, key });
      out(`orphan_deleted key=${key}`);
    }
  }
  return orphans.length;
}

function formatTombstone(tombstone, prefix) {
  return `${prefix} type=${tombstone.entityType} id=${tombstone.entityId} deleted_at=${tombstone.deletedAt} ledger_key=${tombstone.ledgerKey}`;
}

function countByType(tombstones) {
  const counts = { all: 0, interview: 0, job_description: 0, resume: 0, certificate: 0, account: 0 };
  for (const tombstone of tombstones) {
    counts[tombstone.entityType] += 1;
  }
  return counts;
}

export async function runCli(argv, dependencies = {}) {
  const {
    env = process.env,
    runCommand = defaultCommandRunner,
    stdout = (line) => process.stdout.write(`${line}\n`),
    stderr = (line) => process.stderr.write(`${line}\n`),
    awsBin = 'aws',
    psqlBin = 'psql',
  } = dependencies;
  const out = (line) => stdout(line);
  const err = (line) => stderr(line);

  try {
    const args = parseArgs(argv);
    if (args.help) {
      out(USAGE);
      return 0;
    }
    if (args.backupTimeIso === null) {
      throw new Error('--backup-time is required');
    }

    const config = validateEnvironment(env);
    const ledgerKeys = listObjectKeys({
      runCommand,
      awsBin,
      config,
      prefix: 'deletion-ledger/',
    }).sort(compareText);

    if (ledgerKeys.length === 0 && !args.pruneOrphanResumes) {
      if (args.dryRun) {
        out('dry_run=true');
      }
      out(`replay_result=tombstones=0 reset_all=false dry_run=${args.dryRun}`);
      return 0;
    }

    for (const key of ledgerKeys) {
      validateLedgerKey(key);
    }

    const tombstones = [];
    for (const key of ledgerKeys) {
      const body = readObject({ runCommand, awsBin, config, key });
      let payload;
      try {
        payload = JSON.parse(body);
      } catch {
        throw new Error(`malformed ledger JSON: ${key}`);
      }
      tombstones.push(validateTombstone(payload, key));
    }

    const plan = planReplay({
      tombstones,
      backupTime: args.backupTimeIso,
      dryRun: args.dryRun,
      pruneOrphanResumes: args.pruneOrphanResumes,
    });
    const counts = countByType(plan.all.concat(plan.individual));
    const selectedCount = plan.all.length + plan.individual.length;

    // Success-shaped output is buffered until R2 deletes and the psql transaction succeed,
    // so a failed run never prints a replay_result or completed-replay lines.
    const successLines = [];
    if (args.dryRun) {
      out('dry_run=true');
      out(
        `replay_result=tombstones=${selectedCount} reset_all=${plan.resetAll} all=${counts.all}`
        + ` interviews=${counts.interview} job_descriptions=${counts.job_description} resumes=${counts.resume} certificates=${counts.certificate} accounts=${counts.account} dry_run=true`,
      );
      out(
        `plan reset_all=${plan.resetAll} selected=${selectedCount} all=${counts.all}`
        + ` interviews=${counts.interview} job_descriptions=${counts.job_description} resumes=${counts.resume} certificates=${counts.certificate} accounts=${counts.account}`,
      );
      for (const tombstone of plan.all) {
        out(formatTombstone(tombstone, 'tombstone'));
      }
      for (const tombstone of plan.individual) {
        out(formatTombstone(tombstone, 'tombstone'));
      }
    } else if (selectedCount > 0) {
      successLines.push(
        `replay_result=tombstones=${selectedCount} reset_all=${plan.resetAll} all=${counts.all}`
        + ` interviews=${counts.interview} job_descriptions=${counts.job_description} resumes=${counts.resume} certificates=${counts.certificate} accounts=${counts.account} dry_run=false`,
      );
      for (const tombstone of plan.all) {
        successLines.push(formatTombstone(tombstone, 'replay'));
      }
      for (const tombstone of plan.individual) {
        successLines.push(formatTombstone(tombstone, 'replay'));
      }
    } else {
      out('replay_result=tombstones=0 reset_all=false dry_run=false');
    }

    let plannedResumeKeys = new Set();
    if (selectedCount > 0) {
      const resumeKeys = collectResumeKeysToDelete({
        plan,
        runCommand,
        psqlBin,
        databaseUrl: config.databaseUrl,
      });
      plannedResumeKeys = new Set(resumeKeys);
      for (const key of resumeKeys) {
        if (args.dryRun) {
          out(`plan r2_delete key=${key}`);
        } else {
          deleteObject({ runCommand, awsBin, config, key });
          out(`r2_deleted key=${key}`);
        }
      }

      const sql = buildReplaySql(plan);
      if (!args.dryRun) {
        const result = runCommand(psqlBin, [
          config.databaseUrl,
          '--single-transaction',
          '-v', 'ON_ERROR_STOP=1',
        ], { input: sql });
        if (result.status !== 0) {
          throw new Error('database replay failed');
        }
        for (const line of successLines) {
          out(line);
        }
      }
    }

    if (args.pruneOrphanResumes) {
      pruneOrphanResumes({
        plan,
        args,
        config,
        runCommand,
        awsBin,
        psqlBin,
        databaseUrl: config.databaseUrl,
        out,
        plannedDeleteKeys: plannedResumeKeys,
      });
    }

    return 0;
  } catch (error) {
    const rawMessage = error instanceof Error ? error.message : 'unexpected failure';
    err(`replay_error=${redactSecrets(rawMessage, env)}`);
    return 1;
  }
}

function redactSecrets(message, env) {
  const secrets = [
    env.DATABASE_URL,
    env.R2_ACCOUNT_ID,
    env.AWS_ACCESS_KEY_ID,
    env.AWS_SECRET_ACCESS_KEY,
  ].filter((value) => typeof value === 'string' && value.length > 0);
  if (typeof env.DATABASE_URL === 'string' && env.DATABASE_URL.length > 0) {
    try {
      const parsed = new URL(env.DATABASE_URL);
      if (parsed.password) {
        secrets.push(parsed.password);
      }
    } catch {
      // Non-URL connection strings are redacted whole above.
    }
  }
  let redacted = message;
  for (const secret of secrets) {
    redacted = redacted.split(secret).join('[redacted]');
  }
  return redacted;
}

function isMainModule() {
  const entry = process.argv[1];
  if (!entry) {
    return false;
  }
  try {
    return import.meta.url === pathToFileURL(path.resolve(entry)).href;
  } catch {
    return false;
  }
}

if (isMainModule()) {
  const code = await runCli(process.argv.slice(2));
  process.exitCode = code;
}
