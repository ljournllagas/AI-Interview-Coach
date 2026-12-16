# REST API Specification

**Base path:** `/api/v1` | **Authentication:** Google OIDC + secure cookie | **Format:** JSON

## 1. Conventions

- Same-origin API requests through the Cloudflare Worker.
- JSON request/response DTOs; `application/problem+json` for errors.
- UTC ISO-8601 timestamps.
- List routes return a bare JSON array unless the route says otherwise. Pagination is deferred: no list route is paginated yet, and interview history returns the full filtered list.
- Interview mutations (`create`, `start`, `pause`, `resume`, `complete`, `abandon`) take no `Idempotency-Key` header; the one-open rule and the lifecycle state rules make a retry safe. Answers use the body `answerId` as their idempotency key.
- Active-session updates use conditional writes instead of `ETag`/`If-Match`: an answer is written only while the Interview is still active and the Turn is unanswered and newest; the next Turn is inserted after re-reading the active status inside the transaction. A lost condition is 409 `INTERVIEW_INVALID_STATE`. Document edits use the `used_at` copy-on-write rule (§5).
- A retried `POST /interviews` after a lost response gets 409 `INTERVIEW_ALREADY_ACTIVE`; a retried `/complete` after success is an idempotent `200` with the latest `reportStatus`, and a retried `/abandon` gets 409 `INTERVIEW_INVALID_STATE` "This interview is already closed." The client treats a 409 as success and loads the open or closed Interview; the setup page redirects an open Interview to its room on load and the Dashboard resume card exposes it, which is the recovery path for a lost response.
- Do not return internal prompt text, API keys, provider credentials, or hidden rubric instructions.

## 2. Authentication

| Method | Route | Purpose |
|---|---|---|
| GET | `/auth/login` | Begin Google OIDC challenge; `returnUrl` must be a local path, anything else becomes `/` |
| GET | `/auth/signin-google` | OIDC callback; enforce verified allowlisted email |
| POST | `/auth/logout` | Clear local auth cookie and redirect to the sign-in page |
| GET | `/auth/me` | Current authenticated email; 401 when signed out or expired |

The allowlisted email is configuration, not a database user record. Every state-changing request (POST, PUT, PATCH, DELETE) requires the antiforgery token from `GET /api/v1/bootstrap` in the `X-CSRF-TOKEN` header; missing or invalid tokens get 400, and an expired session gets 401 first. Every deletion route additionally requires a sign-in from the last 15 minutes: the cookie's `issued_at` claim must be no older than 15 minutes, otherwise the request is 403 `REAUTH_REQUIRED` and nothing is deleted. Every API request must come through the Worker, which adds the origin secret header; any other request gets 403. There is no rate limiting (D-050).

## 3. Bootstrap and profile

| Method | Route | Purpose |
|---|---|---|
| GET | `/bootstrap` | App version, profile completeness, current AI consent, CSRF token and the budget summary (`capPhp`, `spentPhp`, `reservedPhp`, `remainingPhp`, `warning`) |
| GET/PUT | `/developer-profile` | Read/update the singleton Developer Profile |
| GET/PUT | `/settings` | Theme, monthly AI budget cap, default duration and consent metadata; the response keeps the `aiConsent` object and gains a `voiceConsent` object of the same shape |
| POST | `/settings/consent` | Accept the current AI notice version (`{ version }`); a stale version is 409 `CONSENT_VERSION_MISMATCH` |
| DELETE | `/settings/consent` | Withdraw AI consent |
| POST | `/settings/voice-consent` | Accept the current voice notice version (`{ version }`); a stale version is 409 `CONSENT_VERSION_MISMATCH` |
| DELETE | `/settings/voice-consent` | Withdraw voice consent |

`/bootstrap` also returns `voiceConsentState` (`never`/`current`/`outdated`/`withdrawn`) and `voiceConsentVersion` (the configured current voice notice version). `GET /settings` returns `voiceConsent` with `state`, `acceptedVersion`, `acceptedAt`, `withdrawnAt` and `currentVersion`.

The earlier `/settings/ai-budget` routes are superseded: `GET/PUT /settings` edits the cap (`monthlyBudgetPhp`, ₱500–₱1,000) and `GET /bootstrap` carries the live budget summary used for the 80% warning.

