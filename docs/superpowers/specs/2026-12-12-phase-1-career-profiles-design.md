# Phase 1 · Piece 2 — Career Profiles + seed content

**Tier:** Full · **Status:** reviewed (8/10, round 2/3) · **Branch:** phase-1-career-profiles (from main)

Part of [Phase 1 decomposition](./2026-12-10-phase-1-decomposition.md), building on [Piece 1 — Foundation](./2026-12-10-phase-1-foundation-design.md) (shipped on `main`). This piece adds versioned, data-driven Career Profiles: the schema, a validating publisher, the seed content for `dotnet-backend-engineer` and `ai-engineer`, a read-only API, and the Developer Profile's default Career Profile selector. Product and domain context: `docs/CAREER_PROFILE_FRAMEWORK.md`, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql` (reference, not authoritative: EF migrations are), `docs/API_SPEC.md` §4, `docs/AI_INTERVIEWER_GUIDELINES.md` §7, `GLOSSARY.md`, `docs/DECISION_LOG.md` (D-029, D-030, D-031, D-034, D-036, D-047).

## Existing state

Piece 1 is live in production with one migration (`InitialFoundation`). No Career Profile tables exist. `developer_profile.default_career_profile_key` exists (varchar 80, nullable, unvalidated) and is always null because the Settings selector is disabled ("Career Profiles arrive in a later update."). The deploy workflow (`.github/workflows/deploy.yml`) applies migrations with an EF migration bundle over `NEON_DIRECT_CONNECTION`, then deploys the API to Cloud Run (`min-instances 0`, `max-instances 1`), then the Worker. The new migration adds tables only; rolling it back before any profile is published means dropping those tables. Once an Interview (piece 4) snapshots a published version, that version is permanent.

## Vocabulary

Terms from `GLOSSARY.md`: Career Profile, Rubric, Target Level, Developer Profile. Terms this spec uses and defines here:

- **Career Profile version**: one immutable, published configuration of a Career Profile (`v1`, `v2`, …).
- **Competency group**: one of a Career Profile's weighted parent areas from `CAREER_PROFILE_FRAMEWORK.md` §3; stored as a competency's `category`.
- **Competency**: a stable, profile-namespaced unit of coverage (e.g. `dotnet.async-concurrency`) with a coverage weight, level expectations, skills and scenario seeds.
- **Skill**: an entry in the shared skill catalogue (e.g. `sql-indexing`), mapped explicitly to competencies.
- **Scenario Seed** (glossary): a short situation the interviewer adapts into a question for a competency.
- **Seed content**: the committed JSON files under `content/career-profiles/`.
- **Publisher**: the console mode that validates seed content and writes new Career Profile versions.

## Requirements

### Seed content files

- **R1** Seed content lives in the repo under `content/career-profiles/`:
  - `skills.json`: the shared skill catalogue, an array of `{ key, displayName, category }`.
  - `<profile-key>/v<N>.json`: one file per Career Profile version.
- **R2** A version file has this shape (field names exact; all fields required unless marked optional):
  ```
  {
    "profileKey": "ai-engineer",
    "displayName": "AI Engineer",
    "description": "<one or two sentences>",
    "version": 1,
    "changeNotes": "<text>",                      // optional
    "codingCapabilities": [ { "language": "csharp", "editorMode": "static-review", "staticReview": true, "execution": false } ],
    "questionTypeMix": {
      "junior":    { "concept": 0.40, "scenarioDesign": 0.20, "diagnoseDebug": 0.25, "codeReading": 0.15 },
      "mid":       { ... }, "senior": { ... }, "architect": { ... }
    },
    "competencies": [
      {
        "key": "ai.rag-chunking-embedding",
        "category": "RAG, embeddings, and retrieval systems",
        "displayName": "<text>",
        "description": "<text>",
        "coverageWeight": 0.07,
        "levelExpectations": { "junior": "<text>", "mid": "<text>", "senior": "<text>", "architect": "<text>" },
        "skills": [ { "key": "embeddings", "relevance": 1.0 } ],
        "scenarioSeeds": [ "<text>", "<text>" ]
      }
    ],
    "rubric": {
      "rubricVersion": "1",
      "dimensions": [
        {
          "key": "technical_accuracy",
          "displayName": "Technical Accuracy",
          "weight": 0.35,
          "evidenceRequirement": "<text>",
          "anchors": { "1-2": "<text>", "3-4": "<text>", "5-6": "<text>", "7-8": "<text>", "9-10": "<text>" }
        }
      ]
    }
  }
  ```
  Level keys match the Developer Profile's Target Level values (`junior`, `mid`, `senior`, `architect`); `ai_assessed` has no expectations of its own. Question type keys are exactly `concept`, `scenarioDesign`, `diagnoseDebug`, `codeReading`.
