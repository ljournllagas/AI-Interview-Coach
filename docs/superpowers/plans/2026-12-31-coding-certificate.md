# Coding Lab Certificate Implementation Plan

**Status:** approved
**Spec:** docs/superpowers/specs/2026-12-31-coding-certificate-design.md

> To execute or resume this plan, invoke /planning.

**Goal:** A learner who passes every challenge of a Coding Lab track, with 75% on their own, creates, prints and deletes a certificate, with no AI call.

**Architecture:** A pure rules class reads first passes and first solution views. One service stores a copy of the facts in a new table `certificates`. Deletion, export, reset and the restore script treat it like other personal data. The web adds a card on `/progress`, a page `/certificates/{id}`, a warning in Coding Lab and a sentence in the delete-all dialog.

## Global Constraints

- The repository is public. No personal detail of the owner or of a user goes into code, docs, test data or commit messages. Test names are made up (`Ada`, `J.R. Smith`).
- Do not add, commit or delete `.impeccable/`.
- Do not merge to `main`, deploy, or start a paid AI run.
- Never log `holder_name` (R21). Add no logger to `CertificateService`.
- UI texts come from handoff sections F9.3, F9.5 and F9.6 exactly, and from the spec.
- Banned words (R38), outside the box "What this does not say": certified, certification, qualified, accredited, verified skills, expert, passed the interview, ready to be hired, job-ready, hired, guaranteed, official. No score of the learner.
- Read the matching guide in `web/node_modules/next/dist/docs/` before Next.js code.
- No new package.

## Choices

- `DeletionService` deletes a certificate, because it already owns tombstones. `CertificateService` does the rest.
- The unique key with `coalesce` is raw SQL in the migration, because EF cannot express it. The model snapshot does not hold it.
- `facts` is a `jsonb` text column that holds one serialized record.
- The languages of a track are sorted by ordinal order.
- A test-only route `POST /api/v1/test/coding-passes` seeds passes for e2e. It is mapped only with `TestReset:Enabled`, like the reset.
- The 10 second limit is `AbortSignal.timeout` on the two calls. `apiFetch` does not change.
- The line "That was the last one" shows only when the app knew the state before the run and it was not `earned`.
- The restore script prints `certificates=` between `resumes=` and `accounts=`.
- The delete dialog of a certificate asks "Delete this certificate?" and says "This removes the certificate, your name on it and its code. Your Coding Lab results stay." The spec gives no text.

## Review Focus

- A pass at the same time as the first view is not an own pass, and the POST reads under the lock (Tasks 1, 2).
- A tombstone of the type `certificate` that one list of the script does not know stops a restore (Task 3).
- The confirm step must never drop a warning while the state loads or after it fails (Task 6).
- The name leaves with every delete path, and no log holds it (Task 3).
- The landscape rule must not change how other pages print (Task 5).

---

### Task 1: Certificate rules

**Covers:** R1, R2, R3, R4, R5, R8, R12, R16

**Files:**
- Create: `src/InterviewCoach.Application/Certificates/CodingCertificateRules.cs`
- Test: `tests/InterviewCoach.UnitTests/Certificates/CodingCertificateRulesTests.cs`

**Interfaces:**
- Consumes: nothing.
- Produces:

```csharp
namespace InterviewCoach.Application.Certificates;

public sealed record CodingTrackResult(
    int Total,
    int OwnNeeded,
    IReadOnlyList<string> PassedKeys,
    int OwnPassed,
    IReadOnlyList<string> OpenedBeforePass,
    string? NextChallengeKey,
    DateTimeOffset? FirstPassAt,
    DateTimeOffset? LastPassAt)
{
    public bool Earned { get; }      // Total > 0, all passed, OwnPassed >= OwnNeeded
    public bool NotPossible { get; } // OpenedBeforePass.Count > Total - OwnNeeded
}

public static class CodingCertificateRules
{
    public static CodingTrackResult Evaluate(
        IReadOnlyList<string> challengeKeys, // in the order for NextChallengeKey
        IReadOnlyDictionary<string, DateTimeOffset> firstPassAt,
        IReadOnlyDictionary<string, DateTimeOffset> firstViewedAt);

    // "created", "not_possible", "earned", "in_progress", "none": the first that applies.
    public static string State(CodingTrackResult track, bool hasCertificate);

    // R13 for one track.
    public static bool ClosedByDataDeletion(CodingTrackResult track, bool hasCertificate);

    // The trimmed name, or null when R16 refuses it. Counts code points, as varchar(60) does.
    public static string? NormalizeName(string? name);

    // XXXX-XXXX-XXXX-XXXX from RandomNumberGenerator.
    public static string NewCode();
}
```

