import assert from 'node:assert/strict';
import test from 'node:test';

import {
  buildReplaySql,
  parseArgs,
  planReplay,
  runCli,
  selectTombstones,
  validateLedgerKey,
  validateResumeKey,
  validateTombstone,
} from './replay-tombstones.mjs';

const uuid = (n) => `00000000-0000-4000-8000-${String(n).padStart(12, '0')}`;

const segmentByType = {
  interview: 'interviews',
  job_description: 'job-descriptions',
  resume: 'resumes',
  certificate: 'certificates',
  all: 'all',
  account: 'accounts',
};

const ledgerKeyFor = (type, id, year = '2026', month = '12') =>
  `deletion-ledger/${year}/${month}/${segmentByType[type]}/${id}.json`;

const tombstone = (type, id, deletedAt, key = ledgerKeyFor(type, id)) =>
  validateTombstone({ entityType: type, entityId: id, deletedAt }, key);

const baseEnv = {
  DATABASE_URL: 'postgres://replay:super-secret-password@db.internal.example/neondb?sslmode=require',
  R2_ACCOUNT_ID: 'account-secret-id',
  R2_BUCKET: 'interview-coach-bucket',
  AWS_ACCESS_KEY_ID: 'AKIAsecretkeyid',
  AWS_SECRET_ACCESS_KEY: 'secret-access-key-value',
  AWS_DEFAULT_REGION: 'auto',
};

const secretMarkers = [
  baseEnv.DATABASE_URL,
  'super-secret-password',
  baseEnv.R2_ACCOUNT_ID,
  baseEnv.AWS_ACCESS_KEY_ID,
  baseEnv.AWS_SECRET_ACCESS_KEY,
];

function assertNoSecrets(lines) {
  const text = lines.join('\n');
  for (const marker of secretMarkers) {
    assert.equal(text.includes(marker), false, `output leaked secret marker: ${marker}`);
  }
}

function listResponse(keys, nextToken = null) {
  const body = { Contents: keys.map((Key) => ({ Key })) };
  if (nextToken) {
    body.IsTruncated = true;
    body.NextContinuationToken = nextToken;
  }
  return { status: 0, stdout: JSON.stringify(body), stderr: '' };
}

function createRunner(route) {
  const calls = [];
  const runCommand = (command, args, options = {}) => {
    const call = { command, args: [...args], input: options.input };
    calls.push(call);
    const result = route(call, calls);
    if (result === undefined) {
      throw new Error(`unexpected command: ${command} ${args.join(' ')}`);
    }
    return result;
  };
  return { runCommand, calls };
}

function argValue(args, flag) {
  const index = args.indexOf(flag);
  return index === -1 ? undefined : args[index + 1];
}

function isListCall(call, prefix) {
  return call.command === 'aws'
    && call.args[0] === 's3api'
    && call.args[1] === 'list-objects-v2'
    && argValue(call.args, '--prefix') === prefix;
}

function cpKey(call) {
  if (call.command !== 'aws' || call.args[0] !== 's3' || call.args[1] !== 'cp') {
    return undefined;
  }
  return call.args[2].replace(`s3://${baseEnv.R2_BUCKET}/`, '');
}

function rmKey(call) {
  if (call.command !== 'aws' || call.args[0] !== 's3' || call.args[1] !== 'rm') {
    return undefined;
  }
  return call.args[2].replace(`s3://${baseEnv.R2_BUCKET}/`, '');
}

function isPsqlWrite(call) {
  return call.command === 'psql' && !call.args.includes('-c') && typeof call.input === 'string';
}

function psqlSelectSql(call) {
  if (call.command !== 'psql') {
    return undefined;
  }
  const index = call.args.indexOf('-c');
  return index === -1 ? undefined : call.args[index + 1];
}

async function invoke(argv, runner, env = baseEnv) {
  const stdout = [];
  const stderr = [];
  const code = await runCli(argv, {
    env,
    runCommand: runner.runCommand,
    stdout: (line) => stdout.push(line),
    stderr: (line) => stderr.push(line),
  });
  assertNoSecrets(stdout);
  assertNoSecrets(stderr);
  return { code, stdout, stderr, calls: runner.calls };
}

test('parseArgs requires --backup-time with an explicit UTC offset', () => {
  assert.throws(() => parseArgs([]));
  assert.throws(() => parseArgs(['--dry-run']));
  assert.throws(() => parseArgs(['--backup-time', '2026-12-17T03:00:00']));
  assert.throws(() => parseArgs(['--backup-time', '2026-12-17T03:00:00Z', '--unknown']));
  assert.throws(() => parseArgs(['--backup-time']));
});

test('parseArgs normalizes offset timestamps to UTC', () => {
  const offset = parseArgs(['--backup-time', '2026-12-17T11:00:00+08:00', '--dry-run', '--prune-orphan-resumes']);
  assert.equal(offset.backupTimeIso, '2026-12-17T03:00:00.000Z');
  assert.equal(offset.backupTimeMs, Date.parse('2026-12-17T03:00:00Z'));
  assert.equal(offset.dryRun, true);
  assert.equal(offset.pruneOrphanResumes, true);

  const zulu = parseArgs(['--backup-time=2026-12-17T03:00:00Z']);
  assert.equal(zulu.backupTimeIso, '2026-12-17T03:00:00.000Z');
  assert.equal(zulu.dryRun, false);

  assert.equal(parseArgs(['--help']).help, true);
});

test('validateLedgerKey enforces typed ledger layout', () => {
  const id = uuid(1);
  assert.deepEqual(validateLedgerKey(ledgerKeyFor('interview', id)), {
    key: ledgerKeyFor('interview', id),
    segment: 'interviews',
    entityType: 'interview',
  });
  assert.throws(() => validateLedgerKey(`deletion-ledger/2026/12/interviews/not-a-uuid.json`));
  assert.throws(() => validateLedgerKey(`deletion-ledger/2026/12/unknown/${id}.json`));
  assert.throws(() => validateLedgerKey(`deletion-ledger/2026/12/interviews/${id}.json/extra`));
});