- **R3** The two v1 files, `dotnet-backend-engineer/v1.json` and `ai-engineer/v1.json`, and `skills.json` are the content the owner reviewed and approved with this spec (D-036). Each v1 file:
  - uses the competency groups and group weights of `CAREER_PROFILE_FRAMEWORK.md` §3 as `category` values; the competencies of a group have coverage weights summing to that group's weight;
  - has about 3 competencies per group (2–4 allowed), each with 3–5 skills and 2–3 scenario seeds;
  - has a Rubric with `rubricVersion` `"1"` and the five dimensions of `AI_INTERVIEWER_GUIDELINES.md` §7 with keys `technical_accuracy` (0.35), `depth_of_knowledge` (0.25), `communication_clarity` (0.20), `confidence_delivery` (0.10), `practical_application` (0.10);
  - words anchors relative to the Target Level's expectations ("for the Target Level, …"). Technical Accuracy, Depth of Knowledge and Practical Application wording is profile-specific; Communication & Clarity and Confidence & Delivery wording is identical in both files;
  - `dotnet-backend-engineer` has the C# static-review coding capability shown in R2; `ai-engineer` has `codingCapabilities: []`.

### Validation

- **R4** A validator checks one version file together with `skills.json` and reports every violation found (not just the first), each with a JSON path and a message. A file is valid only if all of these hold:
  1. It matches the R2 shape: every required field present with the right type, and no unknown fields.
  2. `profileKey` is lowercase kebab-case, max 80 characters, and equals the file's directory name; `version` equals the `N` in the file name and is ≥ 1.
  3. Competency keys are unique within the file, start with the profile's prefix (`dotnet.` for `dotnet-backend-engineer`, `ai.` for `ai-engineer`; the prefix is the part of `profileKey` before the first `-`), are lowercase with `.` and `-` only, and are max 120 characters.
  4. Every `coverageWeight` is in (0, 1], and the competencies' weights sum to 1.0 within ±0.00001.
  5. Every competency has non-empty text for all four `levelExpectations`, at least 1 skill, at least 1 scenario seed, and no skill key twice; every `relevance` is in (0, 1].
  6. Every skill key a competency references exists in `skills.json`. Skill keys in `skills.json` are unique, lowercase kebab-case, max 120 characters.
  7. `questionTypeMix` has all four levels, each with all four types, each share in [0, 1], summing to 1.0 within ±0.00001.
  8. Rubric dimension keys are unique; every weight is in (0, 1]; weights sum to 1.0 within ±0.00001; every dimension has non-empty `evidenceRequirement` and all five anchor bands.
  9. `rubricVersion` is a non-empty string, max 40 characters.
  10. Every `coverageWeight`, `relevance`, question-type share and dimension `weight` has at most 5 decimal places (they are stored as `numeric(6,5)`).
  11. Text lengths: every `displayName` (profile, competency, skill, dimension) max 160 characters; every `category` max 120; every other string non-empty with no maximum (stored as `text`).
  12. `codingCapabilities` entries have `language` = `csharp`, `editorMode` = `static-review`, `staticReview` = `true` and `execution` = `false`; nothing else is allowed in this piece (CAREER_PROFILE_FRAMEWORK §8: no execution, no Python editor).
- **R5** A test runs the validator over every file in `content/career-profiles/`, so CI fails on invalid seed content.

### Schema

