# REST API Specification

**Base path:** `/api/v1` | **Authentication:** Google OIDC + secure cookie | **Format:** JSON

## 1. Conventions

- Same-origin API requests through the Cloudflare Worker.
- JSON request/response DTOs; `application/problem+json` for errors.
- UTC ISO-8601 timestamps.
- Use `Idempotency-Key` for create/submit/evaluate/complete operations.
- Use ETag/If-Match or row-version for updates to active sessions.
- Paginate history with cursor-based pagination.
- Do not return internal prompt text, API keys, provider credentials, or hidden rubric instructions.

## 2. Authentication

| Method | Route | Purpose |
|---|---|---|
| GET | `/auth/login` | Begin Google OIDC challenge; `returnUrl` must be a local path, anything else becomes `/` |
| GET | `/auth/signin-google` | OIDC callback; enforce verified allowlisted email |
| POST | `/auth/logout` | Clear local auth cookie and redirect to the sign-in page |
| GET | `/auth/me` | Current authenticated email; 401 when signed out or expired |

The allowlisted email is configuration, not a database user record. Every state-changing request (POST, PUT, PATCH, DELETE) requires the antiforgery token from `GET /api/v1/bootstrap` in the `X-CSRF-TOKEN` header; missing or invalid tokens get 400, and an expired session gets 401 first. Every API request must come through the Worker, which adds the origin secret header; any other request gets 403. There is no rate limiting (D-050).

## 3. Bootstrap and profile

| Method | Route | Purpose |
|---|---|---|
| GET | `/bootstrap` | App version, profile/settings completeness, feature flags |
| GET/PUT | `/developer-profile` | Read/update the singleton Developer Profile |
| GET/PUT | `/settings` | Theme, voice preference, interview defaults, consent metadata |
| GET | `/settings/ai-budget` | Current month limit, used, reserved, remaining, warning state |
| PUT | `/settings/ai-budget` | Update cap within ₱500–₱1,000 |

## 4. Career profiles and competencies

| Method | Route | Purpose |
|---|---|---|
| GET | `/career-profiles` | List selectable profiles and lifecycle status |
| GET | `/career-profiles/{profileKey}` | Read profile metadata and current published version |
| GET | `/career-profiles/{profileKey}/competencies` | Read competencies, skill mappings, and rubric dimensions for the published version |
| GET | `/career-profiles/{profileKey}/versions/{version}` | Read an immutable profile version for audit/history |
| GET | `/skills` | List active skill catalogue entries (`key`, `displayName`) for skill selects |

Only published/active profiles are selectable for new interviews. Planned profiles may be returned as `planned` metadata but cannot be used to create sessions. Profile authoring/admin APIs are not required for the single-user MVP; initial profile data is shipped through reviewed seed data/migrations.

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

Edits apply copy-on-write, not "a new immutable version on every PUT": an edit to the latest version changes that version in place while `used_at` is null, and creates version N+1 (copying the row) once it has been used. Editing a non-latest version is `DOCUMENT_VERSION_NOT_LATEST`. Text changes re-run analysis; with identical text (ignoring outer whitespace) the request changes nothing. Gemini failures never fail the request: the version is saved as `failed` or `consent_required` and Retry re-runs it. A JD's `title`/`company` are filled from the analysis until the user sets the title; an empty `title` clears that and lets the next analysis fill it again.

Analysis statuses: `pending`, `completed`, `failed`, `consent_required`. Error codes: `JOB_DESCRIPTION_NOT_FOUND` (404), `DOCUMENT_VERSION_NOT_FOUND` (404), `DOCUMENT_VERSION_NOT_LATEST` (409), and the existing AI codes from `ProblemMapping` when a Re-analyse fails over a good analysis. Validation problems name `text`, `title`, `company` or the first failing analysis path.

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

Upload intents reject a type other than PDF/DOCX (or an extension that does not match it) with `UPLOAD_INVALID_TYPE`, a size of 0 or over 5 MB with `UPLOAD_TOO_LARGE`, and an unknown `resumeId` with `RESUME_NOT_FOUND`. `complete-upload` rejects an invalid or expired token, or a missing object, size mismatch or hash mismatch, with `UPLOAD_INVALID`, and a signature mismatch with `UPLOAD_INVALID_TYPE`; a rejected object is deleted. Extraction outcomes are in `extractionStatus`/`extractionError`: `NO_TEXT`, `TOO_LONG` or `UNREADABLE`, and the file is kept. Editing extracted text or analysing a resume whose extraction did not complete returns `DOCUMENT_EXTRACTION_FAILED`; editing a non-latest version returns `DOCUMENT_VERSION_NOT_LATEST`. Edits apply the same copy-on-write rule as §5, and a resume's file is copied to the new version's own key. Gemini failures never fail the request.