test('validateResumeKey enforces document layout and rejects protected prefixes', () => {
  const resumeId = uuid(1);
  const versionId = uuid(2);
  assert.equal(validateResumeKey(`resumes/${resumeId}/${versionId}.pdf`), `resumes/${resumeId}/${versionId}.pdf`);
  assert.equal(validateResumeKey(`resumes/${resumeId}/${versionId}.docx`), `resumes/${resumeId}/${versionId}.docx`);
  assert.throws(() => validateResumeKey(`resumes/${resumeId}/${versionId}.txt`));
  assert.throws(() => validateResumeKey(`resumes/${resumeId}/nested/${versionId}.pdf`));
  assert.throws(() => validateResumeKey(`backups/postgres/2026/12/20261217T030000Z.dump`));
  assert.throws(() => validateResumeKey(`deletion-ledger/2026/12/resumes/${resumeId}.json`));
});

test('validateTombstone rejects malformed payloads and mismatched keys', () => {
  const id = uuid(1);
  const key = ledgerKeyFor('interview', id);
  const valid = validateTombstone(
    { entityType: 'interview', entityId: id, deletedAt: '2026-12-17T11:00:00.123+08:00' },
    key,
  );
  assert.equal(valid.deletedAt, '2026-12-17T03:00:00.123Z');

  assert.throws(() => validateTombstone(null, key));
  assert.throws(() => validateTombstone([], key));
  assert.throws(() => validateTombstone({ entityType: 'bogus', entityId: id, deletedAt: '2026-12-17T03:00:00Z' }, key));
  assert.throws(() => validateTombstone({ entityType: 'interview', entityId: 'not-a-uuid', deletedAt: '2026-12-17T03:00:00Z' }, key));
  assert.throws(() => validateTombstone({ entityType: 'interview', entityId: id, deletedAt: '2026-12-17T03:00:00' }, key));
  assert.throws(() => validateTombstone({ entityType: 'interview', entityId: id }, key));
  assert.throws(() => validateTombstone(
    { entityType: 'resume', entityId: id, deletedAt: '2026-12-17T03:00:00Z' },
    key,
  ));
});

test('selectTombstones keeps strictly newer instants and separates all tombstones', () => {
  const backupTime = '2026-12-17T03:00:00Z';
  const older = tombstone('interview', uuid(1), '2026-12-17T02:59:59.999Z');
  const equal = tombstone('interview', uuid(2), '2026-12-17T11:00:00+08:00');
  const newerOffset = tombstone('interview', uuid(3), '2026-12-17T11:00:00.001+08:00');
  const all = tombstone('all', uuid(4), '2026-12-18T00:00:00Z');

  const selected = selectTombstones([all, equal, older, newerOffset], backupTime);
  assert.deepEqual(selected.all.map((item) => item.entityId), [uuid(4)]);
  assert.deepEqual(selected.individual.map((item) => item.entityId), [uuid(3)]);
});

test('selectTombstones orders interviews before documents and breaks ties deterministically', () => {
  const sameInstant = '2026-12-18T00:00:00Z';
  const job = tombstone('job_description', uuid(2), sameInstant);
  const resume = tombstone('resume', uuid(3), sameInstant);
  const interviewB = tombstone('interview', uuid(9), sameInstant);
  const interviewA = tombstone('interview', uuid(5), sameInstant);
  const earlierJob = tombstone('job_description', uuid(1), '2026-12-17T05:00:00Z');

  const selected = selectTombstones([resume, job, interviewB, earlierJob, interviewA], '2026-12-17T03:00:00Z');
  assert.deepEqual(selected.individual.map((item) => item.ledgerKey), [
    earlierJob.ledgerKey,
    interviewA.ledgerKey,
    interviewB.ledgerKey,
    job.ledgerKey,
    resume.ledgerKey,
  ]);
});

test('a certificate tombstone validates and sorts after resume and before account', () => {
  const sameInstant = '2026-12-18T00:00:00Z';
  const account = validateTombstone(
    { entityType: 'account', entityId: uuid(1), userId: uuid(1), deletedAt: sameInstant },
    ledgerKeyFor('account', uuid(1)),
  );
  const certificate = tombstone('certificate', uuid(2), sameInstant);
  const resume = tombstone('resume', uuid(3), sameInstant);

  const selected = selectTombstones([account, certificate, resume], '2026-12-17T03:00:00Z');

  assert.equal(certificate.entityType, 'certificate');
  assert.deepEqual(selected.individual.map((item) => item.ledgerKey), [
    resume.ledgerKey,
    certificate.ledgerKey,
    account.ledgerKey,
  ]);
});

test('buildReplaySql deletes a certificate again with its tombstone and audit event', () => {
  const id = uuid(13);
  const sql = buildReplaySql(planReplay({
    tombstones: [tombstone('certificate', id, '2026-12-18T02:00:00Z')],
    backupTime: '2026-12-17T03:00:00Z',
  }), { newId: () => uuid(99) });

  assert.match(sql, new RegExp(`DELETE FROM certificates\\s+WHERE id = '${id}' AND user_id = '00000000-0000-0000-0000-000000000001'`));
  assert.match(sql, /INSERT INTO deletion_tombstones/);
  assert.match(sql, new RegExp(`'certificate\\.deleted', 'certificate', '${id}'`));
});

test('runCli counts a certificate tombstone in the dry-run and result lines', async () => {
  const certificate = tombstone('certificate', uuid(14), '2026-12-18T00:00:00Z');
  const runner = createRunner((call) => {
    if (isListCall(call, 'deletion-ledger/')) {
      return listResponse([certificate.ledgerKey]);
    }
    if (cpKey(call) === certificate.ledgerKey) {
      return { status: 0, stdout: JSON.stringify({ entityType: 'certificate', entityId: uuid(14), deletedAt: certificate.deletedAt }), stderr: '' };
    }
    if (isPsqlWrite(call)) {
      return { status: 0, stdout: '', stderr: '' };
    }
    return undefined;
  });

  const dryRun = await invoke(['--backup-time', '2026-12-17T03:00:00Z', '--dry-run'], runner);
  const real = await invoke(['--backup-time', '2026-12-17T03:00:00Z'], runner);

  assert.equal(dryRun.code, 0);
  assert.match(dryRun.stdout.join('\n'), /certificates=1 accounts=0 dry_run=true/);
  assert.match(dryRun.stdout.join('\n'), /plan reset_all=false .*certificates=1 accounts=0/);
  assert.equal(real.code, 0);
  assert.match(real.stdout.join('\n'), /certificates=1 accounts=0 dry_run=false/);
});