- **R6** One new EF Core migration adds these tables (names snake_case, as piece 1's naming convention produces). `display_name` columns are varchar 160, `category` columns varchar 120, descriptions and other prose `text`:
  - `career_profiles`: `id`, `profile_key` (unique, varchar 80), `display_name`, `description`, `lifecycle_status` (`planned` | `active` | `retired`, check constraint), `current_version_number` (int, null until first publish), `created_at`, `updated_at`.
  - `career_profile_versions`: `id`, `career_profile_id` (FK, restrict), `version_number`, `status` (`published` | `retired`, check constraint), `display_name`, `description`, `question_blueprint` (jsonb: the `questionTypeMix`), `rubric_definition` (jsonb: the `rubric` object), `rubric_version` (varchar 40), `coding_capabilities` (jsonb), `change_notes` (nullable), `content_hash` (varchar 64), `published_at`, `created_at`; unique `(career_profile_id, version_number)` and unique `(id, career_profile_id)` for piece 4's composite FK.
  - `career_competencies`: `id`, `competency_key` (unique, varchar 120), `display_name`, `category`, `description`, `created_at`.
  - `profile_competencies`: `id`, `career_profile_version_id` (FK, restrict), `competency_id` (FK, restrict), `sort_order`, `coverage_weight` (numeric(6,5), check 0–1), `level_expectations` (jsonb), `scenario_seeds` (jsonb); unique `(career_profile_version_id, competency_id)`; index `(career_profile_version_id, sort_order)`.
  - `skill_catalog`: `id`, `skill_key` (unique, varchar 120), `display_name`, `category`, `origin` (`predefined` | `ai_discovered` | `user_added`, check constraint), `status` (`active` | `merged` | `archived`, check constraint, default `active`), `created_at`.
  - `profile_competency_skills`: `profile_competency_id` (FK, cascade from its profile competency only), `skill_id` (FK, restrict), `relevance_weight` (numeric(6,5), check 0–1); primary key `(profile_competency_id, skill_id)`.

  A version's Display name and description are copied onto the version row, so a published version never depends on mutable catalogue text.
- **R7** `docs/DATABASE_SCHEMA.md` §2–3 and `docs/database/schema.sql` are updated to match R6, including the move of skill mappings from `competency_skills` (per competency) to `profile_competency_skills` (per profile version).

### Publisher

- **R8** Running the API with `publish-career-profiles --content <dir>` (with the connection string from `ConnectionStrings__Postgres`, as the migration bundle gets it from `--connection`; the exact flag is a plan detail) runs the publisher and exits without starting the web host: exit code 0 on success, non-zero on any failure, with every violation written to stderr. It needs no Google, Gemini, R2 or Data Protection config.
- **R9** The publisher validates every version file first (R4), then applies R10–R12 to all files in one database transaction. If any file is invalid or any R10–R12 check fails, it rolls back, so the database is left exactly as it was, and fails.
- **R10** For each version file, in ascending `(profileKey, version)` order:
  - **Skills**: every skill the file references is inserted into `skill_catalog` with `origin = predefined` if its key doesn't exist. If the key exists with a different `displayName` or `category`, the publisher fails.
  - **Competencies**: every competency is inserted into `career_competencies` if its key doesn't exist. If it exists with a different `displayName`, `category` or `description`, the publisher fails.
  - **Profile**: the `career_profiles` row is inserted if missing. `current_version_number` becomes the highest published version in the database after this run; `display_name` and `description` are copied from that version's row; `lifecycle_status` becomes `active`.
  - **Version**: if `(profileKey, version)` doesn't exist, the version row, its `profile_competencies` (with `sort_order` = file order) and their `profile_competency_skills` are inserted with `status = published` and `published_at` = now (UTC, from `TimeProvider`). If it exists and its `content_hash` matches, nothing changes. If the hash differs, the publisher fails: a published version is never edited.
  - **Older content**: a version in the database that has no file in the content directory (for example when an older commit is redeployed) is left alone and is not an error.
  - **Gaps**: a version N > 1 is published only if N − 1 exists (in the database or earlier in this run); otherwise the publisher fails.
- **R11** `content_hash` is the lowercase hex SHA-256 of the version file's JSON parsed into a `JsonNode` and written back with `Utf8JsonWriter` (not indented, `JavaScriptEncoder.UnsafeRelaxedJsonEscaping`), properties in file order and number literals kept as written (`0.40` and `0.4` hash differently). Whitespace and line-ending changes don't count as edits; any other change does.
- **R12** For a version N > 1, compare its `rubric.dimensions` with version N − 1's (from the database's `rubric_definition`, or from the N − 1 file if it is published in the same run) by deep JSON equality: array order significant, object property order ignored, numbers compared by value. If the dimensions differ, `rubricVersion` must differ from N − 1's; if they are equal, `rubricVersion` must equal N − 1's. Otherwise the publisher fails (D-034: the Rubric version changes only when dimensions, weights or anchors change). `rubricVersion` itself is excluded from the comparison. In addition, a `rubricVersion` already used by any earlier version of the same profile is allowed only if the dimensions equal that version's, so one Rubric version label never names two different Rubrics (Comparable Interviews, D-047).
- **R13** Running the publisher twice on the same content is a no-op the second time (exit 0, no rows changed).
- **R14** Failure messages say what to do: a hash mismatch names the file and says to add a new version file instead of editing a published one; a catalogue text mismatch names the key and says to use a new key.