`DELETE /data` (§9) resets the singleton Developer Profile and `app_settings` in place. The next `GET /bootstrap` therefore returns `profileComplete: false` (the profile's name and current role are cleared) with `aiConsentState: never` (all three consent columns are null), and `GET /settings` returns the defaults: theme `system`, monthly cap ₱1,000 and default duration 30 minutes.

## 4. Career profiles and competencies

| Method | Route | Purpose |
|---|---|---|
| GET | `/career-profiles` | List selectable profiles and lifecycle status |
| GET | `/career-profiles/{profileKey}` | Read profile metadata and current published version |
| GET | `/career-profiles/{profileKey}/competencies` | Read competencies, skill mappings, and rubric dimensions for the published version |
| GET | `/career-profiles/{profileKey}/versions/{version}` | Read an immutable profile version for audit/history — **deferred, not implemented in Phase 1** |
| GET | `/skills` | List active skill catalogue entries (`key`, `displayName`) for skill selects |

Only published/active profiles are selectable for new interviews. Planned profiles may be returned as `planned` metadata but cannot be used to create sessions. Profile authoring/admin APIs are not required for the single-user MVP; initial profile data is shipped through reviewed seed data/migrations. `GET /career-profiles/{profileKey}/versions/{version}` is deferred (not implemented in Phase 1): Interview creation resolves and snapshots the published version server-side, and no client route reads profile versions.

## 5. Job descriptions

Job description text is 1–50,000 characters after trimming (stored trimmed); `title` and `company` are at most 200 characters each after trimming.

| Method | Route | Purpose |
|---|---|---|
| GET | `/job-descriptions?status=active\|archived` | List documents (default `active`), newest `updatedAt` first: `{ id, title, company, status, latestVersionNumber, analysisStatus, updatedAt }` |
| POST | `/job-descriptions` | `{ text }` creates the document and version 1, analyses it, and returns the detail shape with 201 and `Location` |
| GET | `/job-descriptions/{id}` | Detail: `{ id, title, company, status, latestVersion: { id, versionNumber, text, analysis, analysisStatus, analysisEdited, used, updatedAt } }` |
| PUT | `/job-descriptions/{id}` | `{ title, company, text }`, each optional; absent/null fields are unchanged; returns the detail shape |
| PUT | `/job-descriptions/{id}/versions/{versionId}/analysis` | Replace the analysis on the latest version; validated against the analysis schema and catalogue |
| POST | `/job-descriptions/{id}/analyze` | `{ force }` runs analysis (Retry when false, Re-analyse when true) and returns the detail shape |
| POST | `/job-descriptions/{id}/archive` | Archive; returns the detail shape |
| POST | `/job-descriptions/{id}/restore` | Restore; returns the detail shape |
| DELETE | `/job-descriptions/{id}` | Delete the document and all its versions; purges matching analysis cache rows; `204` |

Edits apply copy-on-write, not "a new immutable version on every PUT": an edit to the latest version changes that version in place while `used_at` is null, and creates version N+1 (copying the row) once it has been used. Editing a non-latest version is `DOCUMENT_VERSION_NOT_LATEST`. Text changes re-run analysis; with identical text (ignoring outer whitespace) the request changes nothing. Gemini failures never fail the request: the version is saved as `failed` or `consent_required` and Retry re-runs it. A JD's `title`/`company` are filled from the analysis until the user sets the title; an empty `title` clears that and lets the next analysis fill it again.

Analysis statuses: `pending`, `completed`, `failed`, `consent_required`. Error codes: `JOB_DESCRIPTION_NOT_FOUND` (404), `DOCUMENT_VERSION_NOT_FOUND` (404), `DOCUMENT_VERSION_NOT_LATEST` (409), `DOCUMENT_IN_USE` (409, an existing Interview references one of its versions), `REAUTH_REQUIRED` (403, sign-in older than 15 minutes), `DELETION_TOMBSTONE_FAILED` (502), `DELETION_STORAGE_FAILED` (502), and the existing AI codes from `ProblemMapping` when a Re-analyse fails over a good analysis. Validation problems name `text`, `title`, `company` or the first failing analysis path.

### Prep briefs

A Prep Brief is a saved job-specific preparation analysis generated from one Job Description latest version, an optional Resume version and the current published Career Profile's Progress evidence. It is stored in `prep_briefs`; it never modifies Interviews, Reports, Progress, Skill Assessments or budget reservations.

| Method | Route | Purpose |
|---|---|---|
| POST | `/job-descriptions/{id}/prep-briefs` | Generate and persist a new Prep Brief for `{ careerProfileKey, resumeVersionId? }`; `201` with `Location: /api/v1/prep-briefs/{id}` |
| GET | `/job-descriptions/{id}/prep-brief?careerProfileKey={key}&resumeVersionId={guid?}` | Return the newest Prep Brief matching the current inputs, or 404 `PREP_BRIEF_NOT_FOUND` |
| GET | `/prep-briefs/{id}` | Return a stored Prep Brief view or 404 `PREP_BRIEF_NOT_FOUND` "Prep brief not found." |

- Validation order for POST: (1) blank/missing trimmed `careerProfileKey` → 400 validation `careerProfileKey` "Choose a career profile."; (2) unknown Job Description → 404 `JOB_DESCRIPTION_NOT_FOUND` "Job description not found."; (3) unknown, planned, retired or non-current Career Profile → 404 `CAREER_PROFILE_NOT_FOUND` "Career Profile not found."; (4) AI consent not current → 403 `CONSENT_REQUIRED` "AI consent is required."; (5) latest Job Description version (`latest_version_number`) not `analysis_status = completed` with non-null `analysis` → 409 `PREP_BRIEF_INPUT_NOT_READY` "Analyse the job description and resume before generating a prep brief."; (6) when `resumeVersionId` is supplied: unknown Resume Version → 404 `DOCUMENT_VERSION_NOT_FOUND` "Document version not found.", then a version whose analysis is not completed or null → 409 `PREP_BRIEF_INPUT_NOT_READY`. Malformed UUID/JSON is a 400 binding validation. The nested GET runs steps 1, 2, 3, 5, 6 in that order and skips only step 4 (reading a stored brief does not call AI, so AI consent is not checked). All three routes require authentication; only POST requires the antiforgery header.
- Input hash and matching: `inputHash` is the lowercase hex SHA-256 of the UTF-8 `PrepBriefPrompts.UserContent(input)`. Nested GET recomputes it from current documents and Progress and returns the newest row matching exact `job_description_version_id` (the latest Job Description version), `career_profile_id`, `resume_version_id` (null equality), `input_hash`, `prompt_version = prep-brief-2` and `model_id = Gemini:ReasoningModelId`, ordered `createdAt` descending then `id` descending. A changed title, company, text, analysis, Progress evidence (including newly evaluated Practice Drills), prompt version or model misses until regenerated; `GET /prep-briefs/{id}` still returns stored older briefs by id. Every POST creates a new row (regeneration is explicit); no unique constraint prevents duplicates, and reads pick the newest.
- Prompt input: editable Job Description title and company (trimmed, empty string when unset, each bounded 200), version number, raw Job Description text (cap 12000), Job Description analysis JSON (cap 8000), optional Resume name (cap 200), version, raw extracted text (cap 12000) and analysis JSON (cap 8000), and a deterministic Progress summary (cap 4000). The Progress summary emits `Practice drills:` first, built from up to 5 evaluated `practice_drills` rows for the profile ordered `evaluated_at` descending then `id` descending: empty `Practice drills: None.`, otherwise per drill `- {question capped 200} ({question_type capped 40})`, `  Weaknesses: {up to 3 trimmed non-blank distinct weaknesses each capped 200 joined "; " or None.}`, `  Scores: {up to 5 assessed numeric dimension scores `DisplayName: N.N` each capped 80 joined "; " or None.}`; malformed/wrong-shape stored evaluation JSON contributes no weaknesses/scores without failing. The remaining summary follows: Career Profile display name, completed report count, dimension averages, recurring gaps, skills/proficiency. `UserContent` always emits exactly five fenced untrusted blocks (BEGIN/END markers: JD text, JD analysis, resume text or "No resume version was selected.", resume analysis or "No resume analysis.", progress summary); marker occurrences inside values become "[data marker removed]"; truncation keeps `(limit - 1)` chars plus "." without splitting UTF-16 surrogate pairs. Prompt version `prep-brief-2`; operation id `prep-brief:{jobVersionId}:gen:{8 lowercase hex}`; `task_alias = gemini.text.reasoning`; `InterviewId = null`; each call records its own usage-ledger row; no Interview budget reservation is created.
- Output normalization (`PrepBriefValidation.Normalize`): summary trimmed and capped 1000 (non-empty required); requirements up to 15, each requiring non-empty requirement/action and valid `importance ∈ required|nice_to_have|responsibility` and `status ∈ strong|partial|gap`, strings capped requirement 300, resumeEvidence 500, interviewEvidence 500, action 400, blank evidence becoming "No resume evidence." / "No interview evidence yet."; gaps up to 5 with valid `priority ∈ high|medium|low`, non-empty title/action, capped title 200/why 500/action 400, case-insensitive duplicate titles dropped; likely questions up to 10 with valid `kind ∈ technical|behavioral`, non-empty question, capped question 300/focus 120 (blank focus "General"); study actions up to 8 trimmed, capped 300, ordinal duplicates dropped. Requirements, questions and study actions must remain non-empty; gaps may be empty; empty summary or any required section empty → no row written and 502 `AI_OUTPUT_INVALID` "The AI provider returned output that could not be used.". Any `AiException` maps to its existing AI error (403/409/502/503) and writes no row.
- View: `{ id, jobDescriptionId, jobDescriptionVersionId, jobDescriptionTitle, jobDescriptionVersionNumber, resumeId, resumeVersionId, resumeName, resumeVersionNumber, careerProfileKey, careerProfileDisplayName, content: { summary, requirements, gaps, likelyQuestions, studyActions }, createdAt, updatedAt }`. `jobDescriptionTitle` falls back to "Untitled job description"; resume fields are null when generated without a resume; `careerProfileDisplayName` is the current published version display name; when no current published version exists it falls back to the newest `CareerProfileVersion` by `version_number` then `published_at` descending, then to the `career_profiles` row display name, then the empty string.
- Isolation and deletion: prep_briefs cascade on Job Description version and Resume version deletion and on `DELETE /data` through those document rows; no Interview/Progress/Report reads include them. `POST /prep-briefs/{id}/practice-drills` creates a Prep Brief Practice Drill without modifying the brief (see Practice Drills). Error codes: `PREP_BRIEF_NOT_FOUND` (404), `PREP_BRIEF_INPUT_NOT_READY` (409), plus the existing job/profile/document/consent/AI codes. No document text, resume text, analyses, Progress evidence or model output is logged or placed in Problem Details.

## 6. Resumes and R2 uploads

Resume files are PDF or DOCX, at most 5 MB (5,242,880 bytes); extracted text is 1–50,000 characters after trimming and is rejected rather than truncated. `displayName` is 1–200 characters after trimming.

| Method | Route | Purpose |
|---|---|---|
| GET | `/resumes?status=active\|archived` | List resumes (default `active`), newest `updatedAt` first: `{ id, displayName, status, latestVersionNumber, extractionStatus, analysisStatus, updatedAt }` |
| POST | `/resumes/upload-intents` | `{ fileName, contentType, sizeBytes, sha256, resumeId? }` returns `{ uploadId, uploadUrl, requiredHeaders: { "Content-Type": … }, expiresAt }`: a presigned PUT to `incoming/<uuid>` valid 10 minutes. Nothing is written to the database. |
| POST | `/resumes/complete-upload` | `{ uploadId }` takes no `{id}`; verifies size, SHA-256 and file signature, extracts text, stores the file and version, then analyses it; returns the detail shape with 201 (200 on a replay) |
| GET | `/resumes/{id}` | Detail: `{ id, displayName, status, latestVersion: { id, versionNumber, originalFileName, contentType, fileSizeBytes, extractionStatus, extractionError, extractedText, analysis, analysisStatus, analysisEdited, used, updatedAt } }`. No R2 URL or object key is returned. |
| PUT | `/resumes/{id}` | `{ displayName }` renames the resume |
| PUT | `/resumes/{id}/versions/{versionId}/extracted-text` | `{ text }` edits the extracted text on the latest version (copy-on-write) and re-runs analysis |
| PUT | `/resumes/{id}/versions/{versionId}/analysis` | Replace the analysis on the latest version; validated against the analysis schema and catalogue |
| POST | `/resumes/{id}/analyze` | `{ force }` runs analysis on the latest version (Retry when false, Re-analyse when true) |
| POST | `/resumes/{id}/archive` | Archive; returns the detail shape |
| POST | `/resumes/{id}/restore` | Restore; returns the detail shape |
| DELETE | `/resumes/{id}` | Delete the resume, its versions, their R2 objects and matching analysis cache rows; `204` |

Upload intents reject a type other than PDF/DOCX (or an extension that does not match it) with `UPLOAD_INVALID_TYPE`, a size of 0 or over 5 MB with `UPLOAD_TOO_LARGE`, and an unknown `resumeId` with `RESUME_NOT_FOUND`. `complete-upload` rejects an invalid or expired token, or a missing object, size mismatch or hash mismatch, with `UPLOAD_INVALID`, and a signature mismatch with `UPLOAD_INVALID_TYPE`; a rejected object is deleted. Extraction outcomes are in `extractionStatus`/`extractionError`: `NO_TEXT`, `TOO_LONG` or `UNREADABLE`, and the file is kept. Editing extracted text or analysing a resume whose extraction did not complete returns `DOCUMENT_EXTRACTION_FAILED`; editing a non-latest version returns `DOCUMENT_VERSION_NOT_LATEST`. Edits apply the same copy-on-write rule as §5, and a resume's file is copied to the new version's own key. Gemini failures never fail the request. `DELETE /resumes/{id}` rejects a resume an existing Interview references with 409 `DOCUMENT_IN_USE`, and a failed object delete aborts with 502 `DELETION_STORAGE_FAILED` before any row is deleted.

## 7. Interviews

| Method | Route | Purpose |
|---|---|---|
| POST | `/interviews` | Create a `ready` interview, reserve budget, mark the selected document versions used, build the hidden plan |
| GET | `/interviews` | Interview history; filters by `status` and `careerProfileKey` |
| GET | `/interviews/{id}` | Interview detail with the coverage summary and the held reservation |
| POST | `/interviews/{id}/start` | Start a `ready` interview: text generates the opening Turn; voice requires current voice consent, writes no Turn and makes no AI call |
| POST | `/interviews/{id}/heartbeat` | Keep the interview active; `204`, or `200` when it ends at the Duration limit |
| POST | `/interviews/{id}/answers` | Save the answer to the newest unanswered Turn and generate the next Turn (idempotent by `answerId`) |
| POST | `/interviews/{id}/turns/{turnId}/evaluate` | Run or re-run the hidden evaluation for an answered Turn; scores only after Ended |
| POST | `/interviews/{id}/live-token` | Issue a locked one-use Live token for an active voice interview (§8) |
| POST | `/interviews/{id}/transcript-segments` | Persist ordered Live transcript segments and materialize Turns (§8) |
| POST | `/interviews/{id}/continue-in-text` | Flip an active voice interview to the text channel, generating the next Turn when needed (§8) |
| POST | `/interviews/{id}/pause` | Pause, add the final gap and release the reservation |
| POST | `/interviews/{id}/resume` | Resume within 7 days; re-reserve the remaining minutes |
| POST | `/interviews/{id}/complete` | End the interview, generate the report and reconcile the reservation; a repeat is an idempotent 200 |
| POST | `/interviews/{id}/abandon` | Abandon and release the reservation, keeping saved data |
| GET | `/interviews/{id}/transcript` | Transcript plus the Interview detail, for any status |
| GET | `/interviews/{id}/report` | Read the latest report and its per-question evaluations (Ended only) |
| POST | `/interviews/{id}/report/retry` | Retry a failed report, a stale pending report, or a missing version 1 |
| DELETE | `/interviews/{id}` | Delete a closed (`ended`, `abandoned`, `expired`) interview and its turns, evaluations, AI skill assessments, recommendation sources and reports; `204` |

The evaluation route keys on the Turn id, not the body `answerId`.

### Interview creation request contract

`POST /interviews` requires `careerProfileKey`, `targetLevel`, `mode` (`interview`/`learning`) and `channel` (`text`/`voice`). A voice interview stores prompt version `voice-live-2` and the configured Live model id, and its reservation is priced from the Live rate card at `AiBudget:LiveInputTokensPerMinute` (1500) and `AiBudget:LiveOutputTokensPerMinute` (750); a text reservation uses the reasoning model and the text token rates. `resume` and `ReserveAsync` price by the interview's own channel, and the reservation row carries that channel's model id. Optional inputs are `jobDescriptionVersionId`, `resumeVersionId`, `targetRoleTitle` (trimmed, at most 200 characters) and `durationLimitMinutes` (one of 15, 30, 45, 60, 90, 120; defaults to `app_settings.default_duration_minutes`). The API resolves the currently published, active profile version server-side; clients cannot submit their own rubric, weights, competencies, or profile snapshot. Text plans store prompt version `interview-turn-4`; evaluations store `answer-eval-4` and reports `report-3` (the voice instruction stays `voice-live-2`). Behavioral questions (`questionType = behavioral`) add a STAR instruction to the evaluation prompt: judge whether the answer gives a specific, believable example with the candidate's own actions and a clear result, and require the improved answer to follow Situation, Task, Action, Result. A profile version may include optional `codeWriting` in its question mix only when it declares the C# static-review capability (`.NET Backend Engineer` v2; AI Engineer v1 has none). Coding exercises are text-channel only: a voice plan removes `codeWriting` from the starting-level mix and renormalizes the remaining shares, so voice plans and turns never contain `codeWriting`; Python snippets in AI Engineer interviews stay prose discussion in the question text with no editor or execution. A `codeWriting` answer is submitted as the Turn answer text through the existing `/answers` route and is statically reviewed only; there is no compilation, execution or test runner. Example:

```json
{
  "careerProfileKey": "ai-engineer",
  "targetLevel": "senior",
  "jobDescriptionVersionId": null,
  "resumeVersionId": null,
  "targetRoleTitle": null,
  "mode": "interview",
  "channel": "text",
  "durationLimitMinutes": 45
}
```

`201 Created` returns the nested envelope `{ interview, latestTurn: null, ended: false }`, where `interview` is the detail shape below. Creation makes no AI call, reserves `reservationPhp`, marks the selected document versions `used_at` (a later edit copies the version), and requires the current AI consent (403 `CONSENT_REQUIRED`).

Validation, in order: missing `careerProfileKey` → 400 "Choose a career profile."; an unknown or unpublished profile → 404 `CAREER_PROFILE_NOT_FOUND`; `targetLevel`/`mode`/`channel` → "Choose a target level." / "Choose interview or learning." / "Choose text or voice."; a bad duration → "Choose a duration."; `targetRoleTitle` over 200 characters → "Use at most 200 characters."; an unknown or wrong-kind document version id → 404 `DOCUMENT_VERSION_NOT_FOUND`; missing consent → 403 `CONSENT_REQUIRED`. An open interview (`ready`, `active`, `paused`, `interrupted`) returns 409 `INTERVIEW_ALREADY_ACTIVE` after the lazy sweep, and a reservation that does not fit returns 409 `AI_BUDGET_LIMIT_REACHED`. A version whose Document Analysis is not `completed` is accepted with no weighting and no analysis text; archived documents remain usable. A missing `targetRoleTitle` defaults to the Job Description title, then the analysed title, then the Career Profile display name.

### Interview read and lifecycle routes

- `GET /interviews?status=all|ended|abandoned|expired&careerProfileKey={key}` applies the lazy sweep, then returns one row per Interview, newest `createdAt` first, as `[{ id, status, careerProfileKey, careerProfileDisplayName, targetLevel, mode, channel, durationLimitMinutes, activeSeconds, closedAt, createdAt, updatedAt, reportStatus }]`. `status` defaults to `all`; `closedAt` is `endedAt ?? abandonedAt ?? expiredAt` (null while open); `reportStatus` is the latest report version's status, or null when the Interview has none; `careerProfileDisplayName` is the Interview's snapshotted `career_profile_versions.display_name`, never the mutable profile row. An unknown `status` is a validation problem on `status` ("Use all, ended, abandoned or expired."), and an unknown `careerProfileKey` is one on `careerProfileKey` ("Choose a career profile.").
- `GET /interviews/{id}` returns `{ id, status, pausedReason, careerProfileKey, profileVersionNumber, rubricVersion, targetLevel, startingLevel, targetRoleTitle, mode, channel, durationLimitMinutes, activeSeconds, coverage, reservationPhp, createdAt, startedAt, endedAt, abandonedAt, expiredAt, lastSeenAt }`. `coverage` is `[{ competencyKey, displayName, weight, minutes }]` only; plan internals, difficulty, objectives and scenario seeds stay server-side. `reservationPhp` is the held estimate while the reservation is `reserved`, and `0` once it is `released` or `reconciled`.
- `POST /interviews/{id}/pause` (active only), `/resume` (paused or interrupted only), `/complete` (open or expired rows), `/abandon` and `/heartbeat` (active only) return the nested envelope `{ interview, latestTurn, ended }`, except heartbeat, which returns `204 No Content` normally and `200` with the envelope when it ends at the Duration limit. `ended` is true for `ended` and `abandoned`. `complete` returns `{ interview, latestTurn, ended: true, reportStatus }`, where `reportStatus` is `pending`/`completed`/`failed`, or null for an Ended interview with no report row; repeating `complete` on an Ended interview is an idempotent `200` with the latest `reportStatus`, while `abandoned` returns 409.
- Every read, list, create and action first applies the lazy sweep: an `active` interview stale for more than two minutes becomes `interrupted`, and a `ready`, `paused` or `interrupted` interview past its 7-day checkpoint window becomes `expired`; both release the reservation. `resume` applies only the stale check first so a stale room can resume; a row past the window returns 409 `INTERVIEW_RESUME_EXPIRED` and is left `expired`, while a row already `expired` returns 409 `INTERVIEW_INVALID_STATE`.
- Other invalid action/status combinations return 409 `INTERVIEW_INVALID_STATE` with fixed details: "Only an active interview can pause.", "Only a paused or interrupted interview can resume.", "This interview is already closed." for complete and abandon, and "Only an active interview can heartbeat.".
- Every `/interviews/{id}` and `/interviews/{id}/*` route returns 404 `INTERVIEW_NOT_FOUND` "Interview not found." for an unknown id, before any state check.
- `DELETE /interviews/{id}` runs the lazy sweep first, then returns 404 `INTERVIEW_NOT_FOUND` for an unknown id and 409 `INTERVIEW_NOT_CLOSED` "Finish or abandon the interview first." for an open one; a repeat delete of the same id is 404. An accepted delete writes the R2 tombstone, removes the row (turns, evaluations, AI skill assessments, recommendation sources and reports cascade), keeps manual skill assessments and learning recommendations (their interview ids become null), keeps the usage ledger and audit events, and clears `used_at` on document versions this was the last Interview to reference. It returns `204` with no body.

### Interview start, answers and transcript

- `POST /interviews/{id}/start` is allowed only on `ready`. Text makes one reasoning-model call for the opening Turn, targeting the plan's highest-weight competency (ties by plan order), and then one transaction sets `started_at`, `last_seen_at`, `last_checkpoint_at`, status `active` and inserts the opening Turn. On failure the ledger still records the attempt, no Turn is written and the Interview stays `ready`. Voice instead requires the voice consent state to be `current` (403 `VOICE_CONSENT_REQUIRED` "Accept the voice notice to start a voice session.", leaving the row `ready`), then the same conditional `ready → active` claim with no AI call, no Turn and `latestTurn: null`. A start on an already-`active` Interview returns the current envelope (newest Turn for text, null for voice) without a new call; when two starts race, the loser returns the winner's detail. Any other status returns 409 `INTERVIEW_INVALID_STATE` "Only a ready interview can start."
- `POST /interviews/{id}/answers` accepts `{ answerId, text? }`. `answerId` is a required UUID idempotency key unique per Interview ("Provide an answer id."); it is not the Turn's id. Validation runs in this order: `answerId` → replay lookup → status → `text`.
- A new answer requires `text` trimmed to 1-20,000 characters ("Write between 1 and 20,000 characters."), an `active` Interview, and the newest Turn unanswered. The answer is saved and committed before the AI call, so a provider failure never loses it. Not active returns 409 `INTERVIEW_INVALID_STATE` "This interview isn't active."; no unanswered newest Turn returns the same code with "There is no question to answer." The answer route adds the heartbeat gap, then `last_checkpoint_at` is set; an answer that arrives at or after the Duration limit is committed first, evaluates the final Turn, generates the report, then ends.
- A replay is identified by `answerId`, ignores `text`, and works for any status (including after `ended`), returning the current envelope. A replay retries generation only when the Interview is still `active`, its reservation is `reserved` and no later Turn exists; otherwise it makes no AI call. After a failed generation, the transcript's `answerId` lets the room re-post it (Continue).
- Each next Turn asks one reasoning call for the pre-chosen primary competency (follow-ups keep the answered competency and do not advance scheduling), validates the question/type, makes one bounded correction call, and persists the Turn. An invalid type or follow-up after correction falls back to the primary competency with the alphabetically first question type; an empty or oversized question is 502 `AI_OUTPUT_INVALID` with no Turn. When the turn's spend exceeds the reservation, the turn finishes, the reservation is released, `pausedReason` is `budget` and the status is `paused`.
- `GET /interviews/{id}/transcript` sweeps first and returns `{ interview: <detail shape>, turns: [{ id, sequence, question, answer, answerId, competencyKey, isFollowUp, questionType, createdAt, answeredAt }] }` in sequence order for any status. `answerId` is null only for a Turn with no answer; no rubric, plan internals or scoring instructions appear.
- `POST /interviews/{id}/turns/{turnId}/evaluate` (re)runs the hidden evaluation for an answered Turn. An unknown Interview returns 404 `INTERVIEW_NOT_FOUND`; an unknown Turn or a Turn from another Interview returns 404 `TURN_NOT_FOUND` "Turn not found."; a Turn with no answer returns 409 `TURN_NOT_ANSWERED` "Answer the turn first.". Zero usable dimensions returns 502 `AI_OUTPUT_INVALID` and writes no row. While the Interview is open the response is `{ status: "recorded" }` only; once Ended it also returns `evaluation` (`turnId`, `judgedLevel`, `competencyKey`, `dimensions`, `strengths`, `weaknesses`, `improvedAnswer`, `directive`). The evaluation prompt also returns per-skill assessments for the Turn competency's mapped skills (`skillKey`, `proficiency`, `confidence`, `evidence`); server normalization drops unmapped, duplicate or invalid entries and replaces the Turn's `source = "ai"` `skill_assessments` rows in the same transaction as the Evaluation save, so re-evaluation replaces rather than appends. Static code review applies to `codeWriting`, `codeReading`, `diagnoseDebug` or any turn whose question or answer contains code (including a `live_voice` turn with code) and never claims compilation, execution or passing tests.
- `GET /interviews/{id}/report` runs the lazy sweep, then returns `{ id, interviewId, version, status, assessedLevel, coveragePartial, report, evaluations, comparable, createdAt, updatedAt }` for an Ended Interview; `report` is null unless `completed` and `evaluations` are ordered by Turn sequence. An open Interview or a missing row returns 404 `REPORT_NOT_FOUND` "Report not found.". `comparable` is `[{ interviewId, endedAt, overall }]`: other ended Interviews with the same `careerProfileKey`, `targetLevel` and `rubricVersion` and `mode = interview`, excluding `ai_assessed` targets and the current Interview, newest 10 by `endedAt`. Each Interview counts only when its latest report attempt (`MAX(version)`) is `completed` with a numeric `overall`: an older completed report hidden by a newer failed or pending attempt is excluded (the same latest-attempt rule as `/progress/overview`). It is `[]` for a Learning Mode or `ai_assessed` current report, and `[]` unless the current report's latest status is `completed`; `POST /report/retry` returns the same `comparable` because it shares `ReportView`.
- `POST /interviews/{id}/report/retry` runs the lazy sweep. It retries a `failed` report that has an answered Turn, or a `pending` report older than two minutes (the stale row becomes `failed` and a new `max + 1` version is generated). An Ended Interview with no report row creates version 1. Any other state returns 409 `REPORT_NOT_FAILED` "This report can't be retried yet.".

### Practice drills

A Practice Drill is a separate entity (`practice_drills`), never an Interview row: it re-answers one graded question from an ended Interview or one likely question from a Prep Brief, and is isolated from Interview history, reports, comparable trends, Progress, budget reservations and Proficiency skill evidence. Five authenticated routes sit under `/api/v1`; all POSTs require the antiforgery header (§2).

| Method | Route | Purpose |
|---|---|---|
| POST | `/interviews/{id}/turns/{turnId}/practice-drills` | Create a ready Practice Drill from a graded Turn |
| POST | `/prep-briefs/{id}/practice-drills` | Create a ready Practice Drill from a Prep Brief likely question (`{ questionIndex }`) |
| GET | `/practice-drills/{id}` | Read a Practice Drill view |
| POST | `/practice-drills/{id}/answers` | Submit the drill answer and evaluate it |
| POST | `/practice-drills/{id}/evaluate` | Retry or read the drill evaluation |

- Interview creation takes no body. It checks in order: unknown Interview -> 404 `INTERVIEW_NOT_FOUND` "Interview not found."; missing Turn or Turn from another Interview -> 404 `TURN_NOT_FOUND` "Turn not found."; AI consent not current -> 403 `CONSENT_REQUIRED` "AI consent is required."; source Interview not `ended`, source Turn answer blank, or no stored AnswerEvaluation -> 409 `PRACTICE_DRILL_SOURCE_NOT_ELIGIBLE` "Only a graded question from an ended interview can be practised." On success it snapshots `question`, `competency_key`, `question_type`, `target_level` (from the Interview) and `judged_level` (from the stored Evaluation), sets `status = ready`, makes no AI call, does not create an Interview or reservation, does not block while another Interview is open, and may be called repeatedly for the same Turn. It returns 201 with `Location: /api/v1/practice-drills/{id}` and the view below.
- Prep Brief creation accepts `{ questionIndex }` (nullable integer). Validation order: (1) null/negative index -> 400 validation field `questionIndex` "Choose a likely question to practise."; (2) unknown Prep Brief -> 404 `PREP_BRIEF_NOT_FOUND` "Prep brief not found."; (3) AI consent not current -> 403 `CONSENT_REQUIRED` "AI consent is required."; (4) unreadable stored content (JSON parse error, null/partial `likelyQuestions`, null entry, blank trimmed question, or trimmed/lowercased kind not `technical`/`behavioral`) or index out of range -> 400 validation `questionIndex` "Choose a likely question from this prep brief."; (5) the Prep Brief's Career Profile has no version row -> 404 `CAREER_PROFILE_NOT_FOUND` "Career Profile not found.". On success it snapshots `question` (trimmed) and `question_type` (`technical`/`behavioral`) from the stored brief, uses the profile's current published version when present else the newest version by `version_number` desc then `published_at` desc, sets `competency_key = prep-brief`, `target_level = ai_assessed`, `judged_level = mid`, `source_prep_brief_id`, `source_question_index`, `source_interview_id = null`, `source_turn_id = null`, `status = ready`, makes no AI call, creates no Prep Brief modification/Interview/reservation/Progress row, and may be called repeatedly for the same question. It returns 201 with `Location: /api/v1/practice-drills/{id}` and the view below.
- The view is `{ id, status, sourceKind, sourceInterviewId, sourceTurnId, sourcePrepBriefId, sourceQuestionIndex, sourceJobDescriptionId, sourceInterviewTitle, careerProfileKey, careerProfileDisplayName, competencyKey, competencyDisplayName, question, questionType, targetLevel, judgedLevel, answer, answerId, answeredAt, evaluatedAt, evaluation, original, createdAt, updatedAt }`. `sourceKind` is `interview` or `prep_brief`. For Interview drills `sourceInterviewTitle` falls back to "Interview" when `targetRoleTitle` is blank and `competencyDisplayName` falls back to `competencyKey`; `original` is `null` unless `status = evaluated`, and then is `{ answer, evaluation }` from the source Turn and its stored Evaluation (same evaluation shape). For Prep Brief drills `sourceInterviewId`, `sourceTurnId` and `original` are always null; `sourceInterviewTitle` is the linked Job Description trimmed title or "Untitled job description"; `sourceJobDescriptionId` is the linked Job Description id; `competencyKey = prep-brief` and `competencyDisplayName = "Prep brief question"`. `status` is `ready`, `answered` or `evaluated`. `evaluation` is `null` unless `status = evaluated`, and then has `{ dimensions: [{ key, displayName, score, assessed, evidence }], strengths, weaknesses, improvedAnswer }` with no Directive. Both source kinds are returned by `GET /practice-drills/{id}`; unknown drill -> 404 `PRACTICE_DRILL_NOT_FOUND` "Practice drill not found.".
- `POST /practice-drills/{id}/answers` accepts `{ answerId, text }` (the existing `AnswerInput` shape). The authoritative order is: invalid `answerId` GUID -> 400 validation `answerId` "Provide an answer id."; unknown Drill -> 404 `PRACTICE_DRILL_NOT_FOUND`; same stored `answerId` -> 200 current view without validating `text`, changing the answer or calling AI (replay ignores `text`); different stored answer -> 409 `PRACTICE_DRILL_ALREADY_ANSWERED` "This drill already has an answer."; trimmed `text` outside 1-20,000 characters -> 400 validation `text` "Write between 1 and 20,000 characters."; atomically claim `ready -> answered` with a conditional update. If the claim loses a race, reload: missing row -> 404, same `answerId` -> 200 current view, otherwise 409 `PRACTICE_DRILL_ALREADY_ANSWERED`. The winner saves the answer and `answeredAt` before calling AI, then evaluates with the current Evaluation prompt (`answer-eval-4`, including the behavioral STAR instruction when `questionType = behavioral`), rubric and normalizer for the Drill's exact Career Profile version and competency (`TaskAlias = gemini.text.reasoning`, `InterviewId = null`, operation id `practice-drill:{drillId}:eval:{answerId}:gen:{8 hex chars}`). On success it persists `evaluation`, `modelId`, `promptVersion = EvaluationPrompts.PromptVersion`, `evaluatedAt`, sets `status = evaluated`, and returns 200 with the updated view. On AI failure (403 `CONSENT_REQUIRED`, 409 `AI_BUDGET_LIMIT_REACHED`, 502 `AI_OUTPUT_INVALID` or `AI_PROVIDER_ERROR`, 503 `AI_PROVIDER_TEMPORARILY_UNAVAILABLE`) it leaves the saved answer with `status = answered` and no evaluation so evaluation can be retried. Each provider call that returns usage metadata writes its own usage-ledger row through a child DI scope, so a recorded usage row survives a failed evaluation; consent/budget rejections or calls without usage metadata write none.
- `POST /practice-drills/{id}/evaluate` takes no body: unknown Drill -> 404 `PRACTICE_DRILL_NOT_FOUND`; `ready` -> 409 `PRACTICE_DRILL_NOT_ANSWERED` "Answer this question before evaluating."; `evaluated` -> 200 current view without AI; `answered` -> run the same evaluation and return the updated view or mapped AI error. Evaluation serializes per Drill with a transaction holding `SELECT ... FOR UPDATE` on the `practice_drills` row: a waiter that sees `evaluated` returns the view without another AI call; a missing row returns 404; `ready` returns 409; `answered` calls AI in a child scope so the lock transaction can roll back on failure without losing the usage-ledger row. The `ready -> answered` claim from `/answers` commits before the lock, so a concurrent `/evaluate` blocks until the in-flight evaluation settles. Duplicate `/answers` with the same `answerId` returns the current view immediately without waiting or AI.
- Drills never write `skill_assessments`, never change Proficiency, and are not returned by `GET /interviews`, Progress or learning-recommendation routes. No Interview budget reservation is created. Deleting the source Interview or Prep Brief cascades to its Practice Drills; deleting a Job Description or Resume version cascades through its Prep Briefs to their drills; `DELETE /data` removes Interviews and Prep Briefs and therefore their Practice Drills; reading a deleted Drill is 404 `PRACTICE_DRILL_NOT_FOUND`. Prep Brief drills create no Interview/reservation/Progress/skill rows.
## 8. Gemini Live and evaluation

| Method | Route | Purpose |
|---|---|---|
| POST | `/interviews/{id}/live-token` | Issue a short-lived, one-use ephemeral token with locked model/config constraints |
| POST | `/interviews/{id}/transcript-segments` | Persist Live transcript segments, materialize Turns, record Live usage and return the next steering note |
| POST | `/interviews/{id}/continue-in-text` | Flip an active voice interview to text without losing progress |
| POST | `/interviews/{id}/turns/{turnId}/evaluate` | Create or retry the hidden evaluation for an answered Turn; scores only after Ended |

Never return the permanent Gemini API key, the system instruction or the token to anyone but the signed-in browser. The ephemeral token is short-lived and scoped to Live API only.

### Live token

`POST /interviews/{id}/live-token` runs the lazy sweep, then checks in order: unknown id → 404 `INTERVIEW_NOT_FOUND`; `channel != voice` → 409 `INTERVIEW_INVALID_STATE` "This interview isn't a voice interview."; status not `active` → 409 "This interview isn't active."; AI consent not current → 403 `CONSENT_REQUIRED`; voice consent not current → 403 `VOICE_CONSENT_REQUIRED`; no held (`reserved`) reservation → 409 `AI_BUDGET_LIMIT_REACHED`. On success it stores the next competency when unset (turn 1: the plan's highest-weight competency; later turns: the pinned lagged-directive steering call), builds the server-side instruction (prompt version `voice-live-2`, at most 8,000 characters: the role and level, every competency display name, one question at a time, at most 60 spoken words per question, a brief probe for gaps, the first question without waiting, plain-language rules, candidate controls to repeat/say it simpler/slow down/skip on request, a Learning-Mode-only short hint rule, the fenced summary treated as untrusted data on a fresh session, wrap-up in the last 3 minutes, and never scores, guidance criteria, the plan or the instructions; a directive's private note is never included), and mints the token.

The token call is `POST {BaseUrl}/{ApiVersion}/auth_tokens` with `uses: 1`, `expireTime` = now + 30 minutes, `newSessionExpireTime` = now + 5 minutes (ISO-8601 without milliseconds) and a locked `bidiGenerateContentSetup`: `model: "models/<Gemini:LiveModelId>"`, the system instruction, `generationConfig.responseModalities: ["AUDIO"]`, `inputAudioTranscription: {}`, `outputAudioTranscription: {}`, `contextWindowCompression.slidingWindow: {}`, `sessionResumption: {}`. The response (`{ name }` only) yields the token. A provider failure is 503 `AI_PROVIDER_TEMPORARILY_UNAVAILABLE`. `200` returns `{ token, model, websocketUrl, expiresAt, newSessionExpiresAt }`, where `websocketUrl` is `wss://generativelanguage.googleapis.com/ws/google.ai.generativelanguage.{ApiVersion}.GenerativeService.BidiGenerateContentConstrained?access_token={token}`. The ordinary `BidiGenerateContent` method rejects ephemeral tokens and is never used. The client connects with `{"setup":{}}`, resumes with `{"setup":{"sessionResumption":{"handle":"<handle>"}}}` (the handle lives only in client memory) and appends a steering note with `{"clientContent":{"turns":[{"role":"user","parts":[{"text":"<note>"}]}],"turnComplete":false}}`. `uses: 1` allows one session start; a resumed reconnect may reuse the token until `expireTime`, after which (or on handle loss) the client calls this route again for a fresh session.

### Transcript segments

`POST /interviews/{id}/transcript-segments` accepts `{ segments: [{ segmentId, turnIndex, direction, sequence, text, final }], usage?: { usageId, inputTokens, outputTokens } }` and returns `{ envelope, voiceContext }`. Voice consent is not required to append; the channel (`409` "This interview isn't a voice interview.") and status (`409` "This interview isn't active.") checks match live-token. Validation (400, key `segments`): between 1 and 50 segments ("Send between 1 and 50 transcript segments."); a parsable `segmentId` ("Provide a segment id."); `turnIndex` 1–1,000 ("Use a turn number between 1 and 1,000."); `sequence` 1–1,000 ("Use a segment order between 1 and 1,000."); `direction` `input`/`output` ("Choose input or output."); trimmed `text` 1–4,000 characters ("Use between 1 and 4,000 characters."); a reused `segmentId` may not change its turn, direction or order ("Keep a segment's turn, direction and order."). Segments upsert by `(interview_id, segment_id)`; `final` is monotonic and a final row's text never changes, so a replayed batch is idempotent and a replayed partial after final is silently ignored for that row.

Inside one transaction, final segments materialize Turns in order: Turn N exists when N = `max(sequence) + 1` and final output segments for N exist; `question` is the final output text joined by `(sequence, created_at)` truncated to 4,000, `questionType` is `live_voice`, `isFollowUp` is always `false`, and `competencyKey` is the competency the server steered for that Turn (cleared once used, falling back to the pinned steering call). Final input segments for an existing unanswered Turn attach as its `answer` (joined the same way, truncated to 20,000, `answerId` = the first input segment's id, `answered_at` set) — including an answer that arrived before its question. Each accepted batch advances `last_checkpoint_at` and regenerates `voice_summary` (deterministic, at most 2,000 characters, coverage progress plus the last 4 Turns with questions capped at 300 and answers at 400, excerpts fenced). It does not change `last_seen_at` or `active_seconds`. After commit, each newly attached answer is evaluated (failures swallowed, and `answerId` remains the replay key). The next competency is then computed with the directive lagged one completed turn behind the last answered Turn — never the fresh directive that answer just produced — stored, and returned in `voiceContext` (at most 600 characters: the next competency's display name, objective and difficulty band only; no directive note, rubric, weights or scores), or `null` when no answer attached or the interview is no longer active. `usage` records one ledger row per `usageId` (`interview:<id>:live:<usageId>`, alias `gemini.live.voice`, counts clamped at zero, zero counts and unparsable ids ignored); Live spend counts toward the reservation, and an overrun pauses the interview with `pausedReason: budget` and suppresses `voiceContext`.

### Continue in text

`POST /interviews/{id}/continue-in-text` requires an active voice interview: a text interview returns 409 "This interview is already a text interview." and any other status (including `paused`, which the client resumes first) returns 409 "This interview isn't active.". It generates first and flips after: no Turn yet → the opening Turn draft; newest Turn answered → the next Turn through the text generation path; newest Turn unanswered → nothing generated. One transaction then conditionally flips `channel` to `text` (only the winner writes the generated Turn; a lost race returns the matching 409 and writes nothing). An AI failure returns the existing AI error (502/503) with the channel still `voice` and no Turn written, so the client can retry. The existing over-reservation rule then applies. The envelope is returned, and `GET /transcript` still returns Turns only, including the earlier voice Turns.

## 9. Progress, budget, deletion

| Method | Route | Purpose |
|---|---|---|
| GET | `/progress/overview?careerProfileKey={key}` | Performance and skill-gap summary for one career profile; profile key is required for profile-specific views |
| GET | `/progress/skills?careerProfileKey={key}` | Skill catalogue and assessment history scoped to a career profile |
| PUT | `/progress/skills/{skillId}/manual-level` | Manual proficiency change with explanation; request must include career profile context |
| GET | `/learning-recommendations?careerProfileKey={key}` | Prioritized learning activities for a career profile |
| POST | `/learning-recommendations/{id}/complete?careerProfileKey={key}` | Mark activity complete |
| DELETE | `/data` | Delete all application data; body `{ "confirm": "DELETE" }` |

### Progress and learning recommendations

All progress and recommendation routes require authorization, sit under `/api/v1`, and are scoped to the exact `career_profile_id` of the named current published profile; shared skills never copy assessments or proficiency between profiles. Every GET route, the manual-level body (`careerProfileKey`, `proficiency`, `explanation`) and the complete route's query `?careerProfileKey={key}` require a non-blank `careerProfileKey`: missing or blank returns 400 validation on `careerProfileKey` with "Choose a career profile.". An unknown, planned, retired or otherwise non-active profile returns 404 `CAREER_PROFILE_NOT_FOUND` "Career Profile not found.". Mutations (`PUT .../manual-level` and `POST .../complete`) require the antiforgery header (§2).

- `GET /progress/overview?careerProfileKey={key}` returns `{ careerProfileKey, displayName, profileVersionNumber, rubricVersion, completedReportCount, recentReports, comparable, latest, previous, delta, dimensions, recurringGaps }`. A report counts only when its ended Interview's latest report attempt (`MAX(version)`) is `completed` with a numeric `overall`; an older completed report hidden by a newer failed or pending attempt is excluded everywhere in the response. `recentReports` is the up to 10 newest completed reports for the profile (any mode/level), newest `endedAt` descending then `interviewId`, each `{ interviewId, endedAt, targetLevel, rubricVersion, mode, overall, comparable }`. The comparable cohort takes the newest completed Interview Mode report with `targetLevel != ai_assessed` as the selected target level and rubric version (if none: `comparable = []`, `latest = previous = delta = null`, `dimensions = []`); `comparable` is up to 10 matching completed reports (same profile, target level, rubric version, `mode = interview`, excluding `ai_assessed`), one per Interview using its latest attempt, ordered `endedAt` ascending then `interviewId`, each with `{ interviewId, endedAt, targetLevel, rubricVersion, overall, dimensions }`. `latest` is the newest cohort entry and `previous` the second-newest (null with fewer than two); `delta = round(latest.overall - previous.overall, 1)` only when both exist. `dimensions` averages only `assessed = true` numeric dimension scores across the cohort (one decimal away from zero), ordered by average ascending then key, each `{ key, displayName, score, assessedCount, latestInterviewId }`; `recurringGaps` groups trimmed `weaknesses` strings from completed Interview Mode reports (`targetLevel != ai_assessed`, once per report per string, case-insensitive with collapsed whitespace) into up to 4 entries `{ label, count, latestInterviewId }`, ordered by count descending then label ordinal. `completedReportCount` counts all ended Interviews for the profile whose latest attempt is completed with a numeric overall.
- `GET /progress/skills?careerProfileKey={key}` returns `{ careerProfileKey, displayName, profileVersionNumber, rubricVersion, skills }`. `skills` lists every active skill mapped through the current published profile version's competencies, once per skill, sorted by `displayName` then `skillKey`: `{ id, skillKey, displayName, category, competencies: [{ key, displayName }], proficiency, source, confidence, evidenceCount, qualifyingCount, lastAssessedAt, manualExplanation, history }`. `history` is newest `assessedAt` first (`createdAt`, then `id` descending tie-breaks), capped at 20, with `{ id, source, proficiency, confidence, evidence, explanation, assessedAt, interviewId, turnId, competencyKey }` and includes AI and manual rows. `evidenceCount` counts all AI rows for that profile and skill; `qualifyingCount` counts AI rows whose Interview is `ended`, `mode = interview` and `confidence` is `medium` or `high`; `lastAssessedAt` is the newest row of either source or null. Current `proficiency`: the newest manual row (`assessed_at`, `created_at`, `id` descending) wins with `source = "manual"`, `confidence = null` and `manualExplanation`; otherwise if at least 3 qualifying AI rows exist and the latest 3 come from at least 2 distinct Interviews, `proficiency` is the median of those 3 ranks (`beginner`=1 … `expert`=5), `source = "ai"`, `confidence` is `medium` if any of those 3 is `medium` else `high`; otherwise `proficiency`, `source` and `confidence` are null. Low-confidence and Learning Mode assessments are stored but never qualifying; historical evaluations are not backfilled, so skills start as "Not yet assessed". Manual rows never count as AI evidence. Skills removed by a newer published version stay stored but disappear from the catalogue until mapped again.
- `PUT /progress/skills/{skillId}/manual-level` accepts `{ careerProfileKey, proficiency, explanation }` and inserts one append-only `source = "manual"` row at server time (`assessed_at = created_at = now`), returning 200 with a single `SkillProgressView` object (not the list envelope). Validation order: profile required/known (400 validation on `careerProfileKey` / 404 `CAREER_PROFILE_NOT_FOUND`); skill exists and is mapped to the profile's current published version (otherwise 404 `SKILL_NOT_FOUND` "Skill not found."); `proficiency` is one of `beginner`/`basic`/`intermediate`/`advanced`/`expert` (400 validation on `proficiency` "Choose a proficiency level."); trimmed `explanation` length 1–500 (400 validation on `explanation` "Explain this change in 1 to 500 characters.").
- `GET /learning-recommendations?careerProfileKey={key}` returns a bare JSON array of active recommendations for that profile ordered by `recurrenceCount` descending, then `updatedAt` descending, then `id`: `{ id, careerProfileKey, competencyKey, competencyDisplayName, skillId, skillKey, skillDisplayName, title, activity, rationale, recurrenceCount, status, sourceInterviewId, createdAt, updatedAt, completedAt }` (nullable skill fields when unset; `competencyDisplayName` falls back to the key). Recommendations are materialized only when a report transitions to `completed` (see `docs/AI_INTEGRATION.md` §7), deduplicated per profile by a canonical SHA-256 key, reactivating a completed recommendation when its gap recurs; retries for the same Interview are no-ops and recurrence counts distinct source Interviews.
- `POST /learning-recommendations/{id}/complete?careerProfileKey={key}` validates the profile first, then finds the recommendation by id scoped to that profile. Success sets `status = completed`, `completed_at = now`, `updated_at = now` (an already-completed row returns the same 200 view unchanged) and returns the recommendation view. An unknown id or an id belonging to another profile returns 404 `LEARNING_RECOMMENDATION_NOT_FOUND` "Learning recommendation not found.". Completed recommendations are not returned by GET.
- Progress and recommendation responses never include hidden rubric text, system prompts, raw model output or private directive notes; returned evidence and recommendation fields are the stored user-facing values.

Every deletion route (interview, job description, resume, all data) requires a sign-in from the last 15 minutes: the cookie's `issued_at` claim must be no older than 15 minutes, otherwise the request is 403 `REAUTH_REQUIRED` "Sign in again to continue." and nothing is deleted or tombstoned. A wrong or missing `confirm` is 400 `CONFIRMATION_REQUIRED` "Type DELETE to confirm." and writes nothing. An accepted deletion writes the R2 tombstone (`deletion-ledger/YYYY/MM/<type>/<id>.json`) first, then the R2 files, then one transaction with the row deletes, the tombstone row and an id-only audit event. `DELETE /data` removes every interview (releasing a held reservation first), job description, resume and its R2 objects, every analysis cache row, all skill assessments (including manual rows), all learning recommendation sources and all learning recommendations, empties the Developer Profile in place, resets settings (theme `system`, budget 1,000, duration 30) and clears consent; it keeps the usage ledger, audit events, deletion tombstones, data protection keys, the skill catalogue and career-profile data. All deletions return `204` with no body.

## 10. Health endpoints

- `GET /health/live`: process liveness only.
- `GET /health/ready`: readiness including database connectivity and required configuration.
- Do not restart the API merely because Neon is temporarily unavailable; readiness should fail while liveness remains healthy.

## 11. Error codes

Use standard HTTP status and Problem Details. Domain error codes include:
- `AI_BUDGET_LIMIT_REACHED`
- `AI_BUDGET_RESERVATION_REQUIRED`
- `INTERVIEW_NOT_FOUND`
- `INTERVIEW_INVALID_STATE`
- `INTERVIEW_RESUME_EXPIRED`
- `INTERVIEW_ALREADY_ACTIVE`
- `UPLOAD_INVALID_TYPE`
- `UPLOAD_TOO_LARGE`
- `UPLOAD_INVALID`
- `DOCUMENT_EXTRACTION_FAILED`
- `JOB_DESCRIPTION_NOT_FOUND`
- `RESUME_NOT_FOUND`
- `DOCUMENT_VERSION_NOT_FOUND`
- `DOCUMENT_VERSION_NOT_LATEST`
- `AI_PROVIDER_TEMPORARILY_UNAVAILABLE`
- `AI_OUTPUT_INVALID`
- `AI_PROVIDER_ERROR`
- `TURN_NOT_FOUND`
- `TURN_NOT_ANSWERED`
- `REPORT_NOT_FOUND`
- `REPORT_NOT_FAILED`
- `PREP_BRIEF_NOT_FOUND`
- `PREP_BRIEF_INPUT_NOT_READY`
- `PRACTICE_DRILL_NOT_FOUND`
- `PRACTICE_DRILL_SOURCE_NOT_ELIGIBLE`
- `PRACTICE_DRILL_ALREADY_ANSWERED`
- `PRACTICE_DRILL_NOT_ANSWERED`
- `CONSENT_REQUIRED`
- `VOICE_CONSENT_REQUIRED`
- `CONSENT_VERSION_MISMATCH`
- `CONCURRENCY_CONFLICT`
- `INTERVIEW_NOT_CLOSED`
- `DOCUMENT_IN_USE`
- `CONFIRMATION_REQUIRED`
- `REAUTH_REQUIRED`
- `DELETION_TOMBSTONE_FAILED`
- `DELETION_STORAGE_FAILED`
- `CAREER_PROFILE_NOT_FOUND`
- `SKILL_NOT_FOUND`
- `LEARNING_RECOMMENDATION_NOT_FOUND`
- `CAREER_PROFILE_NOT_PUBLISHED`
- `CAREER_PROFILE_VERSION_UNAVAILABLE`
- `CAREER_PROFILE_JD_MISMATCH_WARNING`

Do not include sensitive transcript/document content in error messages or logs.