## 7. Interviews

| Method | Route | Purpose |
|---|---|---|
| POST | `/interviews` | Create session, reserve budget, snapshot career profile/version + JD/resume, generate hidden plan |
| GET | `/interviews` | List sessions/history |
| GET | `/interviews/{id}` | Session state and safe display metadata |
| POST | `/interviews/{id}/start` | Start session and set active state |
| POST | `/interviews/{id}/heartbeat` | Keep session active and persist latest checkpoint metadata |
| POST | `/interviews/{id}/answers` | Persist completed text answer or transcript turn (idempotent) |
| POST | `/interviews/{id}/transcript-segments` | Persist ordered Live transcript segments |
| POST | `/interviews/{id}/pause` | Pause and save current state |
| POST | `/interviews/{id}/resume` | Resume within 7 days; return recovery context |
| POST | `/interviews/{id}/complete` | End session, generate report, reconcile reservation |
| POST | `/interviews/{id}/abandon` | Explicitly abandon while preserving saved data |
| GET | `/interviews/{id}/transcript` | Read transcript |
| GET | `/interviews/{id}/report` | Read report and evaluation versions |
| POST | `/interviews/{id}/report/retry` | Retry report generation |
| DELETE | `/interviews/{id}` | Delete session and associated data; write tombstone |

### Interview creation request contract

`POST /interviews` requires `careerProfileKey` and `targetLevel`; optional inputs include `jobDescriptionVersionId`, `resumeVersionId`, `mode` (`interview`/`learning`), `channel` (`text`/`voice`), and `durationLimitMinutes`. The API resolves the currently published profile version server-side; clients cannot submit their own rubric, weights, competencies, or profile snapshot. Example:

```json
{
  "careerProfileKey": "ai-engineer",
  "targetLevel": "senior",
  "jobDescriptionVersionId": null,
  "resumeVersionId": null,
  "mode": "interview",
  "channel": "voice",
  "durationLimitMinutes": 45
}
```

The response includes the immutable `careerProfileKey`, `careerProfileVersion`, and a safe coverage summary. Hidden rubric instructions and scoring anchors remain server-side.

## 8. Gemini Live and evaluation

| Method | Route | Purpose |
|---|---|---|
| POST | `/interviews/{id}/live-token` | Issue a short-lived, one-use ephemeral token with locked model/config constraints |
| POST | `/interviews/{id}/answers/{answerId}/evaluate` | Create hidden evaluation for an answer |
| GET | `/interviews/{id}/next-turn-directive` | Retrieve backend-generated next-turn guidance when needed |

Never return the permanent Gemini API key. The ephemeral token is short-lived and scoped to Live API only.

## 9. Progress, budget, deletion

| Method | Route | Purpose |
|---|---|---|
| GET | `/progress/overview?careerProfileKey={key}` | Performance and skill-gap summary for one career profile; profile key is required for profile-specific views |
| GET | `/progress/skills?careerProfileKey={key}` | Skill catalogue and assessment history scoped to a career profile |
| PUT | `/progress/skills/{skillId}/manual-level` | Manual proficiency change with explanation; request must include career profile context |
| GET | `/learning-recommendations?careerProfileKey={key}` | Prioritized learning activities for a career profile |
| POST | `/learning-recommendations/{id}/complete` | Mark activity complete |
| DELETE | `/data` | Delete all application data after explicit confirmation |

## 10. Health endpoints

- `GET /health/live`: process liveness only.
- `GET /health/ready`: readiness including database connectivity and required configuration.
- Do not restart the API merely because Neon is temporarily unavailable; readiness should fail while liveness remains healthy.

## 11. Error codes

Use standard HTTP status and Problem Details. Domain error codes include:
- `AI_BUDGET_LIMIT_REACHED`
- `AI_BUDGET_RESERVATION_REQUIRED`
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
- `CONSENT_REQUIRED`
- `CONCURRENCY_CONFLICT`
- `CAREER_PROFILE_NOT_FOUND`
- `CAREER_PROFILE_NOT_PUBLISHED`
- `CAREER_PROFILE_VERSION_UNAVAILABLE`
- `CAREER_PROFILE_JD_MISMATCH_WARNING`

Do not include sensitive transcript/document content in error messages or logs.
