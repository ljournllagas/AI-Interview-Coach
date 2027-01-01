# Coding Lab certificate (F9, step A)

**Tier:** Full · **Status:** built · **Branch:** feat/coding-certificate (from main)

Source: [HANDOFF_ALL_PLANNED_FEATURES.md](../../HANDOFF_ALL_PLANNED_FEATURES.md) sections F9 and 3. Where this spec names a handoff section for a text, use that text exactly.

## Goal

The app has no finish line. A learner with no key never reaches a result that feels complete. A learner who passes a full Coding Lab track must be able to create, print and share a certificate that states only what the server can prove.

Success: a learner who passes all challenges of one track, and solved at least 75% on their own, creates a certificate with no AI key.

## Terms

- **Certificate** (or Coding Lab certificate): a stored record that one learner passed all challenges of one track. _Avoid_: certification, badge, award.
- **Track:** all challenges of `CodingChallengeCatalog` with one `CareerProfileKey`.
- **Pass:** a Coding Lab attempt with the status `passed` and `passed_tests = total_tests`.
- **Own pass:** the first pass of a challenge is earlier than the first view of its solution, or the solution has no recorded view.
- **Lost challenge:** a challenge with a recorded solution view and no own pass.
- **Enabled:** `Features:CodingCertificates` is on.

## Requirements

### Rules

- **R1:** A pure class `CodingCertificateRules` must hold the rules of R2 to R5.
- **R2:** A pass at the same time as the first view must not be an own pass.
- **R3:** A track is earned when every challenge has a pass and the own passes are at least 75% of the challenges, rounded up (6 of 8, 7 of 9).
- **R4:** A track with more lost challenges than `total - needed` can no longer be earned.
- **R5:** A track with no challenge must never be earned.
- **R6:** A certificate must copy its facts when it is created. No later event must change them.

### Data

- **R7:** A new table `certificates` must have the columns of handoff F9.8 without `public_since`, the check constraints for `kind` and `target_level`, and the unique keys on `code` and on `(user_id, kind, career_profile_key, coalesce(target_level, ''))`. The schema version becomes 2.20. `Down` must drop the table.
- **R8:** `code` must be 16 characters from `ABCDEFGHJKLMNPQRSTUVWXYZ23456789` in 4 groups with hyphens, from `RandomNumberGenerator`.
- **R9:** `facts` must hold the track name, the languages of the track, the number of challenges, the number of own passes, and the times of the earliest and the latest first pass. It must hold no code, answer, score or attempt id. `rules_version` must be 1.

### API

- **R10:** `GET /api/v1/certificates?careerProfileKey={key}` must return `enabled`, `certificates` (all certificates of the user), `track` and `closedByDataDeletion`.
- **R11:** `track` must be null when the feature is not enabled, when no key is given, or when the key has no track. Otherwise it must hold the key, the track name, `state`, `total`, `passedKeys`, `ownPassed`, `ownNeeded`, `openedBeforePass` (the keys of the lost challenges) and `nextChallengeKey`. `nextChallengeKey` is the first challenge with no pass in the order of `CodingChallengeCatalog.PublicViews`, or null.
- **R12:** `state` must be the first that applies: `created` (a certificate exists), `not_possible` (R4), `earned` (R3), `in_progress` (at least one pass), `none`.
- **R13:** `closedByDataDeletion` must hold the name of each track that meets both conditions. The first: the track has a certificate now, or can still be earned. The second: its passed or lost challenges number more than `total - needed`. The list must be empty when the feature is not enabled.
- **R14:** `POST /api/v1/certificates` with `{ kind, careerProfileKey, holderName }` must check in this order: the input (400), an existing certificate (200 with it), the setting (409 `CERTIFICATE_NOT_OFFERED`), the rules (409 `CERTIFICATE_NOT_EARNED`). Then it must create the certificate and return 201.
- **R15:** The input is wrong if `kind` is not `coding_track`, `targetLevel` is not null, or the name fails R16. A missing or unknown `careerProfileKey` has no challenge, so it must give 409 `CERTIFICATE_NOT_EARNED`.
- **R16:** The name rule must accept 2 to 60 characters after trimming: letters of any alphabet with their marks, spaces, hyphen, both apostrophes (`'` and `’`) and full stop. It must need at least one letter. A full stop is allowed only after a single letter, or before a space or the end. Any other name must give 400 with the field `holderName`. The POST and the name change use the same rule.
- **R17:** `GET /api/v1/certificates/{id}` must return one certificate. `PUT /api/v1/certificates/{id}/name` with `{ holderName }` must change the name. Both must work when the feature is not enabled.
- **R18:** `DELETE /api/v1/certificates/{id}` must need a sign-in from the last 15 minutes, write a tombstone of the type `certificate` and an audit event, and remove the row. It must work when the feature is not enabled.
- **R19:** All routes must need sign-in and set `Cache-Control: no-store`. The writes must need the antiforgery token. A user must get 404 for the certificate of another user.
- **R20:** The POST must take `ScoreEventWriter.LockAsync`. Two calls at the same time must give one row and one code.
- **R21:** The app must never log the name of a certificate.