Notes: `OwnNeeded = (total * 3 + 3) / 4`. A full stop is allowed when the next character is a space or the end, or when the character before it is one letter (with its marks) that has no letter before it. A space is only U+0020.

- [x] **Step 1: Write the failing tests:**
  - 8 challenges all passed: 5 own → not earned; 6 own → earned; 7 own → earned. 9 challenges: 6 own → not earned; 7 own → earned.
  - View before the pass, and at the same time as the pass → not own. View 1 µs after the pass, and no view → own.
  - Lost = a view with no own pass, also with no pass at all. 8 challenges: 2 lost → `NotPossible` false; 3 lost → true.
  - No challenge → `Earned` false, `State` = `none`. No pass → `none`; one pass → `in_progress`.
  - `State` order: certificate → `created` even when lost > 2.
  - `PassedKeys` and `OpenedBeforePass` hold only keys of the track, and `NextChallengeKey` is the first key with no pass, else null.
  - `ClosedByDataDeletion`: 8 challenges, 3 passed, no certificate → true; 2 passed → false; 2 passed and 1 other opened → true; already not possible and no certificate → false; certificate and 8 passed → true.
  - `NormalizeName` accepts `"  Ada  "` → `Ada`, `Zoë Núñez`, a name with a combining mark, `O'Neil`, `O’Neil`, `Anne-Marie`, `J.R. Smith`, `J.R.R. Tolkien`, `Smith Jr.`, `李雷`, and 60 letters. It refuses null, `""`, `"A"`, 61 letters, `example.com`, `"..."`, `"- -"`, `Ada3`, `Ada_B`, a tab, a line break.
  - `NewCode()` 200 times matches `^[A-HJ-NP-Z2-9]{4}(-[A-HJ-NP-Z2-9]{4}){3}$` with 200 different values.
- [x] **Step 2: See them fail.** Run `dotnet test tests/InterviewCoach.UnitTests --filter FullyQualifiedName~CodingCertificateRules`. Expected: build FAIL, the class does not exist.
- [x] **Step 3: Implement** the signatures above.
- [x] **Step 4: See them pass.** Same command. Expected: PASS.

**Ruling:** the test commands run as `dotnet test --project <project> --filter-class "*Name"` in all tasks — the repo uses Microsoft.Testing.Platform, which does not take `--filter FullyQualifiedName~`.

---

### Task 2: Table, service and API

**Covers:** R6, R7, R9, R10, R11, R13, R14, R15, R17, R19, R20, R21, R43

**Risk:** high — new table, new API contract, concurrency.

**Files:**
- Create: `src/InterviewCoach.Application/Certificates/CertificateContracts.cs`, `src/InterviewCoach.Domain/Certificates/Certificate.cs`, `src/InterviewCoach.Infrastructure/Persistence/Configurations/CertificateConfiguration.cs`, `src/InterviewCoach.Infrastructure/Certificates/CertificateService.cs`, `src/InterviewCoach.Api/Endpoints/CertificateEndpoints.cs`, a migration `CodingCertificates` in `src/InterviewCoach.Infrastructure/Persistence/Migrations/`
- Modify: `src/InterviewCoach.Infrastructure/Persistence/AppDbContext.cs`, `src/InterviewCoach.Api/Program.cs`, `src/InterviewCoach.Api/appsettings.json`, `src/InterviewCoach.Api/appsettings.Development.json`, `scripts/e2e-up.sh`, `scripts/e2e-up.ps1`
- Test: `tests/InterviewCoach.IntegrationTests/Certificates/CertificateEndpointTests.cs`, `tests/InterviewCoach.IntegrationTests/Persistence/CodingCertificatesMigrationTests.cs`, `tests/InterviewCoach.IntegrationTests/Persistence/InitialMigrationTests.cs` (add `"certificates"` to the list of `Creates_exactly_expected_tables`)

**Interfaces:**
- Consumes: `CodingCertificateRules` (Task 1), `CodingChallengeCatalog.Challenges`, `ScoreEventWriter.LockAsync`, `DocumentResults.ToHttp`, `AntiforgerySetup.Filter`.
- Produces:

```csharp
// Domain
public sealed class Certificate : IUserOwned
{
    public const string CodingTrack = "coding_track";
    public const string PracticeInterview = "practice_interview";
    public Guid UserId; public Guid Id; public string Kind; public string CareerProfileKey;
    public string? TargetLevel; public string HolderName; public string Code; public string Facts;
    public int RulesVersion; public DateTimeOffset IssuedAt;   // all { get; set; } properties
}
// AppDbContext
public DbSet<Certificate> Certificates => Set<Certificate>();

// Application/Certificates/CertificateContracts.cs
public sealed record CodingCertificateFacts(string TrackName, IReadOnlyList<string> Languages,
    int Total, int OwnPassed, DateTimeOffset FirstPassAt, DateTimeOffset LastPassAt);
public sealed record CertificateView(Guid Id, string Kind, string CareerProfileKey, string HolderName,
    string Code, DateTimeOffset IssuedAt, CodingCertificateFacts Facts);
public sealed record CodingTrackView(string CareerProfileKey, string TrackName, string State, int Total,
    IReadOnlyList<string> PassedKeys, int OwnPassed, int OwnNeeded,
    IReadOnlyList<string> OpenedBeforePass, string? NextChallengeKey);
public sealed record CertificateListView(bool Enabled, IReadOnlyList<CertificateView> Certificates,
    CodingTrackView? Track, IReadOnlyList<string> ClosedByDataDeletion);
public sealed record CreateCertificateInput(string? Kind, string? CareerProfileKey, string? TargetLevel, string? HolderName);
public sealed record CertificateNameInput(string? HolderName);
public sealed record CreatedCertificate(CertificateView Certificate, bool IsNew);
public static class CertificateErrors   // (int Status, string Code, string Detail)
{
    NotFound   = (404, "CERTIFICATE_NOT_FOUND",   "Certificate not found.");
    NotOffered = (409, "CERTIFICATE_NOT_OFFERED", "Certificates are not offered now.");
    NotEarned  = (409, "CERTIFICATE_NOT_EARNED",  "You have not earned this certificate yet.");
}

// Infrastructure
public sealed class CertificateService(AppDbContext db, TimeProvider clock, IConfiguration configuration)
{
    Task<CertificateListView> ListAsync(string? careerProfileKey, CancellationToken ct);
    Task<DocumentOutcome<CreatedCertificate>> CreateAsync(CreateCertificateInput? input, CancellationToken ct);
    Task<DocumentOutcome<CertificateView>> GetAsync(Guid id, CancellationToken ct);
    Task<DocumentOutcome<CertificateView>> RenameAsync(Guid id, CertificateNameInput? input, CancellationToken ct);
}
```

Routes under `/api/v1/certificates`, `RequireAuthorization()`, with a group filter that sets `Cache-Control: no-store` (as `ProjectEndpoints`): `GET ""`, `POST ""` (201 with `Location` when `IsNew`, else 200; antiforgery), `GET /{id:guid}`, `PUT /{id:guid}/name` (antiforgery). The POST body and the responses are the records above in camelCase. A wrong name gives a validation problem with the field `holderName`. Another wrong input gives the fields `kind` or `targetLevel`.

Table: columns `id uuid default gen_random_uuid()`, `user_id`, `kind varchar(30)`, `career_profile_key varchar(80)`, `target_level varchar(20) null`, `holder_name varchar(60)`, `code varchar(19)`, `facts jsonb`, `rules_version int`, `issued_at timestamptz`. Constraints `ck_certificates_kind` (`kind IN ('coding_track', 'practice_interview')`), `ck_certificates_target_level` (`(kind = 'practice_interview') = (target_level IS NOT NULL)`), unique `ux_certificates_code`, and raw SQL `CREATE UNIQUE INDEX ux_certificates_user_kind_profile_level ON certificates (user_id, kind, career_profile_key, coalesce(target_level, ''));`. The foreign key to `users` cascades, as for other `IUserOwned` tables.

Service notes: a pass is `Status == CodingStatus.ToWire(CodeExecutionStatus.Passed) && PassedTests == TotalTests`; the first pass is the minimum `CreatedAt` per challenge. Views come from `db.CodingSolutionOpens`. A track is the catalog challenges of one `CareerProfileKey`, ordered by `Key` (ordinal); its name is `CareerProfileDisplayName`. `CreateAsync`: check the input, then in one transaction take `ScoreEventWriter.LockAsync`, then look for the existing row, then the setting `Features:CodingCertificates` (read on each call), then the rules, then insert.