test('planReplay keeps all tombstones separate and marks resetAll', () => {
  const plan = planReplay({
    tombstones: [
      tombstone('all', uuid(1), '2026-12-18T00:00:00Z'),
      tombstone('interview', uuid(2), '2026-12-18T00:00:00Z'),
    ],
    backupTime: '2026-12-17T03:00:00Z',
    dryRun: true,
    pruneOrphanResumes: true,
  });
  assert.equal(plan.resetAll, true);
  assert.equal(plan.all.length, 1);
  assert.equal(plan.individual.length, 1);
  assert.equal(plan.dryRun, true);
  assert.equal(plan.pruneOrphanResumes, true);
});

test('buildReplaySql resets all data with exact reservation accounting and retained tables', () => {
  const deletedAt = '2026-12-18T01:02:03.456Z';
  const allTombstone = tombstone('all', uuid(1), deletedAt);
  const sql = buildReplaySql(planReplay({
    tombstones: [allTombstone],
    backupTime: '2026-12-17T03:00:00Z',
  }), { newId: () => uuid(99) });

  const releaseStart = sql.indexOf("UPDATE ai_usage_ledger AS ledger");
  assert.notEqual(releaseStart, -1);
  const releaseSql = sql.slice(releaseStart, sql.indexOf('DELETE FROM practice_drills'));
  assert.match(releaseSql, /SET reservation_status = 'released'/);
  assert.match(releaseSql, /actual_cost_php = COALESCE\(/);
  assert.match(releaseSql, /'interview:' \|\| interview\.id::text \|\| ':turn:%'/);
  assert.match(releaseSql, /':eval:%'/);
  assert.match(releaseSql, /':report:%'/);
  assert.match(releaseSql, /':live:%'/);
  assert.match(releaseSql, /':hint:%'/);
  assert.match(releaseSql, /reconciled_at = now\(\)/);
  assert.match(releaseSql, /interview\.reservation_ledger_entry_id = ledger\.id/);
  assert.match(releaseSql, /ledger\.reservation_status = 'reserved'/);

  const legacy = '00000000-0000-0000-0000-000000000001';
  const deleteOrder = [
    `DELETE FROM practice_drills WHERE user_id = '${legacy}';`,
    `DELETE FROM prep_briefs WHERE user_id = '${legacy}';`,
    `DELETE FROM skill_assessments WHERE user_id = '${legacy}';`,
    `DELETE FROM coding_attempts WHERE user_id = '${legacy}';`,
    `DELETE FROM learning_recommendation_sources WHERE user_id = '${legacy}';`,
    `DELETE FROM learning_recommendations WHERE user_id = '${legacy}';`,
    `DELETE FROM study_workspaces WHERE user_id = '${legacy}';`,
    `DELETE FROM interview_drill_progress WHERE user_id = '${legacy}';`,
    `DELETE FROM interview_drill_drafts WHERE user_id = '${legacy}';`,
    `DELETE FROM prep_bank_progress WHERE user_id = '${legacy}';`,
    `DELETE FROM project_progress_items WHERE user_id = '${legacy}';`,
    `DELETE FROM knowledge_check_attempts WHERE user_id = '${legacy}';`,
    `DELETE FROM certificates WHERE user_id = '${legacy}';`,
    `DELETE FROM glossary_term_progress WHERE user_id = '${legacy}';`,
    `DELETE FROM answer_coach_evaluations WHERE user_id = '${legacy}';`,
    `DELETE FROM answer_coach_attempts WHERE user_id = '${legacy}';`,
    `DELETE FROM review_completions WHERE user_id = '${legacy}';`,
    `DELETE FROM content_reports WHERE user_id = '${legacy}';`,
    `DELETE FROM interviews WHERE user_id = '${legacy}';`,
    `DELETE FROM job_interview_questions WHERE user_id = '${legacy}';`,
    `DELETE FROM job_interviews WHERE user_id = '${legacy}';`,
    `DELETE FROM job_descriptions WHERE user_id = '${legacy}';`,
    `DELETE FROM resumes WHERE user_id = '${legacy}';`,
    `DELETE FROM document_analysis_cache WHERE user_id = '${legacy}';`,
  ];
  let previous = -1;
  for (const statement of deleteOrder) {
    const index = sql.indexOf(statement);
    assert.notEqual(index, -1, `missing ${statement}`);
    assert.ok(index > previous, `${statement} out of order`);
    previous = index;
  }

  for (const retained of ['skill_catalog', 'career_profiles', 'audit_events', 'data_protection_keys', 'deletion_tombstones']) {
    assert.equal(sql.includes(`DELETE FROM ${retained}`), false, `must retain ${retained}`);
  }

  assert.match(sql, /UPDATE developer_profile\s+SET display_name = NULL,\s+"current_role" = NULL,\s+years_experience = NULL,\s+default_target_level = NULL,\s+updated_at = now\(\)\s+WHERE user_id = '00000000-0000-0000-0000-000000000001';/);
  assert.match(sql, /UPDATE app_settings\s+SET theme_preference = 'system',\s+monthly_budget_php = 1000,\s+default_duration_minutes = 30,\s+ai_consent_at = NULL,\s+ai_consent_version = NULL,\s+ai_consent_withdrawn_at = NULL,\s+voice_consent_at = NULL,\s+voice_consent_version = NULL,\s+voice_consent_withdrawn_at = NULL,\s+tour_seen_at = NULL,\s+whats_new_seen_id = NULL,\s+updated_at = now\(\)\s+WHERE user_id = '00000000-0000-0000-0000-000000000001';/);

  const views = sql.indexOf('INSERT INTO coding_solution_views');
  assert.notEqual(views, -1);
  assert.ok(views < sql.indexOf(`DELETE FROM coding_attempts WHERE user_id = '${legacy}';`), 'views before attempts');
  assert.match(sql, /WHERE user_id = '00000000-0000-0000-0000-000000000001' AND status = 'passed' AND passed_tests = total_tests\s+ON CONFLICT DO NOTHING;/);
  assert.ok(sql.includes(`DELETE FROM score_events WHERE user_id = '${legacy}';`));
  assert.ok(sql.includes(`DELETE FROM leaderboard_name_reports WHERE reporter_user_id = '${legacy}';`));
  const challenges = sql.indexOf(`DELETE FROM rival_challenges WHERE sender_user_id = '${legacy}' OR receiver_user_id = '${legacy}';`);
  assert.notEqual(challenges, -1);
  assert.ok(challenges < sql.indexOf('DELETE FROM score_events'), 'challenges before score events');
  assert.ok(sql.includes(`DELETE FROM leaderboard_kudos WHERE giver_user_id = '${legacy}';`));
  assert.ok(sql.includes(`DELETE FROM leaderboard_follows WHERE follower_user_id = '${legacy}';`));
  assert.ok(sql.includes(`DELETE FROM leaderboard_blocks WHERE blocker_user_id = '${legacy}';`));
  const member = sql.match(/UPDATE leaderboard_members\s+SET([\s\S]*?)WHERE user_id = '00000000-0000-0000-0000-000000000001';/);
  assert.ok(member, 'member reset');
  assert.match(member[1], /name_option = 'generated'/);
  assert.match(member[1], /notice_seen_at = NULL/);
  assert.match(member[1], /nickname = NULL/);
  assert.match(member[1], /name_change_count = 0/);
  assert.match(member[1], /name_change_window_start = NULL/);
  assert.match(member[1], /name_reset_pending = FALSE/);
  assert.doesNotMatch(member[1], /generated_name|blocked|visible/);
  for (const retained of ['leaderboard_members', 'leaderboard_profile_visibility', 'coding_solution_views']) {
    assert.equal(sql.includes(`DELETE FROM ${retained}`), false, `must retain ${retained}`);
  }

  assert.match(sql, /INSERT INTO deletion_tombstones/);
  assert.match(sql, /ON CONFLICT \(entity_type, entity_id\) DO NOTHING/);
  assert.match(sql, /RETURNING id/);
  assert.match(sql, /WHERE EXISTS \(SELECT 1 FROM tombstone_insert\)/);
  assert.match(sql, /'data\.deleted', 'all', '00000000-0000-4000-8000-000000000001', '\{\}'::jsonb, '2026-12-18T01:02:03\.456Z'::timestamptz/);
  assert.match(sql, /'all', '00000000-0000-4000-8000-000000000001', '2026-12-18T01:02:03\.456Z'::timestamptz/);
});

test('buildReplaySql emits individual interview and document statements', () => {
  const interviewId = uuid(10);
  const jobId = uuid(11);
  const resumeId = uuid(12);
  const deletedAt = '2026-12-18T02:00:00Z';
  const plan = planReplay({
    tombstones: [
      tombstone('interview', interviewId, deletedAt),
      tombstone('job_description', jobId, deletedAt),
      tombstone('resume', resumeId, deletedAt),
    ],
    backupTime: '2026-12-17T03:00:00Z',
  });
  let counter = 100;
  const sql = buildReplaySql(plan, { newId: () => uuid(counter++) });

  assert.match(sql, /DELETE FROM interviews\s+WHERE id = '00000000-0000-4000-8000-000000000010' AND user_id = '00000000-0000-0000-0000-000000000001'/);
  assert.match(sql, /UPDATE job_description_versions AS version\s+SET used_at = NULL/);
  assert.match(sql, /UPDATE resume_versions AS version\s+SET used_at = NULL/);
  assert.match(sql, /other\.job_description_version_id = version\.id/);
  assert.match(sql, /other\.resume_version_id = version\.id/);
  assert.match(sql, /'interview\.deleted', 'interview', '00000000-0000-4000-8000-000000000010'/);

  assert.match(sql, /DELETE FROM document_analysis_cache\s+WHERE user_id = '00000000-0000-0000-0000-000000000001' AND kind = 'job_description'\s+AND text_hash IN \(SELECT text_hash FROM target_versions\)/);
  assert.match(sql, /WHERE job_description_id = '00000000-0000-4000-8000-000000000011'/);
  assert.match(sql, /DELETE FROM job_descriptions\s+WHERE id = '00000000-0000-4000-8000-000000000011' AND user_id = '00000000-0000-0000-0000-000000000001'/);
  assert.match(sql, /'document\.deleted', 'job_description', '00000000-0000-4000-8000-000000000011'/);

  assert.match(sql, /DELETE FROM document_analysis_cache\s+WHERE user_id = '00000000-0000-0000-0000-000000000001' AND kind = 'resume'\s+AND text_hash IN \(SELECT text_hash FROM target_versions\)/);
  assert.match(sql, /WHERE resume_id = '00000000-0000-4000-8000-000000000012'/);
  assert.match(sql, /DELETE FROM resumes\s+WHERE id = '00000000-0000-4000-8000-000000000012' AND user_id = '00000000-0000-0000-0000-000000000001'/);
  assert.match(sql, /'document\.deleted', 'resume', '00000000-0000-4000-8000-000000000012'/);

  assert.equal(sql.includes('DELETE FROM practice_drills WHERE user_id = ' + '00000000-0000-0000-0000-000000000001'), false);
  assert.equal(sql.includes('$1'), false);
});

test('validateTombstone fails closed before SQL is built for unsafe values', () => {
  const key = ledgerKeyFor('interview', uuid(1));
  assert.throws(() => validateTombstone(
    { entityType: 'interview', entityId: `${uuid(1)}'; DROP TABLE interviews; --`, deletedAt: '2026-12-18T00:00:00Z' },
    key,
  ));
  assert.throws(() => validateTombstone(
    { entityType: 'interview', entityId: uuid(1), deletedAt: "2026-12-18T00:00:00Z'; DROP TABLE interviews; --" },
    key,
  ));
  assert.throws(() => validateLedgerKey(`deletion-ledger/2026/12/interviews/${uuid(1)}.json'; --`));
});

test('runCli treats an empty ledger prefix as a successful no-op', async () => {
  const runner = createRunner((call) => {
    if (isListCall(call, 'deletion-ledger/')) {
      return listResponse([]);
    }
    return undefined;
  });

  const result = await invoke(['--backup-time', '2026-12-17T03:00:00Z'], runner);
  assert.equal(result.code, 0);
  assert.equal(result.calls.some((call) => rmKey(call) !== undefined), false);
  assert.equal(result.calls.some((call) => call.command === 'psql'), false);
  assert.match(result.stdout.join('\n'), /replay_result=tombstones=0 reset_all=false dry_run=false/);
});

test('runCli empty ledger dry-run emits the dry_run marker', async () => {
  const runner = createRunner((call) => {
    if (isListCall(call, 'deletion-ledger/')) {
      return listResponse([]);
    }
    return undefined;
  });

  const result = await invoke(['--backup-time', '2026-12-17T03:00:00Z', '--dry-run'], runner);
  assert.equal(result.code, 0);
  assert.ok(result.stdout.includes('dry_run=true'));
  assert.match(result.stdout.join('\n'), /replay_result=tombstones=0 reset_all=false dry_run=true/);
  assert.equal(result.calls.some((call) => rmKey(call) !== undefined), false);
  assert.equal(result.calls.some((call) => call.command === 'psql'), false);
});

test('runCli ignores tombstones older than or equal to the backup time', async () => {
  const older = tombstone('interview', uuid(1), '2026-12-17T02:00:00Z');
  const equal = tombstone('interview', uuid(2), '2026-12-17T11:00:00+08:00');
  const runner = createRunner((call) => {
    if (isListCall(call, 'deletion-ledger/')) {
      return listResponse([older.ledgerKey, equal.ledgerKey]);
    }
    const key = cpKey(call);
    if (key === older.ledgerKey) {
      return { status: 0, stdout: JSON.stringify({ entityType: 'interview', entityId: older.entityId, deletedAt: older.deletedAt }), stderr: '' };
    }
    if (key === equal.ledgerKey) {
      return { status: 0, stdout: JSON.stringify({ entityType: 'interview', entityId: equal.entityId, deletedAt: '2026-12-17T03:00:00.000+00:00' }), stderr: '' };
    }
    return undefined;
  });

  const result = await invoke(['--backup-time', '2026-12-17T03:00:00Z'], runner);
  assert.equal(result.code, 0);
  assert.equal(result.calls.some((call) => rmKey(call) !== undefined), false);
  assert.equal(result.calls.some((call) => call.command === 'psql'), false);
});

test('runCli fails before any write on malformed ledger data and invalid keys', async () => {
  const invalidKey = 'deletion-ledger/2026/12/not-a-segment/00000000-0000-4000-8000-000000000001.json';
  const invalidKeyRunner = createRunner((call) => {
    if (isListCall(call, 'deletion-ledger/')) {
      return listResponse([invalidKey]);
    }
    return undefined;
  });
  const first = await invoke(['--backup-time', '2026-12-17T03:00:00Z'], invalidKeyRunner);
  assert.equal(first.code, 1);
  assert.equal(first.calls.some((call) => call.command === 'psql'), false);
  assert.equal(first.calls.some((call) => rmKey(call) !== undefined), false);

  const goodKey = ledgerKeyFor('interview', uuid(1));
  const malformedRunner = createRunner((call) => {
    if (isListCall(call, 'deletion-ledger/')) {
      return listResponse([goodKey]);
    }
    if (cpKey(call) === goodKey) {
      return { status: 0, stdout: '{not-json', stderr: '' };
    }
    return undefined;
  });
  const second = await invoke(['--backup-time', '2026-12-17T03:00:00Z'], malformedRunner);
  assert.equal(second.code, 1);
  assert.equal(second.calls.some((call) => call.command === 'psql'), false);
  assert.equal(second.calls.some((call) => rmKey(call) !== undefined), false);
});

test('runCli fails on missing required environment without leaking values', async () => {
  const runner = createRunner(() => undefined);
  const env = { ...baseEnv };
  delete env.R2_BUCKET;
  const result = await invoke(['--backup-time', '2026-12-17T03:00:00Z'], runner, env);
  assert.equal(result.code, 1);
  assert.equal(result.calls.length, 0);
  assert.match(result.stderr.join('\n'), /R2_BUCKET/);
});

test('runCli dry-run performs only reads and reports the plan without secrets', async () => {
  const interviewId = uuid(1);
  const resumeId = uuid(2);
  const resumeVersionKey = `resumes/${resumeId}/${uuid(3)}.pdf`;
  const interview = tombstone('interview', interviewId, '2026-12-18T00:00:00Z');
  const resume = tombstone('resume', resumeId, '2026-12-18T00:00:01Z');

  const runner = createRunner((call) => {
    if (isListCall(call, 'deletion-ledger/')) {
      return listResponse([interview.ledgerKey, resume.ledgerKey]);
    }
    const key = cpKey(call);
    if (key === interview.ledgerKey) {
      return { status: 0, stdout: JSON.stringify({ entityType: 'interview', entityId: interviewId, deletedAt: interview.deletedAt }), stderr: '' };
    }
    if (key === resume.ledgerKey) {
      return { status: 0, stdout: JSON.stringify({ entityType: 'resume', entityId: resumeId, deletedAt: resume.deletedAt }), stderr: '' };
    }
    const select = psqlSelectSql(call);
    if (select && select.includes(`WHERE resume_id = '${resumeId}'`)) {
      return { status: 0, stdout: `${resumeVersionKey}\n`, stderr: '' };
    }
    return undefined;
  });

  const result = await invoke(['--backup-time', '2026-12-17T03:00:00Z', '--dry-run'], runner);
  assert.equal(result.code, 0);
  assert.equal(result.calls.some((call) => rmKey(call) !== undefined), false);
  assert.equal(result.calls.some((call) => isPsqlWrite(call)), false);
  const output = result.stdout.join('\n');
  assert.match(output, /dry_run=true/);
  assert.match(output, /replay_result=tombstones=2 reset_all=false all=0 interviews=1 job_descriptions=0 resumes=1 certificates=0 accounts=0 dry_run=true/);
  assert.match(output, /interview/);
  assert.match(output, new RegExp(interviewId));
  assert.match(output, new RegExp(resumeVersionKey.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')));
  assert.match(output, /r2_delete key=/);
});

test('runCli deletes resume R2 objects before the database transaction', async () => {
  const resumeId = uuid(1);
  const resumeKey = `resumes/${resumeId}/${uuid(2)}.docx`;
  const resume = tombstone('resume', resumeId, '2026-12-18T00:00:00Z');

  const runner = createRunner((call) => {
    if (isListCall(call, 'deletion-ledger/')) {
      return listResponse([resume.ledgerKey]);
    }
    if (cpKey(call) === resume.ledgerKey) {
      return { status: 0, stdout: JSON.stringify({ entityType: 'resume', entityId: resumeId, deletedAt: resume.deletedAt }), stderr: '' };
    }
    const select = psqlSelectSql(call);
    if (select && select.includes('FROM resume_versions')) {
      return { status: 0, stdout: `${resumeKey}\n`, stderr: '' };
    }
    if (rmKey(call) === resumeKey) {
      return { status: 0, stdout: '', stderr: '' };
    }
    if (isPsqlWrite(call)) {
      return { status: 0, stdout: '', stderr: '' };
    }
    return undefined;
  });

  const result = await invoke(['--backup-time', '2026-12-17T03:00:00Z'], runner);
  assert.equal(result.code, 0);
  const rmIndex = result.calls.findIndex((call) => rmKey(call) === resumeKey);
  const writeIndex = result.calls.findIndex((call) => isPsqlWrite(call));
  assert.notEqual(rmIndex, -1);
  assert.notEqual(writeIndex, -1);
  assert.ok(rmIndex < writeIndex, 'R2 delete must happen before psql write');
  const write = result.calls[writeIndex];
  assert.ok(write.args.includes('--single-transaction'));
  assert.ok(write.args.includes('ON_ERROR_STOP=1'));
  assert.match(write.input, /ON CONFLICT \(entity_type, entity_id\) DO NOTHING/);
  assert.match(write.input, /'document\.deleted', 'resume'/);
});

test('runCli leaves the database untouched when resume R2 deletion fails', async () => {
  const resumeId = uuid(1);
  const resumeKey = `resumes/${resumeId}/${uuid(2)}.pdf`;
  const resume = tombstone('resume', resumeId, '2026-12-18T00:00:00Z');

  const runner = createRunner((call) => {
    if (isListCall(call, 'deletion-ledger/')) {
      return listResponse([resume.ledgerKey]);
    }
    if (cpKey(call) === resume.ledgerKey) {
      return { status: 0, stdout: JSON.stringify({ entityType: 'resume', entityId: resumeId, deletedAt: resume.deletedAt }), stderr: '' };
    }
    const select = psqlSelectSql(call);
    if (select && select.includes('FROM resume_versions')) {
      return { status: 0, stdout: `${resumeKey}\n`, stderr: '' };
    }
    if (rmKey(call) === resumeKey) {
      return { status: 1, stdout: '', stderr: 'delete failed with secret details' };
    }
    if (isPsqlWrite(call)) {
      return { status: 0, stdout: '', stderr: '' };
    }
    return undefined;
  });

  const result = await invoke(['--backup-time', '2026-12-17T03:00:00Z'], runner);
  assert.equal(result.code, 1);
  assert.equal(result.calls.some((call) => isPsqlWrite(call)), false);
  assert.equal(result.stdout.some((line) => line.startsWith('replay_result=')), false);
  assert.equal(result.stdout.some((line) => line.startsWith('replay ')), false);
  assertNoSecrets(result.stdout.concat(result.stderr));
});

function assertNoReplaySuccessLines(lines) {
  assert.equal(lines.some((line) => line.startsWith('replay_result=')), false, 'unexpected replay_result before completion');
  assert.equal(lines.some((line) => line.startsWith('replay ')), false, 'unexpected replay lines before completion');
}

test('runCli prints no replay success output when the database replay fails', async () => {
  const resumeId = uuid(1);
  const resumeKey = `resumes/${resumeId}/${uuid(2)}.pdf`;
  const resume = tombstone('resume', resumeId, '2026-12-18T00:00:00Z');

  const runner = createRunner((call) => {
    if (isListCall(call, 'deletion-ledger/')) {
      return listResponse([resume.ledgerKey]);
    }
    if (cpKey(call) === resume.ledgerKey) {
      return { status: 0, stdout: JSON.stringify({ entityType: 'resume', entityId: resumeId, deletedAt: resume.deletedAt }), stderr: '' };
    }
    const select = psqlSelectSql(call);
    if (select && select.includes('FROM resume_versions')) {
      return { status: 0, stdout: `${resumeKey}\n`, stderr: '' };
    }
    if (rmKey(call) === resumeKey) {
      return { status: 0, stdout: '', stderr: '' };
    }
    if (isPsqlWrite(call)) {
      return { status: 1, stdout: '', stderr: 'transaction failed' };
    }
    return undefined;
  });

  const result = await invoke(['--backup-time', '2026-12-17T03:00:00Z'], runner);
  assert.equal(result.code, 1);
  assert.match(result.stderr.join('\n'), /replay_error=database replay failed/);
  assertNoReplaySuccessLines(result.stdout);
});

test('runCli prints replay success output only after the database transaction succeeds', async () => {
  const resumeId = uuid(1);
  const resumeKey = `resumes/${resumeId}/${uuid(2)}.pdf`;
  const resume = tombstone('resume', resumeId, '2026-12-18T00:00:00Z');
  let psqlCompleted = false;

  const runner = createRunner((call) => {
    if (isListCall(call, 'deletion-ledger/')) {
      return listResponse([resume.ledgerKey]);
    }
    if (cpKey(call) === resume.ledgerKey) {
      return { status: 0, stdout: JSON.stringify({ entityType: 'resume', entityId: resumeId, deletedAt: resume.deletedAt }), stderr: '' };
    }
    const select = psqlSelectSql(call);
    if (select && select.includes('FROM resume_versions')) {
      return { status: 0, stdout: `${resumeKey}\n`, stderr: '' };
    }
    if (rmKey(call) === resumeKey) {
      return { status: 0, stdout: '', stderr: '' };
    }
    if (isPsqlWrite(call)) {
      psqlCompleted = true;
      return { status: 0, stdout: '', stderr: '' };
    }
    return undefined;
  });

  const emitted = [];
  const code = await runCli(['--backup-time', '2026-12-17T03:00:00Z'], {
    env: baseEnv,
    runCommand: runner.runCommand,
    stdout: (line) => emitted.push({ line, psqlCompleted }),
    stderr: () => {},
  });
  assert.equal(code, 0);
  const replayLines = emitted.filter(({ line }) => line.startsWith('replay_result=') || line.startsWith('replay '));
  assert.equal(replayLines.length, 2);
  assert.ok(replayLines.every(({ psqlCompleted: done }) => done), 'replay success output emitted before psql completed');
  const output = emitted.map(({ line }) => line).join('\n');
  assert.match(output, /replay_result=tombstones=1 reset_all=false all=0 interviews=0 job_descriptions=0 resumes=1 certificates=0 accounts=0 dry_run=false/);
  assert.match(output, /replay type=resume/);
  assert.match(output, /r2_deleted key=/);
});

test('runCli rejects unexpected resume keys and protected prefixes before deleting', async () => {
  for (const badKey of [
    `backups/postgres/2026/12/20261217T030000Z.dump`,
    `deletion-ledger/2026/12/resumes/${uuid(1)}.json`,
    `resumes/${uuid(1)}/unexpected.txt`,
  ]) {
    const resumeId = uuid(1);
    const resume = tombstone('resume', resumeId, '2026-12-18T00:00:00Z');
    const runner = createRunner((call) => {
      if (isListCall(call, 'deletion-ledger/')) {
        return listResponse([resume.ledgerKey]);
      }
      if (cpKey(call) === resume.ledgerKey) {
        return { status: 0, stdout: JSON.stringify({ entityType: 'resume', entityId: resumeId, deletedAt: resume.deletedAt }), stderr: '' };
      }
      const select = psqlSelectSql(call);
      if (select && select.includes('FROM resume_versions')) {
        return { status: 0, stdout: `${badKey}\n`, stderr: '' };
      }
      if (rmKey(call) !== undefined) {
        return { status: 0, stdout: '', stderr: '' };
      }
      if (isPsqlWrite(call)) {
        return { status: 0, stdout: '', stderr: '' };
      }
      return undefined;
    });

    const result = await invoke(['--backup-time', '2026-12-17T03:00:00Z'], runner);
    assert.equal(result.code, 1, `expected failure for ${badKey}`);
    assert.equal(result.calls.some((call) => rmKey(call) !== undefined), false);
    assert.equal(result.calls.some((call) => isPsqlWrite(call)), false);
  }
});

test('runCli all tombstone deletes every resume object before the reset transaction', async () => {
  const resumeId = uuid(1);
  const resumeKey = `resumes/${resumeId}/${uuid(2)}.pdf`;
  const all = tombstone('all', uuid(9), '2026-12-18T00:00:00Z');

  const runner = createRunner((call) => {
    if (isListCall(call, 'deletion-ledger/')) {
      return listResponse([all.ledgerKey]);
    }
    if (cpKey(call) === all.ledgerKey) {
      return { status: 0, stdout: JSON.stringify({ entityType: 'all', entityId: all.entityId, deletedAt: all.deletedAt }), stderr: '' };
    }
    const select = psqlSelectSql(call);
    if (select && select.includes('FROM resume_versions')) {
      return { status: 0, stdout: `${resumeKey}\n`, stderr: '' };
    }
    if (rmKey(call) === resumeKey) {
      return { status: 0, stdout: '', stderr: '' };
    }
    if (isPsqlWrite(call)) {
      return { status: 0, stdout: '', stderr: '' };
    }
    return undefined;
  });

  const result = await invoke(['--backup-time', '2026-12-17T03:00:00Z'], runner);
  assert.equal(result.code, 0);
  const rmIndex = result.calls.findIndex((call) => rmKey(call) === resumeKey);
  const writeIndex = result.calls.findIndex((call) => isPsqlWrite(call));
  assert.notEqual(rmIndex, -1);
  assert.ok(rmIndex < writeIndex);
  const write = result.calls[writeIndex];
  assert.match(write.input, /UPDATE ai_usage_ledger AS ledger/);
  assert.match(write.input, /DELETE FROM interviews WHERE user_id = '00000000-0000-0000-0000-000000000001';/);
  assert.match(write.input, /'data\.deleted', 'all'/);
});

test('runCli injects only validated values into psql arguments', async () => {
  const id = uuid(1);
  const interview = tombstone('interview', id, '2026-12-18T00:00:00Z');
  const runner = createRunner((call) => {
    if (isListCall(call, 'deletion-ledger/')) {
      return listResponse([interview.ledgerKey]);
    }
    if (cpKey(call) === interview.ledgerKey) {
      return { status: 0, stdout: JSON.stringify({ entityType: 'interview', entityId: id, deletedAt: interview.deletedAt }), stderr: '' };
    }
    if (isPsqlWrite(call)) {
      return { status: 0, stdout: '', stderr: '' };
    }
    return undefined;
  });

  const result = await invoke(['--backup-time', '2026-12-17T03:00:00Z'], runner);
  assert.equal(result.code, 0);
  const write = result.calls.find((call) => isPsqlWrite(call));
  assert.equal(write.args[0], baseEnv.DATABASE_URL);
  assert.equal(write.input.includes('now()'), false);
  assert.equal(write.input.includes(interview.deletedAt), true);
  assert.equal(write.input.includes(interview.ledgerKey), true);
});

test('runCli prune-orphan-resumes deletes only unreferenced objects after the database commit', async () => {
  const resumeId = uuid(1);
  const referencedKey = `resumes/${resumeId}/${uuid(2)}.pdf`;
  const orphanKey = `resumes/${uuid(7)}/${uuid(8)}.docx`;
  const interview = tombstone('interview', uuid(3), '2026-12-18T00:00:00Z');

  const runner = createRunner((call) => {
    if (isListCall(call, 'deletion-ledger/')) {
      return listResponse([interview.ledgerKey]);
    }
    if (cpKey(call) === interview.ledgerKey) {
      return { status: 0, stdout: JSON.stringify({ entityType: 'interview', entityId: interview.entityId, deletedAt: interview.deletedAt }), stderr: '' };
    }
    if (isListCall(call, 'resumes/')) {
      return listResponse([referencedKey, orphanKey]);
    }
    const select = psqlSelectSql(call);
    if (select && select.includes('FROM resume_versions')) {
      return { status: 0, stdout: `${referencedKey}\n`, stderr: '' };
    }
    if (rmKey(call) === orphanKey) {
      return { status: 0, stdout: '', stderr: '' };
    }
    if (isPsqlWrite(call)) {
      return { status: 0, stdout: '', stderr: '' };
    }
    return undefined;
  });

  const result = await invoke(['--backup-time', '2026-12-17T03:00:00Z', '--prune-orphan-resumes'], runner);
  assert.equal(result.code, 0);
  const writeIndex = result.calls.findIndex((call) => isPsqlWrite(call));
  const rmOrphanIndex = result.calls.findIndex((call) => rmKey(call) === orphanKey);
  assert.notEqual(writeIndex, -1);
  assert.notEqual(rmOrphanIndex, -1);
  assert.ok(writeIndex < rmOrphanIndex, 'prune must run after the database replay commit');
  assert.equal(result.calls.some((call) => rmKey(call) === referencedKey), false);
  assert.match(result.stdout.join('\n'), /orphan/);
});

test('runCli paginates ledger and resume listings with continuation tokens', async () => {
  const resumeId = uuid(1);
  const page1Key = `resumes/${resumeId}/${uuid(2)}.pdf`;
  const page2Key = `resumes/${uuid(3)}/${uuid(4)}.pdf`;
  const runner = createRunner((call) => {
    if (isListCall(call, 'deletion-ledger/')) {
      if (argValue(call.args, '--continuation-token')) {
        return listResponse([]);
      }
      return listResponse([], 'ledger-page-2');
    }
    if (isListCall(call, 'resumes/')) {
      if (argValue(call.args, '--continuation-token') === 'page-2') {
        return listResponse([page2Key]);
      }
      return listResponse([page1Key], 'page-2');
    }
    const select = psqlSelectSql(call);
    if (select && select.includes('FROM resume_versions')) {
      return { status: 0, stdout: '', stderr: '' };
    }
    if (rmKey(call) === page1Key || rmKey(call) === page2Key) {
      return { status: 0, stdout: '', stderr: '' };
    }
    return undefined;
  });

  const result = await invoke(['--backup-time', '2026-12-17T03:00:00Z', '--prune-orphan-resumes'], runner);
  assert.equal(result.code, 0);
  const ledgerTokens = result.calls
    .filter((call) => isListCall(call, 'deletion-ledger/'))
    .map((call) => argValue(call.args, '--continuation-token'));
  assert.deepEqual(ledgerTokens, [undefined, 'ledger-page-2']);
  const resumeTokens = result.calls
    .filter((call) => isListCall(call, 'resumes/'))
    .map((call) => argValue(call.args, '--continuation-token'));
  assert.deepEqual(resumeTokens, [undefined, 'page-2']);
  assert.equal(result.calls.some((call) => rmKey(call) === page1Key), true);
  assert.equal(result.calls.some((call) => rmKey(call) === page2Key), true);
});

test('runCli prune dry-run reports orphans using projected references without deleting', async () => {
  const resumeId = uuid(1);
  const deletedKey = `resumes/${resumeId}/${uuid(2)}.pdf`;
  const orphanKey = `resumes/${uuid(7)}/${uuid(8)}.pdf`;
  const resume = tombstone('resume', resumeId, '2026-12-18T00:00:00Z');
  let projectedSelect;

  const runner = createRunner((call) => {
    if (isListCall(call, 'deletion-ledger/')) {
      return listResponse([resume.ledgerKey]);
    }
    if (cpKey(call) === resume.ledgerKey) {
      return { status: 0, stdout: JSON.stringify({ entityType: 'resume', entityId: resumeId, deletedAt: resume.deletedAt }), stderr: '' };
    }
    const select = psqlSelectSql(call);
    if (select && select.includes('WHERE resume_id =') && !select.includes('NOT IN')) {
      return { status: 0, stdout: `${deletedKey}\n`, stderr: '' };
    }
    if (select && select.includes('FROM resume_versions') && select.includes('NOT IN')) {
      projectedSelect = select;
      return { status: 0, stdout: '', stderr: '' };
    }
    if (isListCall(call, 'resumes/')) {
      return listResponse([deletedKey, orphanKey]);
    }
    return undefined;
  });

  const result = await invoke(['--backup-time', '2026-12-17T03:00:00Z', '--dry-run', '--prune-orphan-resumes'], runner);
  assert.equal(result.code, 0);
  assert.ok(projectedSelect, 'dry-run must query projected references');
  assert.match(projectedSelect, new RegExp(`resume_id NOT IN \\('${resumeId}'\\)`));
  assert.equal(result.calls.some((call) => rmKey(call) !== undefined), false);
  assert.equal(result.calls.some((call) => isPsqlWrite(call)), false);
  const output = result.stdout.join('\n');
  assert.match(output, /orphan_delete/);
  assert.match(output, new RegExp(orphanKey.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')));
  assert.equal(output.includes(`orphan_delete key=${deletedKey}`), false);
});

test('runCli prune rejects unexpected resumes/ keys before any delete', async () => {
  const unexpectedKey = 'resumes/not-a-layout.pdf';
  const runner = createRunner((call) => {
    if (isListCall(call, 'deletion-ledger/')) {
      return listResponse([]);
    }
    const select = psqlSelectSql(call);
    if (select && select.includes('FROM resume_versions')) {
      return { status: 0, stdout: '', stderr: '' };
    }
    if (isListCall(call, 'resumes/')) {
      return listResponse([unexpectedKey]);
    }
    if (rmKey(call) !== undefined) {
      return { status: 0, stdout: '', stderr: '' };
    }
    return undefined;
  });

  const result = await invoke(['--backup-time', '2026-12-17T03:00:00Z', '--prune-orphan-resumes'], runner);
  assert.equal(result.code, 1);
  assert.equal(result.calls.some((call) => rmKey(call) !== undefined), false);
});

test('runCli prune exits non-zero when an R2 delete fails', async () => {
  const resumeId = uuid(1);
  const orphanKey = `resumes/${resumeId}/${uuid(2)}.pdf`;
  const runner = createRunner((call) => {
    if (isListCall(call, 'deletion-ledger/')) {
      return listResponse([]);
    }
    if (isListCall(call, 'resumes/')) {
      return listResponse([orphanKey]);
    }
    const select = psqlSelectSql(call);
    if (select && select.includes('FROM resume_versions')) {
      return { status: 0, stdout: '', stderr: '' };
    }
    if (rmKey(call) === orphanKey) {
      return { status: 1, stdout: '', stderr: 'rm failed' };
    }
    return undefined;
  });

  const result = await invoke(['--backup-time', '2026-12-17T03:00:00Z', '--prune-orphan-resumes'], runner);
  assert.equal(result.code, 1);
});

test('runCli prints help without requiring environment', async () => {
  const runner = createRunner(() => undefined);
  const result = await invoke(['--help'], runner, {});
  assert.equal(result.code, 0);
  assert.match(result.stdout.join('\n'), /--backup-time/);
  assert.equal(result.calls.length, 0);
});

test('runCli rejects malformed environment and invalid args without calling commands', async () => {
  const runner = createRunner(() => undefined);
  const noTime = await invoke([], runner);
  assert.equal(noTime.code, 1);
  assert.equal(noTime.calls.length, 0);

  const badTime = await invoke(['--backup-time', '2026-12-17 03:00'], runner);
  assert.equal(badTime.code, 1);
  assert.equal(badTime.calls.length, 0);
});