### Deploy

- **R15** The deploy workflow runs the publisher with `NEON_DIRECT_CONNECTION` against `content/career-profiles/` immediately after the migration bundle and before the API deploy. If the publisher fails, the workflow stops and the API and Worker aren't deployed.
- **R16** `docs/DEPLOYMENT_OPERATIONS.md` documents the publish step, how to run it locally against the Neon `dev` branch, and the rule "add `v<N+1>.json`, never edit a published file".

### Read-only API

All three endpoints require sign-in (as piece 1's `/api/v1/*` endpoints do) and return only `active` profiles and their current published version.

- **R17** `GET /api/v1/career-profiles` returns `[{ key, displayName, description, currentVersion }]` for active profiles, ordered by `displayName`.
- **R18** `GET /api/v1/career-profiles/{key}` returns `{ key, displayName, description, currentVersion, publishedAt, codingCapabilities, rubricVersion }`. An unknown or non-active key returns 404 Problem Details with code `CAREER_PROFILE_NOT_FOUND`.
- **R19** `GET /api/v1/career-profiles/{key}/competencies` returns, for the current version:
  ```
  {
    "key", "version", "rubricVersion",
    "competencies": [ { "key", "category", "displayName", "description", "coverageWeight", "levelExpectations", "skills": [ { "key", "displayName", "category" } ] } ],
    "rubricDimensions": [ { "key", "displayName", "weight" } ]
  }
  ```
  in `sort_order`. Scoring anchors, evidence requirements, scenario seeds and the question-type mix are never returned (API_SPEC §1: hidden rubric instructions stay server-side). Same 404 as R18.

### Developer Profile default

- **R20** `PUT /api/v1/developer-profile` accepts `defaultCareerProfileKey` only if it is null, the key of an active Career Profile, or equal to the currently stored value (so saving other fields never fails because a stored key stopped being active); otherwise 400 with a field error on `defaultCareerProfileKey`: "Choose a published Career Profile." This amends piece 1's R20 (max-80 check stays).
- **R21** In Settings › Developer Profile, the "Default Career Profile" selector is enabled and lists the active Career Profiles by display name, plus a "None" option (null). The "Career Profiles arrive in a later update." text is removed. If the stored key is not an active profile, the selector shows an extra selected option "No longer available" whose value is the stored key, so saving without touching the selector sends the stored key back (accepted by R20) and choosing "None" clears it. If loading the list fails, the selector is disabled with "Career Profiles couldn't be loaded.", the rest of the Settings page and form still work, and a save sends the stored `defaultCareerProfileKey` unchanged.

### Tests

- **R22** Each R4 rule has at least one validator unit test with a file that breaks only that rule, asserting the reported path.
- **R23** Publisher integration tests against Postgres (Testcontainers, as piece 1's persistence tests): first publish writes the expected rows; a second run changes nothing (R13); an edited published file fails with the R14 message and leaves the database unchanged; changed catalogue text fails (R10); a v2 with a changed Rubric but the same `rubricVersion` fails (R12); a v2 without a v1 fails; a v3 reusing v1's `rubricVersion` with different dimensions fails (R12); a database version with no file is left alone (R10); an invalid file anywhere writes nothing (R9).
- **R24** API tests: R17–R19 shapes and ordering; 404 for unknown keys; 401 when signed out; the R19 response contains no `anchors`, `evidenceRequirement`, `scenarioSeeds` or `questionTypeMix` anywhere; R20 accepts an active key, null and the unchanged stored value, and rejects any other unknown key. Piece 1's existing Developer Profile test that saves `"dotnet-backend"` is updated to use a published key.
- **R25** Web test: the selector lists profiles and "None", submits the chosen key, shows "No longer available" for a stale stored key and sends it back unchanged, and shows the R21 failure state while a save still sends the stored key unchanged.

## Decisions

- Seed content lives in versioned JSON files in the repo, published by an idempotent validating step; never EF `HasData` or C# seed classes. (user)
- The publisher runs as a deploy-workflow step after the migration bundle, as a console mode of the API; a failure fails the deploy. Not at API startup. (user)
- Storage follows the reference schema (relational competencies and skills; Rubric, blueprint and coding capabilities as JSONB), with skill mappings moved onto the profile version (`profile_competency_skills`) so published versions stay immutable (D-030). (user)
- Competency keys are profile-namespaced; skills are one shared catalogue mapped explicitly per profile (D-031). Catalogue text is fixed once created; a meaning change gets a new key. (user)
- About 3 competencies per competency group (~18 per profile), 3–5 skills each, the group's coverage weight split across its competencies, level expectations for Junior / Mid-level / Senior / Architect. (user)
- The question blueprint is a question-type mix per Target Level plus 2–3 scenario seeds per competency; no question bank (D-013). (user)
- Rubric anchors: five bands per dimension, worded relative to the Target Level, plus an evidence requirement per dimension; profile-specific wording for Technical Accuracy, Depth and Practical Application; Communication and Confidence & Delivery text copied identically into both files (no global Rubric, D-034). (user)
- Piece 2 exposes three endpoints (list, detail, competencies) and enables the Settings default Career Profile selector. No browsing page; `/versions/{version}` deferred. (user)
- The planned profiles (`solutions-cloud-architect`, `machine-learning-engineer`) are not seeded. (user)
- The owner reviews seed content on a private commentable page rendered from the JSON; the JSON files are the source of truth and approving this spec approves them. (user)
- Validation rules are exactly R4's list, with a ±0.00001 tolerance on every sum. (default)
- A published version's immutability is enforced by a content hash over re-serialized compact JSON with fixed encoder settings (R11), not raw bytes, so formatting changes don't fail deploys. (default)
- Coding capabilities are restricted to C# static review without execution (R4 rule 12). (default)
- Weights carry at most 5 decimal places so the stored `numeric(6,5)` values still sum to 1.0. (default)
- The Rubric version rule is R12: changes iff the dimensions (keys, names, weights, evidence requirements, anchors) change. (default)
- One transaction for the whole publish run, so a failure anywhere leaves the database unchanged; versions published in ascending order; gaps refused. (default)
- `lifecycle_status` becomes `active` on first publish; `current_version_number` tracks the highest published version. No retire command in this piece. (default)
- Version rows copy `display_name` and `description` so history doesn't depend on mutable profile-row text. (default)
- Level expectations and scenario seeds are stored per profile competency (`level_expectations`, `scenario_seeds` jsonb); the reference schema's version-level `target_level_expectations` and `assessment_criteria` columns are dropped. (default)
- `dotnet-backend-engineer` has the C# static-review coding capability; `ai-engineer` has none (CAREER_PROFILE_FRAMEWORK §8). (default)
- API paths use piece 1's `/api/v1` prefix and sign-in requirement. (default)
- A stored default key that is no longer active displays as "No longer available" and is kept unless the user picks another option; the API accepts the unchanged stored value. (default)

## Out of scope

- `GET /career-profiles/{key}/versions/{version}` (piece 6, history).
- A Career Profile browsing or comparison page.
- Seeding planned profiles; showing "coming soon" profiles.
- Retiring a profile or version, editing a published version, any admin UI or content-editing workflow.
- Snapshotting a profile into an Interview, the composite FK from `interview_sessions`, and JD reweighting bounds (piece 4).
- Using scenario seeds or the question-type mix to generate questions (piece 4); scoring with the Rubric (piece 5).
- Skill assessments, Proficiency, Discovered Skills, `user_added` skills, merging or archiving skills, learning recommendations (Phase 3). The `origin` and `status` columns exist; nothing writes values other than `predefined` / `active`.
- Python editor or code execution (CAREER_PROFILE_FRAMEWORK §8).
- Localization of seed content.