- [x] **Step 1: Write the failing migration test** (pattern: `GuidedProjectMigrationTests`): the table is absent before `_CodingCertificates`; after it, one `coding_track` row inserts; a second row of the same user, kind and profile fails with a unique violation; the same `code` for another profile fails; `kind = 'other'`, `coding_track` with a level, and `practice_interview` without one fail with a check violation; a `practice_interview` row per level inserts; deleting the user removes the rows; `Down` drops the table.
- [x] **Step 2: Write the failing endpoint tests** (collection `api-progress`; `factory.WithConfig` or `UseSetting("Features:CodingCertificates", …)`; seed `CodingAttempts` and `CodingSolutionOpens` with `factory.CreateDbContextForUser`):
  - Without sign-in each route gives 401; a POST or PUT without the token gives 400 and stores nothing; each response has `Cache-Control: no-store`.
  - GET for a track: nothing passed → `state` `none`, `total` 9 for `dotnet-backend-engineer`, `ownNeeded` 7; after passes → `passedKeys`, `ownPassed`, `openedBeforePass`, `nextChallengeKey` in `PublicViews` order; 3 lost → `not_possible`; no key, `engineering-manager` and feature off → `track` null and, when off, `enabled` false and `closedByDataDeletion` empty; 3 passed → `closedByDataDeletion` holds `.NET Backend Engineer`.
  - POST: 6 own of 8 → 201, `facts` with track name, `["python"]` or `["csharp"]`, total, own passes, first and last pass times; 5 own → 409 `CERTIFICATE_NOT_EARNED`; a failed attempt or `passed_tests < total_tests` is no pass; a view after the pass changes nothing; second POST → 200 with the same `id` and `code`, also with the feature off; feature off and no row → 409 `CERTIFICATE_NOT_OFFERED`; `kind` `practice_interview`, a `targetLevel`, and `example.com` → 400 (the name with the field `holderName`); no or unknown `careerProfileKey` → 409 `CERTIFICATE_NOT_EARNED`; no AI key and no AI consent are needed.
  - Two POSTs at the same time (`Task.WhenAll`) → one 201, one 200, one row, one code.
  - A later failed attempt and a later view leave `facts` unchanged.
  - GET by id and PUT name work with the feature off; PUT with a wrong name → 400 and the old name stays; user B gets 404 for GET and PUT of user A's id and the list of B is empty.
  - The stored `facts` JSON has only the six properties of `CodingCertificateFacts`.
  - A captured log of create and rename does not contain the name.
- [x] **Step 3: See them fail.** Run `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~Certificate"`. Expected: build FAIL.
- [x] **Step 4: Implement** the signatures. Create the migration with `dotnet ef migrations add CodingCertificates --project src/InterviewCoach.Infrastructure --startup-project src/InterviewCoach.Api --output-dir Persistence/Migrations`, then add the raw index SQL to `Up`. Set the setting `false` in `appsettings.json`, `true` in `appsettings.Development.json`, `scripts/e2e-up.sh` and `scripts/e2e-up.ps1`.
- [x] **Step 5: See them pass.** Run `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~Certificate|FullyQualifiedName~InitialMigration"`. Expected: PASS.

---

### Task 3: Deletion, export, reset and restore

**Covers:** R18, R22, R23

**Risk:** high — personal data and the restore path.

**Files:**
- Modify: `src/InterviewCoach.Infrastructure/Deletion/DeletionService.cs`, `src/InterviewCoach.Api/Endpoints/CertificateEndpoints.cs`, `src/InterviewCoach.Infrastructure/Users/AccountExportService.cs`, `src/InterviewCoach.Api/Endpoints/TestResetEndpoints.cs`, `scripts/replay-tombstones.mjs`
- Test: `tests/InterviewCoach.IntegrationTests/Certificates/CertificateDataTests.cs`, `tests/InterviewCoach.IntegrationTests/Endpoints/TestResetEndpointTests.cs`, `scripts/replay-tombstones.test.mjs`

