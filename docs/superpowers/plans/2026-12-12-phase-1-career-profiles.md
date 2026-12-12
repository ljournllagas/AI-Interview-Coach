# Phase 1 · Piece 2 — Career Profiles Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking. In a new session, invoke /planning first — it re-enters the right checkout and resumes the executor from its ledger.

**Goal:** Versioned, data-driven Career Profiles: schema, a validating publisher run at deploy, the two v1 profiles, a read-only API and the Settings default-profile selector.

**Architecture:** Seed content is JSON under `content/career-profiles/` (already committed, R1–R3). An Infrastructure validator (JSON Schema for shape, C# for rules 2–12) and publisher write it into six new tables in one transaction; the API runs the publisher as a console mode (`publish-career-profiles`) before building the web host, and the deploy workflow runs that mode after the migration bundle. Three signed-in GET endpoints read the current published version; the Developer Profile PUT checks the default key against active profiles; the web form gets the list from the Settings page.

**Tech Stack:** .NET 10 Minimal APIs, EF Core 10 + Npgsql (snake_case), JsonSchema.Net 9.7.1, xUnit v3 + Testcontainers.PostgreSql, Next.js + Vitest + RTL.

**Spec:** `docs/superpowers/specs/2026-12-12-phase-1-career-profiles-design.md`

**Branch:** phase-1-career-profiles (from main) — final review MERGE_BASE: git merge-base main HEAD (if origin/main exists and main is behind it, use origin/main)

**When you write "Rulings I made" (before deleting this plan's workspace):** amend the spec for every ledger Ruling that changes what an R or a Decision says — append or strike, confirmed with the user — and commit as `spec(phase-1-career-profiles): rulings reconciled — <changes, or "none change the spec">`, `--allow-empty` if nothing changed, with the full "Rulings I made" list in the commit body. If the Branch line's base isn't the default branch, first follow `~/.claude/skills/planning/retarget-base.md`, including its squash-merge check. A Ruling the user rejects is a defect, not a spec change: before the menu, fix the code back to the spec test-first, run `requesting-code-review` with `BASE_SHA` = the HEAD before that fix, and list it in this commit's body as reverted.

## Global Constraints

- Seed content files (`content/career-profiles/skills.json`, `dotnet-backend-engineer/v1.json`, `ai-engineer/v1.json`) are approved content (R3, D-036): do not edit them. If a test shows they're invalid, stop and raise a Ruling.
- No EF `HasData` or C# seed classes for profile content; the publisher is the only writer.
- Sum tolerance everywhere: ±0.00001. Weights: at most 5 decimal places, stored `numeric(6,5)`.
- Column lengths: `display_name` varchar(160), `category` varchar(120), `profile_key` varchar(80), `competency_key`/`skill_key` varchar(120), `rubric_version` varchar(40), `content_hash` varchar(64); other prose `text`.
- API paths under `/api/v1`, `.RequireAuthorization()`; errors are Problem Details with `title` = `code` = the error code (`ProblemMapping` shape).
- Never returned by any endpoint: `anchors`, `evidenceRequirement`, `scenarioSeeds`, `questionTypeMix`.
- Exact copy: field error "Choose a published Career Profile."; option "None"; option "No longer available"; failure text "Career Profiles couldn't be loaded."; remove "Career Profiles arrive in a later update.".
- Publisher failure messages (R14): hash mismatch → `<relative file path>: version <N> of <profileKey> is already published with different content. Add v<N+1>.json instead of editing a published file.`; catalogue text mismatch → `<skill|competency> '<key>' already exists with different text. Use a new key instead of changing its meaning.`
- Use `rtk` before shell commands, per the user's global CLAUDE.md (`rtk dotnet test`, `rtk vitest run`, `rtk git …`).

## Review Focus

1. **Stale stored default key** (a key that was active once, or piece 1's free text): saving other Developer Profile fields must still succeed, and the form must not silently clear it — Task 5 `Put_accepts_unchanged_stored_key`, Task 6 `stale_key_shows_no_longer_available_and_is_sent_back`.
2. **Career Profile list fails while the rest of Settings loads**: the page must not throw into the error boundary — Task 6 `settings_page_renders_form_when_career_profiles_fail`.
3. **Re-serialisation of the stored JSON**: `questionTypeMix` and rubric numbers written to jsonb and read back must compare equal for R12 (`0.35` vs `0.350`) — Task 3 `Rubric_dimensions_compare_by_value_not_literal`.
4. **Skill order inside a competency** has no stored order column: the API must return a deterministic order (relevance descending, then skill key) — Task 4 `Competencies_are_in_sort_order_with_stable_skill_order`.
5. **Publisher run with no connection string or a missing content dir** must fail with a message and a non-zero exit, not a stack trace or exit 0 — Task 3 `Command_without_connection_string_fails` and `Command_with_missing_content_dir_fails`.

---

### Task 1: Schema — entities, configurations, migration

Covers: R6

**Files:**
- Create: `src/InterviewCoach.Domain/CareerProfiles/CareerProfile.cs`, `CareerProfileVersion.cs`, `CareerCompetency.cs`, `ProfileCompetency.cs`, `SkillCatalogEntry.cs`, `ProfileCompetencySkill.cs`
- Create: `src/InterviewCoach.Infrastructure/Persistence/Configurations/CareerProfileConfiguration.cs` (one configuration class per entity in this file, or one file each — follow the folder's one-file-per-entity pattern)
- Create: migration `src/InterviewCoach.Infrastructure/Persistence/Migrations/<timestamp>_CareerProfiles.cs` (generated)
- Modify: `src/InterviewCoach.Infrastructure/Persistence/AppDbContext.cs` (six DbSets)
- Modify: `tests/InterviewCoach.IntegrationTests/Persistence/InitialMigrationTests.cs` (expected table list)
- Test: `tests/InterviewCoach.IntegrationTests/Persistence/CareerProfileMigrationTests.cs`

**Interfaces:**
- Produces (Domain, namespace `InterviewCoach.Domain.CareerProfiles`; all `public sealed class` with `{ get; set; }` like `DeveloperProfile`; ids `Guid` with `HasDefaultValueSql("gen_random_uuid()")`; jsonb columns are `string` with `HasColumnType("jsonb")`; timestamps `DateTimeOffset`):
  - `CareerProfile { Guid Id; string ProfileKey; string DisplayName; string Description; string LifecycleStatus; int? CurrentVersionNumber; DateTimeOffset CreatedAt; DateTimeOffset UpdatedAt; List<CareerProfileVersion> Versions }`
  - `CareerProfileVersion { Guid Id; Guid CareerProfileId; CareerProfile CareerProfile; int VersionNumber; string Status; string DisplayName; string Description; string QuestionBlueprint; string RubricDefinition; string RubricVersion; string CodingCapabilities; string? ChangeNotes; string ContentHash; DateTimeOffset PublishedAt; DateTimeOffset CreatedAt; List<ProfileCompetency> Competencies }`
  - `CareerCompetency { Guid Id; string CompetencyKey; string DisplayName; string Category; string Description; DateTimeOffset CreatedAt }`
  - `ProfileCompetency { Guid Id; Guid CareerProfileVersionId; Guid CompetencyId; CareerCompetency Competency; int SortOrder; decimal CoverageWeight; string LevelExpectations; string ScenarioSeeds; List<ProfileCompetencySkill> Skills }`
  - `SkillCatalogEntry { Guid Id; string SkillKey; string DisplayName; string Category; string Origin; string Status; DateTimeOffset CreatedAt }`
  - `ProfileCompetencySkill { Guid ProfileCompetencyId; Guid SkillId; SkillCatalogEntry Skill; decimal RelevanceWeight }`
  - `AppDbContext`: `CareerProfiles`, `CareerProfileVersions`, `CareerCompetencies`, `ProfileCompetencies`, `SkillCatalog`, `ProfileCompetencySkills`.
- Table and constraint values (exact): tables `career_profiles`, `career_profile_versions`, `career_competencies`, `profile_competencies`, `skill_catalog`, `profile_competency_skills`. Checks: `ck_career_profiles_lifecycle_status` `lifecycle_status IN ('planned','active','retired')`; `ck_career_profile_versions_status` `status IN ('published','retired')`; `ck_profile_competencies_coverage_weight` `coverage_weight >= 0 AND coverage_weight <= 1`; `ck_skill_catalog_origin` `origin IN ('predefined','ai_discovered','user_added')`; `ck_skill_catalog_status` `status IN ('active','merged','archived')` with `status` default `'active'`; `ck_profile_competency_skills_relevance_weight` `relevance_weight >= 0 AND relevance_weight <= 1`. Unique indexes: `profile_key`, `competency_key`, `skill_key`, `(career_profile_id, version_number)`, `(id, career_profile_id)` (use `HasAlternateKey` or a unique index), `(career_profile_version_id, competency_id)`; plain index `(career_profile_version_id, sort_order)`. FKs `Restrict` except `profile_competency_skills.profile_competency_id` → `Cascade`. `HasPrecision(6, 5)` on both weights.

- [ ] **Step 1: Write the failing tests**

In `InitialMigrationTests.Creates_exactly_foundation_tables`, rename to `Creates_exactly_expected_tables` and expect the 11 names (the five foundation tables plus the six above), ordinal order.

`CareerProfileMigrationTests` (`[Collection("api")]`, uses `api.CreateDbContext()` and raw SQL via `db.Database.ExecuteSqlRawAsync`, each in a transaction it rolls back):
- `Rejects_unknown_lifecycle_status` — insert a `career_profiles` row with `lifecycle_status = 'draft'` → `PostgresException` with `SqlState == "23514"`.
- `Rejects_coverage_weight_above_one` — insert profile, version, competency, profile_competency with `coverage_weight = 1.5` → `23514`.
- `Rejects_duplicate_version_number` — two versions `(same profile, 1)` → `23505`.
- `Deleting_profile_competency_cascades_to_its_skills_only` — delete a `profile_competencies` row; its `profile_competency_skills` rows are gone, the `skill_catalog` row remains.
- `Skill_status_defaults_to_active` — insert a skill without `status`; reading it back gives `active`.

- [ ] **Step 2: Run tests to verify they fail**

Run: `rtk dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~MigrationTests"`
Expected: FAIL (tables don't exist).

- [ ] **Step 3: Add entities, configurations and DbSets with the values above, then generate the migration**

Run: `dotnet ef migrations add CareerProfiles -p src/InterviewCoach.Infrastructure -s src/InterviewCoach.Api -o Persistence/Migrations`
Check the generated migration has only `CreateTable`/`CreateIndex` for the six tables (no changes to foundation tables).

- [ ] **Step 4: Run tests to verify they pass**

Run: `rtk dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~MigrationTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
rtk git add src/InterviewCoach.Domain/CareerProfiles src/InterviewCoach.Infrastructure/Persistence tests/InterviewCoach.IntegrationTests/Persistence
rtk git commit -m "feat(career-profiles): schema and migration (R6)"
```

---

### Task 2: Content model, hash and validator

Covers: R1, R2, R3, R4, R5, R11, R22

**Files:**
- Create: `src/InterviewCoach.Infrastructure/CareerProfiles/CareerProfileContent.cs` (records)
- Create: `src/InterviewCoach.Infrastructure/CareerProfiles/career-profile-version.schema.json` (embedded resource) and `skills.schema.json`
- Create: `src/InterviewCoach.Infrastructure/CareerProfiles/CareerProfileValidator.cs`
- Create: `src/InterviewCoach.Infrastructure/CareerProfiles/CareerProfileContentLoader.cs`
- Create: `src/InterviewCoach.Infrastructure/CareerProfiles/ContentHash.cs`
- Modify: `src/InterviewCoach.Infrastructure/InterviewCoach.Infrastructure.csproj` (`<EmbeddedResource Include="CareerProfiles\*.schema.json" />`)
- Test: `tests/InterviewCoach.UnitTests/CareerProfiles/CareerProfileValidatorTests.cs`, `ContentHashTests.cs`, `SeedContentTests.cs`, `RepoPaths.cs`

**Interfaces:**
- Produces (namespace `InterviewCoach.Infrastructure.CareerProfiles`; every type here and in Tasks 3–4 is `public`, since the test projects consume them):
  - `sealed record SkillDefinition(string Key, string DisplayName, string Category)`
  - `sealed record CodingCapability(string Language, string EditorMode, bool StaticReview, bool Execution)`
  - `sealed record SkillRef(string Key, decimal Relevance)`
  - `sealed record CompetencyContent(string Key, string Category, string DisplayName, string Description, decimal CoverageWeight, IReadOnlyDictionary<string, string> LevelExpectations, IReadOnlyList<SkillRef> Skills, IReadOnlyList<string> ScenarioSeeds)`
  - `sealed record RubricDimension(string Key, string DisplayName, decimal Weight, string EvidenceRequirement, IReadOnlyDictionary<string, string> Anchors)`
  - `sealed record RubricContent(string RubricVersion, IReadOnlyList<RubricDimension> Dimensions)`
  - `sealed record CareerProfileVersionFile(string ProfileKey, string DisplayName, string Description, int Version, string? ChangeNotes, IReadOnlyList<CodingCapability> CodingCapabilities, IReadOnlyDictionary<string, IReadOnlyDictionary<string, decimal>> QuestionTypeMix, IReadOnlyList<CompetencyContent> Competencies, RubricContent Rubric)`
  - `sealed record ContentViolation(string File, string Path, string Message)` — `File` is relative to the content dir with `/` separators (`ai-engineer/v1.json`, `skills.json`); `Path` is JSONPath-style: `$`, `$.rubric.dimensions[2].weight`.
  - `sealed record LoadedVersionFile(string RelativePath, CareerProfileVersionFile Content, string ContentHash, JsonNode Json)`
  - `sealed record ContentSet(IReadOnlyList<SkillDefinition> Skills, IReadOnlyList<LoadedVersionFile> Files, IReadOnlyList<ContentViolation> Violations)` — `Files` sorted by `(ProfileKey ordinal, Version)`; contains only valid files.
  - `static class CareerProfileValidator`:
    - `IReadOnlyList<ContentViolation> ValidateSkills(string json, out IReadOnlyList<SkillDefinition> skills)`
    - `IReadOnlyList<ContentViolation> ValidateVersion(string json, string relativePath, IReadOnlySet<string> skillKeys, out CareerProfileVersionFile? content)` — `relativePath` like `ai-engineer/v1.json`; directory name and `N` come from it.
  - `static class CareerProfileContentLoader { ContentSet Load(string contentDirectory) }` — reads `skills.json` and every `*/v*.json`; a file name not matching `v<N>.json` (N ≥ 1 digits only) is a violation at path `$`; a missing directory or `skills.json` is a violation at `File = "."` / `"skills.json"`, path `$`.
  - `static class ContentHash { string Compute(string json) }` — R11 exactly: `JsonNode.Parse` → `Utf8JsonWriter` with `new JsonWriterOptions { Indented = false, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }` → SHA-256 → `Convert.ToHexStringLower`.

Approach: rule 1 by evaluating the embedded JSON Schema (draft 2020-12, `additionalProperties: false` on every object, `required` on every non-optional field, `levelExpectations` and each `questionTypeMix` level with exactly the four level / four type keys, `anchors` with exactly the five band keys `1-2`,`3-4`,`5-6`,`7-8`,`9-10`) via `JsonSchema.Evaluate(..., new EvaluationOptions { OutputFormat = OutputFormat.List })`, converting each error's JSON Pointer instance location to the `$.a[0].b` form; an unknown property is reported at its own path (`$.extra`), a missing one at its parent with the property name in the message. Only if rule 1 passes, deserialize with `JsonSerializerOptions(JsonSerializerDefaults.Web)` and run rules 2–12, collecting every violation. Rule 10 uses `decimal.Scale > 5`. Prefix (rule 3) = `profileKey` up to the first `-`, plus `.`; kebab-case = `^[a-z0-9]+(-[a-z0-9]+)*$`; competency key charset = `^[a-z0-9.-]+$`.

- [ ] **Step 1: Write the failing tests**

`RepoPaths.CareerProfileContent` — walks up from `AppContext.BaseDirectory` to the directory containing `content/career-profiles` and returns that path.

`CareerProfileValidatorTests`: a helper `Violations(Action<JsonObject> mutate)` loads the real `dotnet-backend-engineer/v1.json`, applies `mutate`, and calls `ValidateVersion(json, "dotnet-backend-engineer/v1.json", <real skill keys>, out _)`. Baseline test `Real_file_has_no_violations` → empty. One test per rule, each asserting `Assert.Contains(violations, v => v.Path == "<path>")`:

| Test | Mutation | Expected path |
|---|---|---|
| `Rule1_unknown_field` | add `"extra": 1` at root | `$.extra` |
| `Rule1_missing_field` | remove `rubric` | `$` (message contains `rubric`) |
| `Rule1_wrong_type` | `version = "1"` | `$.version` |
| `Rule2_profile_key_differs_from_directory` | `profileKey = "dotnet-backend"` | `$.profileKey` |
| `Rule2_version_differs_from_file_name` | `version = 2` | `$.version` |
| `Rule3_duplicate_competency_key` | competency[1].key = competency[0].key | `$.competencies[1].key` |
| `Rule3_wrong_prefix` | competency[0].key = `ai.thing` | `$.competencies[0].key` |
| `Rule4_weights_do_not_sum_to_one` | competency[0].coverageWeight += 0.01 | `$.competencies` |
| `Rule4_weight_out_of_range` | competency[0].coverageWeight = 0 (and competency[1] += old value) | `$.competencies[0].coverageWeight` |
| `Rule5_empty_level_expectation` | competency[0].levelExpectations.mid = `""` | `$.competencies[0].levelExpectations.mid` |
| `Rule5_duplicate_skill` | competency[0].skills[1].key = skills[0].key | `$.competencies[0].skills[1].key` |
| `Rule5_no_scenario_seeds` | competency[0].scenarioSeeds = `[]` | `$.competencies[0].scenarioSeeds` |
| `Rule6_unknown_skill` | competency[0].skills[0].key = `no-such-skill` | `$.competencies[0].skills[0].key` |
| `Rule7_mix_does_not_sum_to_one` | questionTypeMix.senior.concept += 0.1 | `$.questionTypeMix.senior` |
| `Rule8_rubric_weights_do_not_sum_to_one` | dimensions[0].weight = 0.30 | `$.rubric.dimensions` |
| `Rule8_duplicate_dimension_key` | dimensions[1].key = dimensions[0].key | `$.rubric.dimensions[1].key` |
| `Rule9_rubric_version_too_long` | rubricVersion = 41 × `a` | `$.rubric.rubricVersion` |
| `Rule10_too_many_decimals` | competency[0].coverageWeight = old + 0.000001, competency[1] −0.000001 | `$.competencies[0].coverageWeight` |
| `Rule11_display_name_too_long` | competency[0].displayName = 161 × `a` | `$.competencies[0].displayName` |
| `Rule12_execution_capability` | codingCapabilities[0].execution = true | `$.codingCapabilities[0].execution` |

Skills-file tests (`ValidateSkills`): `Skills_duplicate_key` → `$[1].key`; `Skills_key_not_kebab_case` (`SQL_Index`) → `$[0].key`.

`Reports_every_violation` — apply both the Rule3 and Rule12 mutations → both paths present.

`ContentHashTests`:
- `Whitespace_and_line_endings_do_not_change_hash` — `{"a":1,"b":[1,2]}` vs the same indented with `\r\n` → equal.
- `Number_literal_changes_hash` — `{"w":0.40}` vs `{"w":0.4}` → different.
- `Non_ascii_text_is_not_escaped` — hash of `{"t":"é"}` equals SHA-256 of the UTF-8 bytes `{"t":"é"}`.
- `Hash_is_lowercase_hex_64` — matches `^[0-9a-f]{64}$`.

`SeedContentTests` (R5, R3):
- `Real_content_is_valid` — `CareerProfileContentLoader.Load(RepoPaths.CareerProfileContent)` → `Violations` empty, `Files.Count == 2`, keys `ai-engineer`, `dotnet-backend-engineer` in that order.
- `Real_rubrics_match_R3` — for both files: `rubricVersion == "1"`, dimension keys and weights exactly `technical_accuracy 0.35, depth_of_knowledge 0.25, communication_clarity 0.20, confidence_delivery 0.10, practical_application 0.10`; `communication_clarity` and `confidence_delivery` dimensions are deep-equal across the two files.
- `Real_coding_capabilities_match_R3` — dotnet has exactly one `{csharp, static-review, true, false}`; ai has none.
- `Real_competency_shape_matches_R3` — per file, every category has 2–4 competencies; every competency has 3–5 skills and 2–3 seeds.

- [ ] **Step 2: Run tests to verify they fail**

Run: `rtk dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~CareerProfiles"`
Expected: FAIL to compile (types not defined).

- [ ] **Step 3: Implement the records, schemas, validator, loader and hash as specified in Interfaces**

- [ ] **Step 4: Run tests to verify they pass**

Run: `rtk dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~CareerProfiles"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
rtk git add src/InterviewCoach.Infrastructure tests/InterviewCoach.UnitTests/CareerProfiles
rtk git commit -m "feat(career-profiles): content validator and hash (R4, R5, R11, R22)"
```

---

### Task 3: Publisher and the `publish-career-profiles` command

Covers: R8, R9, R10, R12, R13, R14, R23

**Files:**
- Create: `src/InterviewCoach.Infrastructure/CareerProfiles/CareerProfilePublisher.cs`
- Create: `src/InterviewCoach.Api/CareerProfiles/PublishCareerProfilesCommand.cs`
- Modify: `src/InterviewCoach.Api/Program.cs` (command branch before `WebApplication.CreateBuilder`; `app.Run(); return 0;`)
- Modify: `tests/InterviewCoach.IntegrationTests/Infrastructure/ApiFactory.cs` (isolated databases; publish real content after migrating)
- Create: `tests/InterviewCoach.IntegrationTests/Infrastructure/RepoPaths.cs` (same walk-up helper as Task 2)
- Test: `tests/InterviewCoach.IntegrationTests/CareerProfiles/PublisherTests.cs`, `PublishCommandTests.cs`

**Interfaces:**
- Consumes: Task 1 entities/DbSets; Task 2 `CareerProfileContentLoader.Load`, `ContentSet`, `LoadedVersionFile`, `ContentViolation`.
- Produces:
  - `sealed record PublishResult(bool Succeeded, IReadOnlyList<string> Errors, IReadOnlyList<string> Published)` — `Published` lists `"<profileKey> v<N>"` newly written.
  - `sealed class CareerProfilePublisher(AppDbContext db, TimeProvider clock) { Task<PublishResult> PublishAsync(string contentDirectory, CancellationToken cancellationToken) }`
  - `static class PublishCareerProfilesCommand { Task<int> RunAsync(string[] args, IConfiguration configuration, TextWriter stdout, TextWriter stderr) }` — args: `--content <dir>` (required). Connection string: `configuration.GetConnectionString("Postgres")`. Exit 0 on success (prints one line per published version, or `Career Profiles already up to date.`), 1 on any failure (each error on its own stderr line; validation errors as `<file> <path>: <message>`), 2 on bad arguments or a missing connection string (usage / `ConnectionStrings__Postgres is not set.` on stderr).
  - `Program.cs`: `if (args is ["publish-career-profiles", .. var rest])` → build `new ConfigurationBuilder().AddUserSecrets<Program>(optional: true).AddEnvironmentVariables().Build()` and `return await PublishCareerProfilesCommand.RunAsync(rest, config, Console.Out, Console.Error);` — before `CreateBuilder`, so no Google/Gemini/R2/Data Protection config is read.
  - `ApiFactory.CreateIsolatedDatabaseAsync() -> Task<string>` — creates `test_<guid:N>` on the container, migrates it, returns its connection string. `ApiFactory.CreateDbContext(string connectionString)` overload. `InitializeAsync` publishes `RepoPaths.CareerProfileContent` into the shared database after `MigrateAsync` (so endpoint tests see both profiles).

Publisher algorithm (R9–R12):
1. `Load` the content. Any violation → return failure with all violations; no transaction opened.
2. Open one transaction. For each file in order (call `SaveChangesAsync` after each file inside the transaction, so later files' N − 1 and "highest version" queries see rows written earlier in the run): skills (insert missing with `origin = "predefined"`, `status = "active"`; mismatch → R14 message), competencies (same), profile row (insert with `lifecycle_status = "active"` if missing), then the version:
   - exists, same hash → skip; exists, different hash → R14 hash message.
   - missing: N > 1 needs N − 1 in the DB or written earlier this run, else `<file>: v<N-1> of <profileKey> is not published; publish versions in order.`
   - R12: compare `rubric.dimensions` with N − 1's (parse its `rubric_definition`) using a deep-equality helper (arrays ordered, object properties unordered, numbers by `decimal` value); differ ⇒ `rubricVersion` must differ, equal ⇒ must be equal. Then for every earlier version with the same `rubricVersion`, dimensions must be equal. Violation message names the file and the rule.
   - insert the version (`status = "published"`, `published_at = created_at = clock.GetUtcNow()`, `question_blueprint` = the file's `questionTypeMix` node, `rubric_definition` = the `rubric` node, `coding_capabilities` = that node, each `ToJsonString()`), its `profile_competencies` (`sort_order` = 0-based file index, `level_expectations`/`scenario_seeds` as JSON) and `profile_competency_skills`.
3. After all files, for each profile touched: `current_version_number` = max published version in the DB, `display_name`/`description` copied from that version row, `updated_at` = now. `SaveChangesAsync`, commit. Any failure → rollback, return failure.

- [ ] **Step 1: Write the failing tests**

`PublisherTests` (`[Collection("api")]`; each test gets `var cs = await api.CreateIsolatedDatabaseAsync()` and a temp content dir copied from `RepoPaths.CareerProfileContent`; publisher built with `api.CreateDbContext(cs)` and a `FakeTimeProvider` at `2026-12-12T00:00:00Z`). Helper `Snapshot(cs)` returns row counts of all six tables plus every `content_hash` and `current_version_number`.
- `First_publish_writes_expected_rows` — succeeded; 2 profiles `active` with `current_version_number = 1`; 2 versions `published`, `published_at` = the fake time; 36 `profile_competencies`; `skill_catalog` count = number of distinct skill keys referenced; first dotnet competency has `sort_order = 0`; version `content_hash` = `ContentHash.Compute(<file text>)`.
- `Second_run_is_a_no_op` (R13) — publish twice; second `Published` empty, `Snapshot` equal.
- `Edited_published_file_fails_and_changes_nothing` — publish; change one scenario seed text in `ai-engineer/v1.json`; publish → failed, an error contains `ai-engineer/v1.json` and `Add v2.json instead of editing a published file`; `Snapshot` equal to after first run.
- `Changed_skill_text_fails` — publish; change a skill's `displayName` in `skills.json` and add v2 of ai-engineer (copy of v1 with `version: 2`) → failed with `skill '<key>' already exists with different text. Use a new key`; no v2 row.
- `Changed_competency_text_fails` — same with a competency description in a new v2 → `competency '<key>' already exists with different text`.
- `V2_with_changed_rubric_and_same_rubric_version_fails` — v2 = v1 with `rubric.dimensions[0].anchors["1-2"]` changed, `rubricVersion` still `"1"` → failed; no v2.
- `V2_with_unchanged_rubric_and_new_rubric_version_fails` — v2 = v1 with `rubricVersion: "2"` only → failed.
- `V2_with_changed_rubric_and_new_rubric_version_publishes` — succeeded; `current_version_number = 2`; display name copied from v2.
- `Rubric_dimensions_compare_by_value_not_literal` — v2 = v1 with weight `0.35` written as `0.350` and the same `rubricVersion` → succeeded (Review Focus 3).
- `V2_without_v1_fails` — fresh DB, delete `ai-engineer/v1.json`, add `ai-engineer/v2.json` → failed with `v1 of ai-engineer is not published`; database has no rows in any of the six tables.
- `V3_reusing_v1_rubric_version_with_different_dimensions_fails` — v2 (rubric changed, `rubricVersion "2"`), v3 (rubric changed again, `rubricVersion "1"`) in one run → failed; no rows in any of the six tables (the whole run, v1 included, rolled back).
- `Database_version_without_file_is_left_alone` — publish v1 and v2; delete `v2.json`; publish → succeeded, v2 row still there, `current_version_number = 2`.
- `Invalid_file_anywhere_writes_nothing` (R9) — fresh DB; break `dotnet-backend-engineer/v1.json` (rule 12) → failed; error contains `dotnet-backend-engineer/v1.json`; no rows, even for `ai-engineer`.

`PublishCommandTests` (R8; each test uses its own `await api.CreateIsolatedDatabaseAsync()` as the connection string; configuration from `new ConfigurationBuilder().AddInMemoryCollection(...)` with only `ConnectionStrings:Postgres` — no Google/Gemini/R2/Data Protection keys):
- `Command_publishes_and_exits_zero` — `RunAsync(["--content", dir], config, out, err)` → 0; `out` contains `ai-engineer v1`.
- `Command_with_invalid_content_exits_nonzero_with_violations` — broken file → 1; `err` contains the file and JSON path.
- `Command_without_connection_string_fails` — empty config → 2; `err` contains `ConnectionStrings__Postgres is not set.` (Review Focus 5)
- `Command_with_missing_content_dir_fails` — `--content <nonexistent>` → 1 with a message naming the directory. (Review Focus 5)

- [ ] **Step 2: Run tests to verify they fail**

Run: `rtk dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~CareerProfiles"`
Expected: FAIL to compile.

- [ ] **Step 3: Implement `CareerProfilePublisher`, `PublishCareerProfilesCommand`, the `Program.cs` branch and the `ApiFactory` changes**

- [ ] **Step 4: Run tests to verify they pass, then the whole integration suite**

Run: `rtk dotnet test tests/InterviewCoach.IntegrationTests`
Expected: PASS (the shared database now has both profiles published).

- [ ] **Step 5: Commit**

```bash
rtk git add src tests/InterviewCoach.IntegrationTests
rtk git commit -m "feat(career-profiles): publisher and publish-career-profiles command (R8-R14, R23)"
```

---

### Task 4: Read-only Career Profile API

Covers: R17, R18, R19, R24 (endpoint part)

**Files:**
- Create: `src/InterviewCoach.Application/CareerProfiles/CareerProfileViews.cs`
- Create: `src/InterviewCoach.Infrastructure/CareerProfiles/CareerProfileQueries.cs`
- Create: `src/InterviewCoach.Api/Endpoints/CareerProfileEndpoints.cs`
- Modify: `src/InterviewCoach.Api/Errors/ProblemMapping.cs` (make `Problem(int, string, string)` `public`)
- Modify: `src/InterviewCoach.Api/Program.cs` (`AddScoped<CareerProfileQueries>()`, `CareerProfileEndpoints.Map(app)`)
- Test: `tests/InterviewCoach.IntegrationTests/Endpoints/CareerProfileTests.cs`

**Interfaces:**
- Consumes: Task 1 entities; Task 3's shared-database publish in `ApiFactory`.
- Produces (namespace `InterviewCoach.Application.CareerProfiles`):
  - `sealed record CareerProfileSummary(string Key, string DisplayName, string Description, int CurrentVersion)`
  - `sealed record CareerProfileDetail(string Key, string DisplayName, string Description, int CurrentVersion, DateTimeOffset PublishedAt, JsonElement CodingCapabilities, string RubricVersion)`
  - `sealed record CompetencySkillView(string Key, string DisplayName, string Category)`
  - `sealed record CompetencyView(string Key, string Category, string DisplayName, string Description, decimal CoverageWeight, IReadOnlyDictionary<string, string> LevelExpectations, IReadOnlyList<CompetencySkillView> Skills)`
  - `sealed record RubricDimensionView(string Key, string DisplayName, decimal Weight)`
  - `sealed record CareerProfileCompetencies(string Key, int Version, string RubricVersion, IReadOnlyList<CompetencyView> Competencies, IReadOnlyList<RubricDimensionView> RubricDimensions)`
  - `sealed class CareerProfileQueries(AppDbContext db)` (namespace `InterviewCoach.Infrastructure.CareerProfiles`): `Task<IReadOnlyList<CareerProfileSummary>> ListAsync(CancellationToken)`, `Task<CareerProfileDetail?> GetAsync(string key, CancellationToken)`, `Task<CareerProfileCompetencies?> GetCompetenciesAsync(string key, CancellationToken)`, `Task<bool> IsActiveAsync(string key, CancellationToken)`. "Current version" = the version row whose `version_number` = the profile's `current_version_number`; only `lifecycle_status = 'active'` profiles. The list is ordered in memory by `DisplayName` with `StringComparer.Ordinal` (no DB collation dependence). Competencies by `sort_order`; skills by `relevance_weight` descending, then `skill_key` ordinal. `RubricDimensions` read from `rubric_definition` (`key`, `displayName`, `weight` only).
  - Endpoints: group `/api/v1/career-profiles`, `.RequireAuthorization()`: `GET ""`, `GET "/{key}"`, `GET "/{key}/competencies"`; null → `ProblemMapping.Problem(404, "CAREER_PROFILE_NOT_FOUND", "Career Profile not found.")`.

- [ ] **Step 1: Write the failing tests** (`[Collection("api")]`, same `Client`/`SignInAsync`/`ReadJson` helpers as `DeveloperProfileTests`)

- `List_returns_active_profiles_by_display_name` — 200; array of 2, ordinal by display name: `[0].key == "dotnet-backend-engineer"`, `[1].key == "ai-engineer"`, `[1].displayName == "AI Engineer"`; each has `description` and `currentVersion == 1`; no other properties.
- `Detail_returns_profile` — `/dotnet-backend-engineer` → `currentVersion 1`, `rubricVersion "1"`, `publishedAt` present, `codingCapabilities[0].language == "csharp"`, `codingCapabilities[0].execution == false`.
- `Competencies_are_in_sort_order_with_stable_skill_order` — `/dotnet-backend-engineer/competencies` → `key`, `version 1`, `rubricVersion "1"`; competency keys equal the v1 file's competency keys in file order; each competency's skill keys equal the file's skills sorted by relevance desc then key; `rubricDimensions` = the five keys with weights `0.35, 0.25, 0.20, 0.10, 0.10`, each with only `key`, `displayName`, `weight`. (Review Focus 4)
- `Competencies_never_leak_hidden_fields` — raw response text of both profiles' `/competencies` contains none of `anchors`, `evidenceRequirement`, `scenarioSeeds`, `questionTypeMix`.
- `Unknown_key_is_404` — `/no-such-profile` and `/no-such-profile/competencies` → 404, body `code == "CAREER_PROFILE_NOT_FOUND"`.
- `Non_active_profile_is_404` — set `ai-engineer`'s `lifecycle_status = 'retired'` via `api.CreateDbContext()` inside a `try/finally` that restores `active`; detail → 404 and it's absent from the list.
- `Signed_out_is_401` — no `SignInAsync`; all three paths → 401.

- [ ] **Step 2: Run tests to verify they fail**

Run: `rtk dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~CareerProfileTests"`
Expected: FAIL to compile.

- [ ] **Step 3: Implement views, queries, endpoints and the registration**

- [ ] **Step 4: Run tests to verify they pass**

Run: `rtk dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~CareerProfileTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
rtk git add src tests/InterviewCoach.IntegrationTests/Endpoints/CareerProfileTests.cs
rtk git commit -m "feat(career-profiles): read-only API (R17-R19, R24)"
```

---

### Task 5: Developer Profile default key validation

Covers: R20, R24 (Developer Profile part)

**Files:**
- Modify: `src/InterviewCoach.Api/Endpoints/DeveloperProfileEndpoints.cs` (`Update`)
- Modify: `tests/InterviewCoach.IntegrationTests/Endpoints/DeveloperProfileTests.cs:31,43` (`"dotnet-backend"` → `"dotnet-backend-engineer"`)
- Test: `tests/InterviewCoach.IntegrationTests/Endpoints/DeveloperProfileTests.cs`

**Interfaces:**
- Consumes: Task 4 `CareerProfileQueries.IsActiveAsync`; existing `DeveloperProfileService.GetAsync`, `DeveloperProfileInput.Validate()`.
- Produces: `Update(DeveloperProfileInput input, DeveloperProfileService profiles, CareerProfileQueries careerProfiles, CancellationToken)` — after `input.Validate()`, if `errors` has no `defaultCareerProfileKey` entry and the key is non-null, differs from the stored `DefaultCareerProfileKey`, and `!IsActiveAsync(key)`, add `errors["defaultCareerProfileKey"] = ["Choose a published Career Profile."]`. One `ValidationProblem` with all errors.

- [ ] **Step 1: Write the failing tests** (in `DeveloperProfileTests`; each test resets the stored key at its end with a PUT of `null`, since the database is shared)

- `Put_accepts_active_key` — `"ai-engineer"` → 200, stored.
- `Put_accepts_null_key` — `null` → 200.
- `Put_rejects_unknown_key` — `"rust-engineer"` → 400, `errors.defaultCareerProfileKey[0] == "Choose a published Career Profile."`.
- `Put_accepts_unchanged_stored_key` — write `"legacy-key"` directly to `developer_profile.default_career_profile_key` via `api.CreateDbContext()`; PUT with `"legacy-key"` and a new `displayName` → 200 and the display name saved. (Review Focus 1)
- `Put_rejects_changing_to_another_unknown_key` — stored `"legacy-key"`, PUT `"other-key"` → 400.

- [ ] **Step 2: Run tests to verify they fail**

Run: `rtk dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~DeveloperProfileTests"`
Expected: `Put_rejects_*` FAIL (200 returned).

- [ ] **Step 3: Implement the check in `Update` and update the existing key in `Put_then_get_round_trips`**

- [ ] **Step 4: Run tests to verify they pass**

Run: `rtk dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~DeveloperProfileTests"`
Expected: PASS.

- [ ] **Step 5: Commit**

```bash
rtk git add src/InterviewCoach.Api/Endpoints/DeveloperProfileEndpoints.cs tests/InterviewCoach.IntegrationTests/Endpoints/DeveloperProfileTests.cs
rtk git commit -m "feat(career-profiles): validate default Career Profile key (R20, R24)"
```

---

### Task 6: Settings selector

Covers: R21, R25

**Files:**
- Modify: `web/src/app/(app)/settings/page.tsx` (fetch the list)
- Modify: `web/src/components/settings/developer-profile-form.tsx` (selector)
- Test: `web/src/components/settings/developer-profile-form.test.tsx`, `web/src/components/settings/settings-page.test.tsx`

**Interfaces:**
- Consumes: Task 4 `GET /api/v1/career-profiles` → `[{ key, displayName, description, currentVersion }]`.
- Produces:
  - `export type CareerProfileOption = { key: string; displayName: string }` in `developer-profile-form.tsx`.
  - `DeveloperProfileForm({ initialProfile, careerProfiles }: { initialProfile: DeveloperProfile; careerProfiles: CareerProfileOption[] | null })` — `null` means loading failed.
  - Page: inside the existing `Promise.all`, add `serverApiJson<CareerProfileOption[]>("/api/v1/career-profiles").catch(() => null)` so its failure never reaches the existing `catch`; pass the result as `careerProfiles`.
  - Selector (`id="career-profile"`, label "Default Career Profile"): state initialised to `initialProfile.defaultCareerProfileKey ?? ""`. Options: `""` "None"; each profile (`value = key`, label `displayName`) in API order; if the stored key is non-null and not in the list, an extra option with `value` = stored key, label "No longer available". When `careerProfiles` is `null`: `disabled`, `aria-describedby="career-profile-help"` with "Career Profiles couldn't be loaded.", and the single option shows the stored value (label "No longer available" when non-null, "None" when null). Submit sends `defaultCareerProfileKey: careerProfiles === null ? initialProfile.defaultCareerProfileKey : (selected || null)`. Remove the "Career Profiles arrive in a later update." text and the comment above the old send.

- [ ] **Step 1: Write the failing tests**

`developer-profile-form.test.tsx` (`profiles = [{ key: "ai-engineer", displayName: "AI Engineer" }, { key: "dotnet-backend-engineer", displayName: ".NET Backend Engineer" }]`; existing tests pass `careerProfiles={profiles}`; delete the existing `career_profile_select_disabled` test, which `lists_profiles_and_none` replaces):
- `lists_profiles_and_none` — option texts of `getByLabelText("Default Career Profile")` are `["None", "AI Engineer", ".NET Backend Engineer"]`; select enabled; "Career Profiles arrive in a later update." absent.
- `submits_chosen_key` — choose `dotnet-backend-engineer`, Save → `JSON.parse(apiFetchMock.mock.calls[0][1].body).defaultCareerProfileKey === "dotnet-backend-engineer"`.
- `none_sends_null` — stored `"ai-engineer"`, choose "None", Save → `null`.
- `stale_key_shows_no_longer_available_and_is_sent_back` — stored `"legacy-key"`: selected option text is "No longer available", value `"legacy-key"`; Save without touching it → body key `"legacy-key"`. (Review Focus 1)
- `load_failure_disables_selector_and_keeps_stored_key` — `careerProfiles={null}`, stored `"ai-engineer"`: select disabled, "Career Profiles couldn't be loaded." shown; change Current role, Save → body key `"ai-engineer"` and `currentRole` is the new value.

`settings-page.test.tsx`:
- `settings_page_renders_form_when_career_profiles_fail` — `serverApiJsonMock` resolves settings, developer profile and `/auth/me` by path, rejects `/api/v1/career-profiles` with `new ApiError(500, "x")`; `render(await SettingsPage())` → "Career Profiles couldn't be loaded." visible and the "Save" button present. (Review Focus 2)

- [ ] **Step 2: Run tests to verify they fail**

Run: `cd web && rtk vitest run src/components/settings`
Expected: new tests FAIL.

- [ ] **Step 3: Implement the page and form changes**

- [ ] **Step 4: Run tests and type-check**

Run: `cd web && rtk vitest run && rtk tsc --noEmit`
Expected: PASS, no type errors.

- [ ] **Step 5: Commit**

```bash
rtk git add web/src
rtk git commit -m "feat(career-profiles): enable default Career Profile selector (R21, R25)"
```

---

### Task 7: Deploy step and docs

Covers: R7, R15, R16

**Files:**
- Modify: `.github/workflows/deploy.yml` (new step between "Apply migrations with the EF migration bundle" and "Authenticate to Google Cloud")
- Modify: `docs/DEPLOYMENT_OPERATIONS.md` (§6 CI/CD and §7 Database migrations)
- Modify: `docs/DATABASE_SCHEMA.md` §2–3
- Modify: `docs/database/schema.sql` (career profile tables, lines ~84–133 and ~244–259)

**Interfaces:**
- Consumes: Task 3 command name and flags.

- [ ] **Step 1: Add the workflow step**

```yaml
      - name: Publish Career Profiles
        env:
          ConnectionStrings__Postgres: ${{ secrets.NEON_DIRECT_CONNECTION }}
        run: dotnet run --project src/InterviewCoach.Api -c Release -- publish-career-profiles --content content/career-profiles
```

A non-zero exit fails the job, so the later Cloud Run and Worker steps don't run (no `continue-on-error`).

- [ ] **Step 2: Document it in `DEPLOYMENT_OPERATIONS.md`** — the step's place in the deploy order; running locally against the Neon `dev` branch (`ConnectionStrings__Postgres=<dev direct connection> dotnet run --project src/InterviewCoach.Api -- publish-career-profiles --content content/career-profiles`, or with the key in user secrets); the rule "add `v<N+1>.json`, never edit a published file" and what the hash-mismatch failure means.

- [ ] **Step 3: Update `DATABASE_SCHEMA.md` §2–3 and `schema.sql` to match R6** — the six tables and columns from Task 1; `competency_skills` replaced by `profile_competency_skills (profile_competency_id → profile_competencies ON DELETE CASCADE, skill_id, relevance_weight numeric(6,5))`; `level_expectations`/`scenario_seeds` on `profile_competencies`; version-level `target_level_expectations` and `assessment_criteria` removed; `display_name`/`description` copied onto versions.

- [ ] **Step 4: Verify**

Run: `rtk grep -n "publish-career-profiles" .github/workflows/deploy.yml docs/DEPLOYMENT_OPERATIONS.md` → both files match; `rtk grep -n "competency_skills" docs/database/schema.sql docs/DATABASE_SCHEMA.md` → only `profile_competency_skills`. Then the full suites: `rtk dotnet test` and `cd web && rtk vitest run` → PASS.

- [ ] **Step 5: Commit**

```bash
rtk git add .github/workflows/deploy.yml docs/DEPLOYMENT_OPERATIONS.md docs/DATABASE_SCHEMA.md docs/database/schema.sql
rtk git commit -m "ci(career-profiles): publish step and docs (R7, R15, R16)"
```
