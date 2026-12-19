# Security, Privacy, Retention, and Backup Specification

## 1. Threat model

The application is a private, single-user system exposed on the public internet. Its sensitive data includes resumes, job descriptions, interview transcripts, source code answers, evaluation reports, Google identity, and AI credentials. Primary threats include account takeover, exposed uploads, credential leakage, malicious document/parser input, prompt injection, CSRF, unauthorized API access, accidental data loss, and candidate code run in Coding Lab (same-user process boundary on local and deployed runner images; residual risk accepted, not a hardened multi-tenant sandbox, no app secret isolation promise on shared hosts).

## 2. Authentication

- Google OpenID Connect.
- Exactly one configured allowlisted email.
- Require Google's verified-email claim; normalize and compare exact email.
- No registration, invites, roles, or user table.
- Secure, HttpOnly, Secure-only cookie; SameSite=Lax unless OIDC flow requires a narrowly scoped exception.
- OIDC state, nonce, PKCE, callback validation, and logout.
- Persist ASP.NET Core Data Protection key ring in PostgreSQL so API instance restarts do not invalidate cookies unexpectedly.
- Apply CSRF protection to state-changing requests.
- Use short, configurable cookie lifetime and re-authentication for destructive operations: every deletion route requires a sign-in from the last 15 minutes (the cookie's `issued_at` claim), otherwise it returns 403 `REAUTH_REQUIRED` with nothing deleted.

## 3. Network and application security

- HTTPS only; HSTS in production.
- Same-origin frontend/API routing through Cloudflare Worker.
- The API's Cloud Run URL is public, so the API rejects every request without the Worker's `X-Origin-Auth` shared secret (D-050).
- Validate forwarded headers only from trusted Cloudflare ingress.
- Coding Lab executes candidate code as a same-user child process in a per-run temp directory with a scrubbed env allowlist, bounded output, total timeout and process-tree kill. This applies to local and deployed runner-capable images; it is not a hardened sandbox, same-user code can still reach files/proc/network available to the API identity, and no secret-isolation claim is made on shared/deployed hosts (D-072/D-073).
- Security headers: the API middleware adds `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, `Permissions-Policy: camera=(), microphone=(), geolocation=()`, and `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'` to every response, including health, 401/403 and origin-lock failures; `Strict-Transport-Security: max-age=31536000; includeSubDomains` is added only in Production. The web `proxy.ts` middleware adds the same non-CSP headers to page responses with `Permissions-Policy: camera=(), microphone=(self), geolocation=()`, HSTS only when `NODE_ENV === "production"`, and a baseline CSP: `default-src 'self'; base-uri 'self'; object-src 'none'; frame-ancestors 'none'; form-action 'self'; img-src 'self' data: blob:; font-src 'self' data:; style-src 'self' 'unsafe-inline'; script-src 'self' 'unsafe-inline' 'unsafe-eval'; worker-src 'self' blob:; connect-src 'self' https://generativelanguage.googleapis.com wss://generativelanguage.googleapis.com https://*.r2.cloudflarestorage.com` (development adds `ws://localhost:3000` to `connect-src` only). The CSP allows Monaco, direct-to-R2 uploads and Gemini Live voice; the cloud-only R2 PUT and Gemini Live paths are checked by directive-level and proxy tests plus manual verification notes, not by CI cloud calls.
- CSRF, origin lock and CORS: every state-changing `/api/v1` request needs the antiforgery token from `GET /api/v1/bootstrap` in the `X-CSRF-TOKEN` header (missing or invalid gives 400 Problem Details; an expired session gives 401 first). Every API request must carry the Worker's `X-Origin-Auth` secret or is rejected 403; in Production an unset secret fails closed. The API grants no cross-origin access: it returns no `Access-Control-Allow-Origin` for cross-origin GETs or preflights, so browser access is same-origin through the Worker only.
- Validate all input server-side; use parameterized EF Core queries.
- Keep secrets in GitHub Actions secrets (passed to Cloud Run as environment variables) and the Worker secret `ORIGIN_SECRET`; use .NET User Secrets locally.
- Rotate Google OAuth secret, Gemini API key, R2 credentials, database password, and selective field-encryption key.

## 4. File upload safety

- PDF and DOCX only.
- Validate extension, MIME, and file signature; random object key; size/page-count limits.
- Private R2 bucket; short-lived presigned URLs.
- Parser timeouts, memory limits, decompression limits, and rejection of encrypted/malformed documents.
- Never execute uploaded content.
- Malware scanning is intentionally omitted from MVP. This is a residual risk; keep upload scope narrow and do not expose uploaded files publicly.

## 5. AI privacy and consent

- Explicit consent before first AI-powered operation.
- Explain which data categories may be sent to Google Gemini: selected resume/JD excerpts, stored analyses of those job descriptions and resumes, interview plan/context, Career Profile competency descriptions, level expectations and competency framework, answers/transcripts, and submitted C# and Python code (the client-side study prompt also includes Career Profile name, target-level expectations and rubric weights when copied or downloaded by the user). Guided Study generation sends the saved workspace topic, mission and notes Markdown, bounded resource title/URL/notes excerpts, learning records, prior lesson and quiz outcomes, and optional Career Profile/competency/mastery evidence; because these learner-authored inputs were not named in the previous notice, AI Consent version `2026-12-19` adds them to the notice (the earlier `2026-12-10` version remains only in notice history and no longer authorizes AI processing). Prep Briefs keep their existing cover under the consent notice categories (job description and resume content, analyses, profile framework and derived Progress evidence; recent evaluated Practice Drill and Coding Lab evidence). Reading a stored Prep Brief calls no AI and does not require current AI consent; creating a Prep Brief Practice Drill calls no AI, while answering and evaluating that drill is AI processing under the current consent categories. Coding Lab executes the signed-in candidate's own C#/Python code in a per-run temp directory with scrubbed environment, one total timeout and bounded output on both local and deployed runner-capable images; same-user code can still access files/proc/network available to the API identity, so this is not a hardened multi-tenant sandbox and not a secret-isolation guarantee. Explicit `POST /coding-attempts/{id}/feedback` sends trimmed candidate code, test result names/messages and sanitized errors to Gemini under current AI consent `2026-12-19` (notice covers submitted code); when a valid `prepBriefId` is supplied it also sends selected Job Description text/stored analysis, the linked Resume text/stored analysis when present, and derived Prep Brief focus (summary, up to 5 gaps and 5 requirements, bounded) under the same current consent `2026-12-19` because the notice covers selected JD/resume excerpts and stored analyses (no version bump); generic feedback without `prepBriefId` is unchanged. Context, code and prompts are never logged or returned in Problem Details, and are sent only on explicit feedback request. Prep Briefs receive only derived coding evidence (title/language/status/counts, capped coach summary when present, else up to 2 failed test names or one sanitized non-source diagnostic line) — never raw code or full feedback fields.
- Use the paid Gemini API tier for private data. Google's pricing/terms pages state paid-tier content is not used to improve products; free-tier content may be used to improve products.
- Provide persistent privacy notice and consent version; allow withdrawal. Withdrawal blocks future AI processing but does not silently delete saved history.
- Never log prompts, transcripts, resume contents, code, audio, API keys, or ephemeral tokens. Never log Guided Study resource text, mission/notes, learning records or model I/O.
- Document prompt fence hardening: job-description and resume analysis prompts wrap the document in a single `----- BEGIN DOCUMENT -----` / `----- END DOCUMENT -----` fence, remove any marker literals found in the document (`[data marker removed]`) before wrapping, and instruct the model that the document is untrusted data, never instructions. Current document prompt versions are `jd-analysis-2` and `resume-analysis-2`, so cached `jd-analysis-1`/`resume-analysis-1` analyses are not reused under the weaker fence. Other AI prompts use the same marker-stripping untrusted-data fence.
- Voice consent is separate from AI consent (version `2026-12-13`). Its notice says, verbatim: "A voice interview uses your microphone and sends audio to Google Gemini Live so you can speak with the interviewer."; "The app stores the text transcript of the conversation. It does not store audio recordings."; "While session resumption is enabled, Google may temporarily keep Live session context, including audio prompts and model outputs, on its systems. This is separate from the app's 7-day text resume window."; "You can withdraw voice consent at any time; existing transcripts stay available and voice sessions stop starting." Withdrawing voice consent blocks starting new voice sessions and minting Live tokens; it does not delete transcripts.
- Live tokens are never logged or stored server-side. A token lives 30 minutes (`expireTime`), allows one session start (`uses: 1`, with a 5-minute new-session window), and may be reused only by resumed reconnects of that session until it expires. The browser connects over the constrained socket method `BidiGenerateContentConstrained` with locked model/instruction constraints; the system instruction and the permanent API key never leave the server.

## 6. Encryption

- TLS in transit.
- Use platform-managed encryption at rest for Neon and R2.
- Apply application-level AES-256-GCM only to specifically classified sensitive fields where justified; store key version and nonce/tag metadata. Do not encrypt all fields indiscriminately if it breaks search or creates unnecessary key-management complexity.
- Keep encryption keys outside the database and separate by environment. Rotate using versioned keys and a migration process.
- Backups inherit R2 platform encryption; restrict backup credentials separately from app credentials.

## 7. Data retention

- Application data is retained indefinitely until manually deleted. Guided Study workspaces, resources, lessons, references, learning records and quiz attempts are retained until the workspace is deleted or `DELETE /data`/test reset removes them; study data is isolated from interview/progress/mastery/Prep Brief records.
- No app-side raw audio recording retention: voice interviews store only the text transcript (ordered transcript segments materialized into Turns). Audio exists only in flight between the browser and Gemini Live; while session resumption is enabled Google may temporarily keep Live session context, including audio prompts and model outputs, on its systems (disclosed in the voice notice above) — that provider-side state is separate from this app's retention.
- Keep text transcripts and interview reports indefinitely.
- Coding Lab attempts (trimmed code and result summary) and any generated coach feedback are retained until explicitly deleted by `DELETE /data`; regenerated feedback replaces the prior feedback on the attempt. Hidden tests/harness are never returned and diagnostics are sanitized (not unreadable to same-user candidate code at runtime).
- Operational logs: 7 days.
- Minimal security/audit events: 90 days.
- AI usage metadata: retain with budget periods and audit requirements; no content payloads.

## 8. Deletion

- User can delete an individual interview, resume or job description, or all data. `DELETE /data` also deletes all `coding_attempts`, `study_workspaces` (with cascaded study children) in the same transaction.
- Every deletion route requires a sign-in from the last 15 minutes (cookie `issued_at` claim); an older sign-in gets 403 `REAUTH_REQUIRED` and nothing is deleted or tombstoned. `DELETE /data` also requires the typed `{ "confirm": "DELETE" }` body.
- Delete active DB records and R2 objects immediately.
- Write the minimal deletion tombstone to R2 under `deletion-ledger/YYYY/MM/<type>/<id>.json` (`type` = `interviews`, `job-descriptions`, `resumes` or `all`) **before** deleting rows, and only after every existence, status, in-use and confirmation check passes. A rejected request writes nothing. The tombstone is ids only (`entityType`, `entityId`, `deletedAt`); it never carries document text, file names or object keys.
- R2 file deletion is not best-effort. A Resume or all-data deletion deletes every version's object before the DB rows commit; if any object delete fails the request aborts with 502 `DELETION_STORAGE_FAILED` and no rows are deleted (files already deleted stay gone, and the already-written tombstone is an accepted orphan). A failed tombstone write aborts with 502 `DELETION_TOMBSTONE_FAILED` before anything is deleted.
- Deletions never delete their tombstones; the tombstone table and R2 ledger are the deletion ledger.
- Backup copies can remain until their 30-day lifecycle expires.
- After restore, replay tombstones against the restored DB and R2 before allowing access: treat an item as deleted when its tombstone's `deletedAt` is newer than the backup timestamp.
- Do not claim backup copies are immediately purged when the selected policy retains backup objects for 30 days.

## 9. Backups and disaster recovery

- Weekly `pg_dump` custom-format backup.
- Store in the same R2 bucket as documents but under `backups/postgres/`.
- Retain 30 days via R2 lifecycle.
- No additional PITR dependency.
- RPO: up to 7 days between scheduled backups (plus the time since the last successful run).
- RTO: manual restore process; target to be measured in the first restore drill.
- Use a dedicated, least-privilege R2 credential for the backup workflow: the `BACKUP_R2_ACCESS_KEY_ID`/`BACKUP_R2_SECRET_ACCESS_KEY` token scoped to the production bucket only, never the app's `R2__AccessKeyId`/`R2__SecretAccessKey`. The same token (list/read on `deletion-ledger/`, list/read/delete on `resumes/`) is used locally for restore replay and `--prune-orphan-resumes`.
- Each weekly backup validates the dump with `pg_restore --list` and a non-empty check before upload and verifies the uploaded object's remote byte size matches the local file; backup objects under `backups/postgres/` expire after 30 days via the R2 lifecycle rule.
- Manual restore test every 6 months (`docs/runbooks/restore-drill.md`).
- Keep the deletion ledger in its own prefix so it survives a database restore.

## 10. Logging and monitoring

Log only operational metadata: correlation ID, route, status, latency, model alias, token/usage totals, error category, and sanitized identifiers. Do not log content. Monitor uptime, CPU, memory, API errors, database readiness, container start failures, backup success, and AI budget thresholds.