**Interfaces:**
- Consumes: `db.Certificates`, `CertificateErrors.NotFound` (Task 2), `RecentSignIn.Filter`.
- Produces: `Task<DocumentOutcome<bool>> DeletionService.DeleteCertificateAsync(Guid id, CancellationToken ct)`; route `DELETE /api/v1/certificates/{id:guid}` → 204 (antiforgery, `RecentSignIn.Filter`); export property `certificates` (`id`, `kind`, `careerProfileKey`, `targetLevel`, `holderName`, `code`, `facts`, `rulesVersion`, `issuedAt`); ledger segment `certificates`, entity type `certificate`, audit event `certificate.deleted`.

- [x] **Step 1: Write the failing tests:**
  - DELETE with a sign-in older than 15 minutes (`issuedAt`) → 403 `REAUTH_REQUIRED` and the row stays. A fresh one → 204, no row, one tombstone row `certificate`, one audit event `certificate.deleted`, one ledger object `deletion-ledger/…/certificates/{id}.json`; works with the feature off; no token → 400; another user → 404 and the row stays.
  - Tombstone write fails → the existing tombstone error and the row stays (pattern: the deletion tests with a failing storage).
  - Export holds user A's certificate and not B's. "Delete all my data" removes A's rows only; the GET then gives no certificate and `not_possible` for the completed track, and a POST gives 409. Account deletion removes B's rows. All with the feature off.
  - Test reset leaves no row.
  - Script: a `certificate` tombstone validates; it sorts after `resume` and before `account` at one instant; `buildReplaySql` emits `DELETE FROM certificates WHERE id = … AND user_id = …` with the tombstone insert and the audit event `certificate.deleted`; `buildAllResetSql` holds `DELETE FROM certificates WHERE user_id = …`; the dry-run and result lines hold `certificates=1`.
- [x] **Step 2: See them fail.** Run `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~CertificateData|FullyQualifiedName~TestReset"` and `node --test scripts/replay-tombstones.test.mjs`. Expected: FAIL.
- [x] **Step 3: Implement.** `DeleteCertificateAsync` follows `DeleteResumeAsync` with no storage objects. `DeleteAllAsync` adds `db.Certificates.ExecuteDeleteAsync`. In the script change `ENTITY_TYPES`, `SEGMENT_BY_TYPE`, `TYPE_RANK` (resume 2, certificate 3, account 4), `LEDGER_KEY_PATTERN`, `auditDescriptor`, `buildReplaySql`, `buildAllResetSql`, `countByType` and both count lines.
- [x] **Step 4: See them pass.** Same commands, plus `--filter "FullyQualifiedName~Deletion|FullyQualifiedName~Export"`. Expected: PASS.

---

### Task 4: Progress card

**Covers:** R26, R27, R28, R29, R30, R31, R38

**Files:**
- Create: `web/src/lib/certificates/types.ts`, `web/src/lib/certificates/texts.ts`, `web/src/components/certificates/certificates-card.tsx`, `web/src/components/certificates/name-form.tsx`, `web/src/components/certificates/how-earned.tsx`
- Modify: `web/src/app/(app)/progress/page.tsx`
- Test: `web/src/components/certificates/certificates-card.test.tsx`, `web/src/app/(app)/progress/progress-page.test.tsx`

**Interfaces:**
- Consumes: the routes of Task 2; `apiFetch`, `serverApiJson`, `userMessage`, `formatManilaDate`, `languageLabel` of `@/lib/career-profiles/presentation`.
- Produces:

```ts
// types.ts: CodingCertificateFacts, CertificateView, CodingTrackView, CertificateListView
// with the camelCase fields of the C# records; TrackState = "none" | "in_progress" | "earned" | "created" | "not_possible".
// texts.ts
export function certificateTitle(certificate: CertificateView): string; // "Certificate of practice, {track} track, {date}"
export function challengeHref(challengeKey: string | null): string;     // "/coding?challenge={key}" or "/coding"
export const BANNED_WORDS: readonly string[];
// name-form.tsx
export function NameForm(props: { initialName: string; submitLabel: string;
  onSubmit: (holderName: string) => Promise<void>; onCancel?: () => void }): JSX.Element;
// how-earned.tsx
export function HowEarned(): JSX.Element; // <details> "How this is earned", closed
// certificates-card.tsx
export function CertificatesCard(props: { view: CertificateListView; profileName: string }): JSX.Element | null;
```