### Personal data

- **R22:** The export must hold the certificates. "Delete all my data", account deletion and the test reset must remove them.
- **R23:** `scripts/replay-tombstones.mjs` must handle the type `certificate`, so that a restored backup does not bring back a deleted certificate. This includes `countByType` and the count lines of the output. Its "delete all" SQL must remove the certificates.
- **R24:** `/privacy` and `docs/SECURITY_PRIVACY.md` must name the certificate and its name field.
- **R25:** The "Delete all data" dialog must say that it deletes certificates. If `closedByDataDeletion` is not empty, the dialog must say "After this, you cannot get a certificate for these tracks: {names}." If the request fails, it must say "After this, a track with 3 or more passed challenges cannot give a certificate." While the request runs, the confirm button must have `aria-disabled` and ignore a press.

### Progress card

- **R26:** `/progress` must show one card "Certificates" with the anchor `certificates`, after the readiness card or, without it, after "Practice for my level".
- **R27:** The card must list the certificates of the learner, each as "Certificate of practice, {track} track, {date}" with a link "Open".
- **R28:** When enabled, the card must show the track of the chosen profile with the texts and buttons of handoff F9.6 (states of R12) and F9.3 ("not possible"). In the state `created`, the card must show no track part, because the list of R27 holds the certificate. "Open Coding Lab" and "Next challenge" must link to `/coding?challenge={nextChallengeKey}`. A profile with no track must show "{profile name} has no coding track, so it has no certificate."
- **R29:** "Create my certificate" must ask for "Your name, as you want it on the certificate." The box must be empty at the start, with the help text "The app does not check this name." After a success the app must open the certificate page. A failure must keep the name and say why.
- **R30:** The card must have a part "How this is earned" that is closed at the start. It must state R3 in plain words, that hidden tests on the server decide, and what a lost challenge is.
- **R31:** When the feature is not enabled and the learner has no certificate, or when the request fails, `/progress` must work with no card.

### Certificate page `/certificates/{id}`

- **R32:** The page must show the certificate of handoff F9.5 as real text: the brand mark, the heading "Certificate of practice" as the `h1`, the line, the name, the statement, the facts, the issue date, the code, the box "What this does not say" and the foot "How this is earned: see Progress in the app."
- **R33:** Facts with one date for both passes must say "On {date}" in place of "Between {date} and {date}". A track with two languages must say "{language} and {language}".
- **R34:** The page must show "Only you can see this.", "How this is earned", and the buttons "Print or save as PDF", "Copy a line for your CV", "Change name" and "Delete". The box must come before the buttons in the document.
- **R35:** The copied line must be "Certificate of practice, Coding Lab, {track} track ({languages}), AI Interview Coach, {month year}". If the copy fails, the page must say so and show the line.
- **R36:** After a delete, the app must open `/progress`. An unknown id must show the app's not-found page.
- **R37:** Printing the certificate page must give one landscape page in A4 and in Letter, with the certificate only. The landscape rule must apply only while the certificate page is open, so that other pages print as before. The page must work at 320 px wide with no horizontal scroll.
- **R38:** Outside the fixed box, the certificate, the page, the card and the copied line must use no word from the list in handoff F9.5. None of them must show a score. A test must check the texts.

### Coding Lab