`CertificatesCard` renders `<section id="certificates">` with the heading "Certificates". It returns null when `!view.enabled && view.certificates.length === 0`. `NameForm` has the label "Your name, as you want it on the certificate.", starts with `initialName`, help "The app does not check this name.", and on a failure keeps the name and shows `fieldErrors.holderName[0]`, else `userMessage`. "Create my certificate" opens it; success does `router.push("/certificates/{id}")`. `HowEarned` says in plain words: pass every challenge of the track; hidden tests on the server decide; solve at least 75% before you open the solution (6 of 8, 7 of 9); a challenge whose solution you opened before your pass still needs a pass, and does not count as your own.

The page requests `/api/v1/certificates?careerProfileKey={selected.key}` with `.catch(() => null)`. It renders the card after the readiness section, or, with no readiness, after the self-rated section.

- [x] **Step 1: Write the failing tests:** each state shows the text and button of handoff F9.6 and F9.3 with the numbers of the view, and the link `/coding?challenge={nextChallengeKey}`; `created` shows no track part; no track and enabled → "{profile name} has no coding track, so it has no certificate."; off with a certificate → the list and no track part; off with none → nothing; the list line and "Open" → `/certificates/{id}`; the form starts empty, posts `{ kind: "coding_track", careerProfileKey, holderName }`, pushes on success, and on a 400 keeps the name and shows the message; "How this is earned" is closed; the rendered card holds no banned word in any state. Page: the card is after readiness when readiness exists, after self-rated practice without it, and a failed request leaves the page with no card.
- [x] **Step 2: See them fail.** Run `npx vitest run src/components/certificates "src/app/(app)/progress"` in `web/`. Expected: FAIL, module not found.
- [x] **Step 3: Implement.**
- [x] **Step 4: See them pass.** Same command, then `npx tsc --noEmit`. Expected: PASS.

---

### Task 5: Certificate page and print

**Covers:** R32, R33, R34, R35, R36, R37, R38

**Files:**
- Create: `web/src/app/(app)/certificates/[id]/page.tsx`, `web/src/components/certificates/certificate-sheet.tsx`, `web/src/components/certificates/certificate-actions.tsx`
- Modify: `web/src/lib/certificates/texts.ts`
- Test: `web/src/components/certificates/certificate-sheet.test.tsx`, `web/src/components/certificates/certificate-actions.test.tsx`

**Interfaces:**
- Consumes: `CertificateView`, `NameForm`, `HowEarned` (Task 4), `DeleteDialog`, `BrandLockup`, `serverApiJsonOrNull`.
- Produces:

```ts
export function languagesText(languages: string[]): string;         // "C#", "C# and Python"
export function datesText(facts: CodingCertificateFacts): string;   // "On {date}." or "Between {date} and {date}."
export function copyLine(certificate: CertificateView): string;     // R35, month and year in Asia/Manila
export function CertificateSheet(props: { certificate: CertificateView }): JSX.Element;
export function CertificateActions(props: { certificate: CertificateView }): JSX.Element;
```

The page renders `<style>{"@page { size: landscape; }"}</style>`, the sheet, then `print:hidden` content: "Only you can see this.", `HowEarned`, and the actions. A null response calls `notFound()`. The sheet is paper white with dark text in both themes, keeps its colors in print (`print-color-adjust: exact`), does not break across pages, and stacks at 320 px. The sheet holds, in order: brand mark, `h1` "Certificate of practice", "This records that", the name, the statement, the facts, "Issued {date} · Code {code}", the box "What this does not say", the foot "How this is earned: see Progress in the app." "Print or save as PDF" calls `window.print()`. "Copy a line for your CV" uses `navigator.clipboard.writeText`; on a failure it says "Couldn't copy. Copy this line yourself:" and shows the line. "Change name" shows `NameForm` with the current name, saves with `PUT …/name` and refreshes. "Delete" is `DeleteDialog` with `path` `/api/v1/certificates/{id}`, `title` "Delete this certificate?", `body` "This removes the certificate, your name on it and its code. Your Coding Lab results stay.", and `onDeleted` → `router.push("/progress")`. The sheet uses no `header`, `aside` or `nav` element, because the print styles of `globals.css` hide them.

- [x] **Step 1: Write the failing tests:** the sheet shows each part of handoff F9.5 as text with the heading as `h1`; "7 of 9 solved before opening the solution."; one date for both passes → "On …"; two languages → "C# and Python"; the box comes before the buttons in the document; the copied line is exact; a failed copy shows the message and the line; delete calls the route and pushes `/progress`; change name sends the PUT; the sheet, the actions and the line hold no banned word outside the box, and no "score".
- [x] **Step 2: See them fail.** Run `npx vitest run src/components/certificates` in `web/`. Expected: FAIL.
- [x] **Step 3: Implement.**
- [x] **Step 4: See them pass.** Same command, then `npx tsc --noEmit`. Expected: PASS. Print, 320 px and not-found are proved in Task 8 e2e.

**Ruling:** the page reads with `serverApiJson` and calls `notFound()` only on a 404 — with `serverApiJsonOrNull`, a server error would say that the certificate does not exist.

**Ruling:** the sheet draws `BrandTile` and the app name, not `BrandLockup` — the lockup's text color is a theme token and is unreadable on paper white in the dark theme. `nav.ts` also gets the header title "Certificate".

---

### Task 6: Coding Lab warning and last-pass line

**Covers:** R39, R40, R41, R42, R46, R47, R48, R49

**Files:**
- Create: `web/src/lib/certificates/use-track.ts`
- Modify: `web/src/lib/certificates/texts.ts`, `web/src/components/coding/coding-lab.tsx`
- Test: `web/src/components/coding/coding-lab.test.tsx`, `web/src/lib/certificates/texts.test.ts`

**Interfaces:**
- Consumes: `CertificateListView` (Task 4).
- Produces:

```ts
// texts.ts
// null = no line. `opened` is true when this solution was already loaded in this tab.
export function solutionWarning(track: CodingTrackView, challengeKey: string, opened: boolean): string | null;

// use-track.ts
export type TrackLoad =
  | { status: "loading" | "failed"; track: CodingTrackView | null } // track = last known one of this profile
  | { status: "ready"; track: CodingTrackView | null }
  | { status: "off"; track: null };
export function useCertificateTrack(profileKey: string | null, reload: number): TrackLoad;
```

`solutionWarning` returns null for `created` and `not_possible`, a key in `passedKeys` or in `openedBeforePass`, or `opened`. Else `left = (total - ownNeeded) - openedBeforePass.length - 1`: `left >= 1` → "If you open it now, this challenge no longer counts as solved on your own. You can open {left} more and still earn the certificate for this track."; `0` → "This is the last one that you can open and still earn the certificate for this track."; below 0 → "If you open it now, you can no longer earn the certificate for this track."

`useCertificateTrack` calls `GET /api/v1/certificates?careerProfileKey=…` with `{ signal: AbortSignal.timeout(10_000) }` when the key or `reload` changes, ignores a late answer for another key, and after `enabled: false` calls no more.

In `CodingLab`: the key is `activeChallenge.careerProfileKey`. Increase `reload` after each test run that returns and after each loaded solution. In the confirm block: `loading` → "Checking your certificate…", and "Reveal solution" has `aria-disabled` and ignores a press; `failed` → "Opening it can also cost you the certificate for this track."; `ready` → the warning; `off` → nothing. After a run that passed, when the known state before the run was not `earned` and the new state is `earned`, show under that result "That was the last one. You can create your certificate." with a link "Create my certificate" to `/progress?profile={key}#certificates`.

- [x] **Step 1: Write the failing tests:** `solutionWarning` for 2, 1, 0 and below 0 openings left, a passed key, an opened key, `opened`, `created`, `not_possible`, 8 and 9 challenges. Coding Lab: the confirm step holds each text; while the request hangs, "Checking your certificate…" and a press on "Reveal solution" sends no solution call; a rejected request → the general sentence, and run and reveal still work; after `enabled: false` no line and no second certificate call after a run; a profile change loads that profile; a run that turns `in_progress` into `earned` shows the line and the link; a run when already `earned` shows no line; a signal that aborts gives the general sentence.
- [x] **Step 2: See them fail.** Run `npx vitest run src/lib/certificates src/components/coding` in `web/`. Expected: FAIL.
- [x] **Step 3: Implement.** Keep the other tests of Coding Lab green: the API mock must answer the new route.
- [x] **Step 4: See them pass.** Same command, then `npx vitest run "src/app/(app)/coding"` and `npx tsc --noEmit`. Expected: PASS.

---

### Task 7: Delete-all dialog and privacy

**Covers:** R24, R25, R48

**Files:**
- Modify: `web/src/components/deletion/delete-all-data.tsx`, `web/src/app/privacy/page.tsx`, `docs/SECURITY_PRIVACY.md`
- Test: `web/src/components/deletion/delete-all-data.test.tsx`, the existing privacy page test