- **R39:** Before a learner opens a solution of a challenge that is not in `passedKeys`, the confirm step must add the line of handoff F9.3 for 2 or more, 1, 0 or a broken rule. It must add no line when the feature is not enabled, the certificate exists, the track is already not possible, or this solution was opened before.
- **R40:** If the certificate request fails, the confirm step must say "Opening it can also cost you the certificate for this track."
- **R41:** After the test run that makes the track earned, Coding Lab must show "That was the last one. You can create your certificate." under the result, with a link to `/progress?profile={key}#certificates`.
- **R42:** A failed certificate request must not stop any other part of Coding Lab.
- **R46:** Coding Lab must load the certificate state for the Career Profile of the open challenge. It must load it again when that profile changes, after each test run and after each opened solution.
- **R48:** If a certificate request takes more than 10 seconds, the app must treat it as failed. This applies to Coding Lab and to the "Delete all data" dialog.
- **R49:** After a response with `enabled: false`, Coding Lab must not load the certificate state again.
- **R47:** While that request runs, the confirm step must say "Checking your certificate…", and "Reveal solution" must have `aria-disabled` and ignore a press.

### Settings and documents

- **R43:** `Features:CodingCertificates` must be `false` in `appsettings.json` and `true` in `appsettings.Development.json`, `scripts/e2e-up.sh` and `scripts/e2e-up.ps1`. The server must read it on each request. `deploy/cloudrun.env.json` must not set it. Superseded by D-175: `true` since 2027-01-01.
- **R44:** `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, `docs/API_SPEC.md`, `docs/runbooks/restore-drill.md`, `docs/DEPLOYMENT_OPERATIONS.md`, `GLOSSARY.md`, `docs/PRODUCT_SPEC.md`, `docs/DESIGN_SYSTEM.md`, `docs/DECISION_LOG.md` (D-173) and section 15 of the handoff must record the feature.

### Coverage

- **R45:** Acceptance criteria 1 to 4 and 7 to 13 of handoff F9.10, and the step A tests of F9.11, must hold. This includes a test of the migration `Down`, an e2e flow from the last pass to the certificate page, and the page in `accessibility-responsive.spec.ts`.

## Decisions

- (user) F9-Q1: certificates only, with no badges, points or streaks.
- (user) F9-Q2: the heading is "Certificate of practice", with the box "What this does not say".
- (user) F9-Q6: all challenges, and 75% before opening the solution.
- (user) F9-Q7: deleting one certificate needs a sign-in from the last 15 minutes.
- (user) Run through to a pull request. Nothing is merged or deployed without the owner.
- (default) The feature is off in production. Handoff F9.11 turns it on after the owner earns and prints one locally.
- (default) Step B is not built. The table has `target_level` and both kinds, because step B adds no table. The API has no step B field.
- (default) The response has `enabled`, so that the card can tell "off" from "no coding track".
- (default) The server answers 409 `CERTIFICATE_NOT_OFFERED` when off. "Not earned" would be false.
- (default) `closedByDataDeletion` names the tracks, so that the dialog is exact. It is empty when off, because a warning about a hidden feature confuses.
- (default) If the warning cannot be computed, the confirm step warns in general words. Opening a solution cannot be undone.
- (default) The general words of R25 and R40 also show if the request fails while the feature is off. A failed request is rare, and a missing warning cannot be repaired.
- (default) After "Delete all my data", the "not possible" text of handoff F9.3 still says that the learner opened the solutions. The app keeps no record of why a challenge is marked.
- (default) The track name comes from the challenge catalog, not from the Career Profile rows.
- (default) The certificate page renders its own `<style>` with `@page { size: landscape }` and no paper size. The browser drops the rule when the page closes, and A4 and Letter both work.
- (default) No What's New entry while the feature is off. Add it when the owner turns the feature on.

## Out of scope

- Step B (practice interview certificate) and step C (public check page).
- A server-made PDF, sharing buttons, badges, points, streaks.
- Any AI call, and a new AI consent version.
- The Help page. A menu item.
- The owner's local trial, the read-only query of handoff F9.12, and turning the setting on.

## Deploy and rollback

Get one green backup before the deploy that carries the migration. Deploy F11 first (one migration at a time).

Rollback: turn the setting off and deploy. The table stays. A restore must apply the migrations and run `scripts/replay-tombstones.mjs` from the same commit, one that knows the type `certificate`. An older script stops on such a tombstone. The newer script stops if the `certificates` table is missing. The restore runbook and section 9 of `docs/DEPLOYMENT_OPERATIONS.md` must say this. A release before this one does not know the table, so after a rollback of the code, delete a user's rows by hand if they use "Delete all my data".