**Interfaces:**
- Consumes: `CertificateListView.closedByDataDeletion` (Task 4).
- Produces: nothing.

The body says that it deletes certificates. On open, the dialog calls `GET /api/v1/certificates` with `{ signal: AbortSignal.timeout(10_000) }`. While it runs, the confirm button has `aria-disabled` and a press does nothing. A non-empty list → "After this, you cannot get a certificate for these tracks: {names}." with the names joined by ", ". A failure → "After this, a track with 3 or more passed challenges cannot give a certificate." `/privacy` and `docs/SECURITY_PRIVACY.md` name the certificate and the name that the learner types on it, and say that nothing of it goes to Gemini.

- [x] **Step 1: Write the failing tests:** the body names certificates; two names show the sentence; an empty list shows neither sentence; a rejected request shows the general one; while the request hangs a press sends no DELETE; the existing flows still pass with the extra GET; the privacy text contains "certificate".
- [x] **Step 2: See them fail.** Run `npx vitest run src/components/deletion src/app/privacy` in `web/`. Expected: FAIL.
- [x] **Step 3: Implement.**
- [x] **Step 4: See them pass.** Same command. Expected: PASS.

---

### Task 8: End to end and documents

**Covers:** R37, R44, R45

**Files:**
- Modify: `src/InterviewCoach.Api/Endpoints/TestResetEndpoints.cs`, `web/e2e/accessibility-responsive.spec.ts`, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `docs/API_SPEC.md`, `docs/runbooks/restore-drill.md`, `docs/DEPLOYMENT_OPERATIONS.md`, `GLOSSARY.md`, `docs/PRODUCT_SPEC.md`, `docs/DESIGN_SYSTEM.md`, `docs/DECISION_LOG.md`, `docs/HANDOFF_ALL_PLANNED_FEATURES.md`
- Create: `web/e2e/certificate.spec.ts`
- Test: `tests/InterviewCoach.IntegrationTests/Endpoints/TestResetEndpointTests.cs`

**Interfaces:**
- Consumes: all tasks above.
- Produces: test-only `POST /api/v1/test/coding-passes` with `{ "challengeKeys": string[] }`, signed-in, mapped with the reset; it adds one passed attempt per key for the caller and returns 204; an unknown key gives 400.

The documents state: the table and schema version 2.20; the routes, codes and setting; the ledger type `certificate` and its count; that a restore applies the migrations and runs the script from the same commit, one that knows `certificate`; that after a code rollback to a release without the table, a user's rows are deleted by hand on "Delete all my data"; the terms Certificate, Track, Own pass, Lost challenge in `GLOSSARY.md`; D-173; handoff section 15 (F9 step A built, off in production).

- [x] **Step 1: Write the failing test** in `TestResetEndpointTests`: with `TestReset:Enabled` the route adds the rows for the signed-in user; without it the route is 404. Run `dotnet test tests/InterviewCoach.IntegrationTests --filter FullyQualifiedName~TestReset`. Expected: FAIL.
- [x] **Step 2: Implement** the route. See the test pass.
- [x] **Step 3: Write `web/e2e/certificate.spec.ts`:** sign in, seed all `dotnet-backend-engineer` keys but `distinct-in-order` (read the keys from `GET /api/v1/coding-challenges`), pass that one in the editor (as `leaderboards.spec.ts`), follow the line to Progress, create with the name "Ada Tester", see the page; then `page.pdf({ format, preferCSSPageSize: true })` for `A4` and `Letter` gives one page each with width > height; no horizontal scroll at 320 px; `/certificates/00000000-0000-0000-0000-000000000000` shows the not-found page; `/progress` printed after the certificate page is not landscape; delete returns to `/progress`. No request goes to an AI route. Add `/certificates/{id}` (seeded) to `accessibility-responsive.spec.ts`.
- [x] **Step 4: Run** `bash scripts/e2e-up.sh`, then `npx playwright test certificate accessibility-responsive critical-flows` in `web/`. Expected: PASS. If it fails, correct the code, not the assertion.
- [x] **Step 5: Write the documents.** Run `node web/scripts/check-citations.mjs`. Expected: no new error.

**Ruling:** ran the .NET tests with `--filter-class`, not `--filter FullyQualifiedName~` — the test platform does not accept the second form.
