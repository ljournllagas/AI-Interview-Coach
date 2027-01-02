# Handoff: Release 1.0.0

**Created:** 2027-01-02.
**Baseline:** `main` at `f142a3e6cef38ffd942006dc5412341a96db065d` (merge of pull request #37).
**Updated:** 2027-01-03, because the design round, interview readiness and the guided .NET project are on (D-180 to D-182).
**Status:** Handoff only. This file changes no code, schema, content, prompt or setting. Nothing in it is built.
**Writing style:** Simplified Technical English (ASD-STE100 style) where practical, the same as the older handoffs.
**Purpose:** The 15 work items for version 1.0.0 and the weeks after it, in the order to build them.

Ask the owner for the current working notes of an item before you start it, and when something is unclear.

---

## 1. The items and the order

The goal of the owner is that people use the app without help. The app is for 10 to 50 users. No item needs paid AI calls to build or to test.

**Before 1.0.0**

| No. | Item | Section |
|---|---|---|
| 1 | Coding Lab maintenance | 3.1 |
| 2 | Routine backup and restore check | 3.2 |
| 3 | Interviews run to the end without a budget pause | 3.3 |
| 4 | A clear message for Google's daily limit | 3.4 |
| 5 | Age line and terms page | 3.5 |
| 6 | A friendly page while the app restarts | 3.6 |
| 7 | Practice interviews and a test with new people | 3.7 |

**Soon after 1.0.0**

| No. | Item | Section |
|---|---|---|
| 8 | A clearer first page | 4.1 |
| 9 | A Help page | 4.2 |
| 10 | Feedback inside the app | 4.3 |
| 11 | Try one question with no sign-in | 4.4 |
| 12 | Owner settings | 4.5 |
| 13 | Backup workflow maintenance | 4.6 |
| 14 | The AI consent step only for people who use AI | 4.7 |
| 15 | An expert review of questions and scores | 4.8 |

**The order**

| Step | Who | What | Migration | Items | Size |
|---|---|---|---|---|---|
| PR 1 and PR 2 | Agent, owner | Coding Lab maintenance | no | 1 | M |
| PR 3 | Agent | No budget pause, and the daily-limit message | no | 3, 4 | S |
| PR 4 | Agent | Age line, terms page, friendly page, backup workflow | no | 2, 5, 6 | S |
| PR 5 | Agent | First page, link preview, Help page | no | 8, 9 | S |
| | Owner | Two practice interviews and one design round, after PR 3 is live | no | 7 | S |
| PR 6 | Agent | The report says why it failed | **yes** | 4 | S |
| | Owner | Three to five new people try the app | no | 7 | M |
| PR 7 | Agent | Fix what stopped two or more people | depends | 7 | S |
| PR 8 | Agent | The release | no | all | S |
| PR 9 to PR 13 | Agent | Items 10 to 14, one pull request for each | see each | 10 to 14 | S each |

Items 8 and 9 come before the test with new people, because without them the test finds only what is already known. If time is short, leave PR 5 for later.

**S** is one or two small pull requests of work. **M** is two or three. These are sizes, not times.

---

## 2. How to work

### 2.1 Stop points

Do the work up to the point, say what is ready, and wait for the owner's word. A yes covers one action and not the next one.

| Stop before | Say first |
|---|---|
| A merge to `main` | Checks, what users will see, whether it has a migration |
| A deploy to PROD | The commit, whether it has a migration, how to go back |
| A migration in PROD | That the migration steps in `docs/DEPLOYMENT_OPERATIONS.md` section 7 are followed |
| A change to `deploy/cloudrun.env.json` that goes live | Old value, new value, effect |
| A change in a cloud service or in the GitHub settings | The exact step. The owner does it. |
| Text about age, terms, privacy or consent | The full text |

Never rewrite history, never skip or weaken a test to make it pass, and never change a published consent notice, a used migration or the id of a What's New entry. Never ask for a password or a key, and never print one.

Ask the owner when something is unclear.

### 2.2 Repository rules

- Read `AGENTS.md`, `GLOSSARY.md` and the newest decisions in `docs/DECISION_LOG.md`. The next free decision number is **D-183**. Check it again before you use it.
- One pull request at a time, as a draft until its checks pass.
- Update the documents in the same pull request as the code.
- Warnings are errors in the .NET build.
- A change that users see gets one entry at the top of `web/src/lib/whats-new/updates.ts`.
- A new table or column needs all of these: the model snapshot, `docs/DATABASE_SCHEMA.md`, `docs/database/schema.sql`, the account export (`AccountExportService.cs`), account deletion (`DeletionService.cs`), `TestResetEndpoints.cs`, and a look at `scripts/replay-tombstones.mjs`. Migrations only add. The old code must work with the new schema (`docs/DEPLOYMENT_OPERATIONS.md` section 7).

**Checks before each pull request is ready:**

```bash
dotnet build && dotnet test -v:q
cd web && npm run lint && npx next typegen && npx tsc --noEmit && npm test && npm run build && cd ..
bash scripts/backup-database.test.sh
node --test scripts/replay-tombstones.test.mjs
bash scripts/e2e-up.sh && npm --prefix web run e2e      # Windows: scripts/e2e-up.ps1
```

The integration tests need Docker. Look at each changed page in light and dark theme, at 320 px and on a desktop.

`docs/HANDOFF_ALL_PLANNED_FEATURES.md` holds older designs, and this file names the sections to use. Some of its status lines are out of date: the introduction says that nothing is built, row 4 (F12) says "not deployed", and two lines still say that interview readiness and the design round are off in production. F9 step A, F11, F12, F13 part 1 and most of H1.3 are built and live. Correct the rows that you touch.

### 2.3 Out of scope

- Changes to the design round, interview readiness and the guided .NET project, apart from what this file names. The owner turned them on in PROD on 2 January 2027 (D-180 to D-182), before a person checked them. Keep them on. Do not change the status of the design problems or the project from `released` to `reviewed`, and do not turn a feature off, without the owner's word. `docs/DEPLOYMENT_OPERATIONS.md` section 7 says how to turn each one off.
- TypeScript in Coding Lab.
- Reminders by email.
- The verdict and the interview certificate, because they need AI credits.
- More questions, badges or social features.
- Work for more than 50 users.

If you find another fault, tell the owner. Fix it only when it blocks the item.

---

## 3. Before 1.0.0

### 3.1 Item 1: Coding Lab maintenance (PR 1 and PR 2)

**Size M. No migration.** Agree the design with the owner first. What a learner sees stays the same.

**Tests.** `tests/InterviewCoach.UnitTests/Coding/*`, the Coding Lab tests in `tests/InterviewCoach.IntegrationTests/Coding`, and the Coding Lab flow in `web/e2e/critical-flows.spec.ts` and `certificate.spec.ts`.

**Accept when:** right and wrong answers in C# and Python give the same screens as before.

**May not change:** the result format, stored attempts, points, certificates and challenge content.

### 3.2 Item 2: routine backup and restore check

**Size S. Owner work, with a small agent part in PR 4.**

The owner does the routine check in `docs/runbooks/restore-drill.md` as part of the release. Agent: maintenance of the backup workflow, agreed with the owner. `scripts/backup-database.test.sh` must pass.

### 3.3 Item 3: interviews that do not pause half way (PR 3)

**Size S. No migration.**

**Problem.** A 30-minute text interview stops after answers 4 and 8 with "The AI budget for this interview ran out. It is paused." The learner never set a budget. Resume works each time. This was seen on a local copy with the live prices and measured token counts. By calculation, voice has the same fault, and so does a **design round**, which is on since D-182. A design round of 45 minutes (the default) reserves ₱18.58 today, and five answers cost about ₱19.

**Cause.** Before an interview, the app reserves an amount (`InterviewBudget.ReservationCost`). It pauses the interview when the spending passes it (`IsOverReservedAsync`, called in `InterviewTurnService.cs`, `TranscriptSegmentService.cs` and `LearningHintService.cs`). The defaults in `AiBudgetOptions.cs` are too low: one evaluation costs about ₱2.8, and nine of them cost more than the whole reservation of ₱12.38. The amount is an estimate. On a free key, nobody pays it.

**Change.** Add three values to `deploy/cloudrun.env.json`:

| Setting | Today (default) | New | 30 minutes today | 30 minutes new |
|---|---|---|---|---|
| `AiBudget__InputTokensPerMinute` | 1800 | `"2000"` | text ₱12.38 | text ₱57.60 |
| `AiBudget__OutputTokensPerMinute` | 500 | `"3600"` | | |
| `AiBudget__LiveOutputTokensPerMinute` | 750 | `"2600"` | voice ₱25.92 | voice ₱68.54 |

These values are higher than in E1.1 of the older handoff (2,600 and 2,000). Those cover 9 answers with almost nothing left over (₱43.20 against ₱39.90 for text, ₱54.72 against ₱54.12 for voice). Hints count too (`hint:` in `InterviewBudget.cs`), and a fast person can give more than 9 answers.

**Design round.** It uses the text values, so it needs no setting of its own. With the new values, it reserves ₱57.60 for 30 minutes, ₱86.40 for 45 and ₱115.20 for 60. A round has at most 20 answers (four in each of five stages), which cost about ₱84 by the same estimate. So 60 minutes fits with hints, 45 minutes fits with few hints, and 30 minutes fits up to 13 answers without hints. A learner can ask for up to three hints for each answer. Nobody has measured a real round. Its prompts are longer, because they hold the problem, the board and the earlier answers. The checklist call at the end counts in the monthly limit, not in the reservation.

Leave the defaults in the code alone, because many tests use them.

- The reservation is held only while the interview runs. After it, the app counts the real estimate, about ₱40 for text. So the default monthly limit of ₱1,000 for each user still allows more than 20 text interviews. A user can set a lower limit in Settings (₱500 to ₱1,000). When less than ₱57.60 of the month is left, no text interview of 30 minutes starts, and with less than ₱86.40, no design round of 45 minutes. Check that the message for this names the limit and links to the setting, and does not blame Google.
- Change the pause text in `web/src/components/interviews/interview-room.tsx` (`pausedReason === "budget"`), because it can still happen in a long interview: "This interview reached the cost estimate that the app set for it. Nothing is lost. Press Resume to go on."

**Tests.** A unit test that reads `deploy/cloudrun.env.json` and computes the reservation for 30 minutes of text. It must cover 9 evaluations at ₱2.82, 9 question calls at ₱1.30, one report at ₱2.82 and 9 hints at ₱1.30 (₱51.60 in total). The ₱1.30 is an estimate. Correct the values after the interviews and the design round of 3.7. An integration test with the same values and a fake provider with real token counts: 9 answers, then the end, with no pause. Do both for voice: the audio (₱25.92) plus 9 evaluations and the report is ₱54.12, which fits in the new ₱68.54. Add cases for 15 minutes, for 12 answers, and for hints. Add a design round of 45 minutes with 14 answers and some hints, one with 20 answers, and one of 30 minutes with 10. `web/e2e/design-round.spec.ts` stays green.

**Accept when:** a 30-minute text interview with 9 answers and a 30-minute voice interview end with a report and no budget pause, and so does a design round of 30 minutes. The owner confirms it in the practice interviews (3.7).

**Going back:** remove the three values and deploy. No data changes.

### 3.4 Item 4: the truth about Google's daily limit

#### PR 3: the message (size S, no migration)

**Problem.** A free Google key has a limit for each day. When it is used, the app says: "Free-tier quota reached. Wait 34s and try again, or enable billing on your Google AI project to upgrade." Waiting does not help, and billing costs money. The text is in `src/InterviewCoach.Api/Errors/ProblemMapping.cs` and `src/InterviewCoach.Application/Ai/AiErrors.cs`.

**Cause.** `GeminiErrorClassifier.cs` reads the quota name from Google, but it does not keep "for each day". A real reply for a daily limit looks like this (from a public Google forum post):

```json
{ "error": { "code": 429, "status": "RESOURCE_EXHAUSTED", "details": [
  { "@type": "type.googleapis.com/google.rpc.QuotaFailure", "violations": [ {
      "quotaMetric": "generativelanguage.googleapis.com/generate_content_free_tier_requests",
      "quotaId": "GenerateRequestsPerDayPerProjectPerModel-FreeTier" } ] },
  { "@type": "type.googleapis.com/google.rpc.RetryInfo", "retryDelay": "1s" } ] } }
```

**Change.**

1. **Classifier.** Set a daily flag when a quota name contains `PerDay` or `per_day`, in any case. When one reply names both a day and a minute, the day wins. Add the kind `FreeTierDailyQuota` for the free tier. For a paid key, keep `QuotaExceeded`.
2. **Errors.** Add `AiFreeTierDailyQuotaException(DateTimeOffset resetsAt)`. Throw it in `GeminiProvider.cs` and `GeminiLiveTokenIssuer.cs`. In `GeminiKeyVerifier.cs`, treat the new kind like `FreeTierQuota`: the key is good.
3. **Reset time.** Google resets the limit at midnight Pacific time. Compute the next midnight in `America/Los_Angeles` from `TimeProvider`, including the change to summer time. Check that the time zone data exists in the API image.
4. **API answer.** 429, code `GEMINI_FREE_DAILY_LIMIT`, with `resetsAt` (UTC) and `tier: "free"`. The text must be right without any other help: "Your free Google limit for today is used. It resets at midnight Pacific time." No seconds, no billing.
5. **Web.** `ApiError` in `web/src/lib/api/errors.ts` keeps only the message, code and field errors. Add an optional `resetsAt`. In `web/src/lib/api/ai-errors.ts`, build the text in the user's local time: **"Your free Google limit for today is used. It resets at {time} your time."** Add "tomorrow" when the day differs. In an interview, add **"Your answers are saved."** Check with a test that the answer is stored before the AI call in that place. If it is not, leave that sentence out there. About 11 components already use `aiErrorMessage`, so they get the text with no change.
6. The link goes to `/help#daily-limit` when PR 5 is live. Until then, use no link. Do not link to billing.
7. A limit for each **minute** keeps a wait in seconds, but remove the advice on billing: "Google's free limit for one minute is reached. Wait {n} seconds, then try again."
8. Some 429 replies have no quota name. They stay "temporarily unavailable". Do not guess.
9. In voice, look at how the browser handles a Live session that Google closes for quota (search `web/src` for the Live close codes). If the reason names a quota, use the same text. If the app cannot know, say "Google ended the voice session. Your answers so far are saved."

**Design round.** It meets the daily limit sooner. A round with `n` answers needs about `2 x n + 1` calls: an evaluation for each answer, a question for each answer except the last one, the report and the checklist. That is 19 calls for 9 answers and 29 for 14. Articles say that a free key has about 20 calls a day, and Google gives no number.

- The daily-limit message must show in a design round too, with the same words.
- In `web/src/components/interviews/new-interview-form.tsx`, when Design round is chosen, add one line near the duration: "A design round uses about two AI calls for each answer. A free Google key has a limit for each day, so 30 minutes is the safer choice." Keep 45 minutes as the default.
- The checklist call runs beside the report call (`DesignCheckService.cs`). When only the checklist fails, the report is complete and says "The design check did not run." Retry works only for a failed report, so the checklist does not come back. Do not build a retry for it now. Change the text to "The design checklist did not run this time. Your scores and your report are complete.", and the test in `report-view.test.tsx` that holds the old sentence.

**The report, without a migration.** `ReportService.cs` catches `AiException` and saves a failed report with no reason. In `report-view.tsx`, add one sentence under "The report couldn't be generated.": "If you use a free Google key, its limit for today may be used. It resets at {time} your time. Try again after that." PR 6 replaces it with the real reason.

**Tests.** Classifier: the reply above, a minute reply, both in one reply, upper and lower case, a paid key, no details. Reset time: a winter day, a summer day, the two change days, just before and just after midnight. The mapping of the API. The web text in two time zones. A daily reply in the middle of a design round, and one that hits only the checklist call. `tests/InterviewCoach.IntegrationTests/Explainer/ExplainerTests.cs` checks the old text: change it to the new minute text. The fake handler is `FakeGeminiHttpHandler.cs`.

**Accept when:** with a fake daily reply, no screen shows seconds or billing, each screen shows the reset time in the time of the user (the checklist line is the one exception), and an interview can go on later from the same place.

**May not change:** the limits themselves, retries, the model choice. Do not move question writing to another model (E1.2 step 2 in the older handoff). It needs a comparison that the owner has not asked for.

#### PR 6: the report says why it failed (size S, **has a migration**)

Follow the migration steps in `docs/DEPLOYMENT_OPERATIONS.md` section 7.

- New nullable column `failure_code` on the interview reports table, short text with a check constraint: `free_daily_limit`, `free_minute_limit`, `key_problem`, `billing`, `quota`, `provider`, `invalid_output`. Old rows stay null.
- Set it in `ReportService.cs` where `AiException` is caught (map the exception type) and where validation gives no document. Clear it on a successful retry. Never store the text of an error.
- For the daily limit, compute the reset time when the page is read, from the time of the failure. If that reset has passed, say "Your free limit has reset. You can try again now."
- Add `failureCode` to `ReportView` in `ReportContracts.cs`, `docs/API_SPEC.md`, the account export, and the web type. Show one clear sentence for each code. For null, use the sentence of PR 3.
- Follow the list for new columns in 2.2.

**Tests.** One integration test for each code, a retry that clears it, an old row with null, and the export.

**Going back.** Deploy the commit before it. The column stays and does no harm.

### 3.5 Item 5: age line and terms page (PR 4)

**Size S. No migration. The owner approves every word first.**

**Goal.** Add an age line and a terms page, so that a new person knows who the app is for and what it does not promise.

**Change.**

1. On `/signin`, directly under the button, visible on a phone: "For people aged 18 and over. By continuing, you agree to the [terms](/terms)." Keep the link to the privacy page.
2. New page `/terms`, file `web/src/app/terms/page.tsx`. Copy the layout of `web/src/app/privacy/page.tsx`. It needs no sign-in and calls no API. Link it from `/signin`, `/privacy`, and the Help page when it exists.
3. Do not add a tick box or a date of birth. Do not change the consent version, the privacy text or the AI notice.

**First draft for `/terms`. It is not approved.** Show it to the owner and wait for the yes.

> **Terms of use** (Updated {date})
>
> **Who can use it.** AI Interview Coach is for people aged 18 and over. Use your own Google account.
>
> **What it is.** It is a practice tool for job interviews. An AI asks questions, scores answers and writes reports. AI scores and answers can be wrong. A score, a badge, a certificate or the Interview readiness card does not say that you are qualified, and it does not promise an interview or a job. Do not use the app to make decisions about other people.
>
> **Your Google key.** Interviews and AI feedback use your own Google Gemini key. Google's terms and limits apply to it. The app does not charge you. If you turn on billing at Google, Google can charge you.
>
> **Fair use.** Use the app for interview practice, and respect other people. Do not put secrets or confidential data of an employer in your answers, resume or code. We can limit or close an account that does not follow this.
>
> **Your content.** Your answers, resumes and reports stay yours. The privacy page says what the app keeps and how you delete it.
>
> **Changes.** The app is free and run by one person. It can change, have errors, or stop. We try to tell you before it stops, so that you can export your data.
>
> **Contact.** See the privacy page.

**Tests.** The page renders, has one `h1`, makes no API call, and each link works. The age line is in the first phone screen near the button, at 320 px too. Add both pages to the accessibility and signed-out tests in `web/e2e`.

**Accept when:** the owner said yes to the words, and a person who is not signed in can read `/terms`.

### 3.6 Item 6: a friendly page while the app restarts (PR 4)

**Size S. No migration.**

**Goal.** While the API restarts or a deploy runs, a user sees a short and friendly message, and the app comes back by itself. During a deploy, the platform can answer with its own HTML page. The web app treats only 502, 503 and 504 as "not ready" (`isNotReady` in `web/src/lib/api/errors.ts`).

**Change in `web/src/lib/api/proxy.ts` and `server-fetch.ts`.** Put the rule in one shared function:

- It is an outage when `fetch` throws, or when the answer has the status 404, 429, 500, 502, 503 or 504 **and** its content type is not JSON **and** it has HTML or plain text from the platform. The API answers errors as `application/problem+json`. Check which API routes can send an empty 404, and do not treat those as an outage.
- For `/api/*` and `/health/*`, return 503 with a JSON body with **no** `code`, `Retry-After: 30` and `Cache-Control: no-store`. The app then shows its "Connecting" screen. An uptime check still sees a failure.
- For a page load of `/auth/*` (a GET that accepts HTML), return a small complete HTML page with the status 503: title "We'll be back in a few minutes", text "The app is being updated or has a short problem. Your saved work is safe. Try again in a few minutes.", and a link "Back to sign-in". No script, no outside file, a dark and a light style, `lang="en"`.
- Never send a request with a body a second time.
- Keep redirects and cookies as they are. Sign-in depends on them.

**Other changes.**

- `web/src/components/connecting-shell.tsx`: after 60 seconds it says "Check your connection, then try again." Change it to "We may be updating the app. Your saved work is safe. Try again in a few minutes."
- Add `web/src/app/global-error.tsx`, a plain page for a fault in the root layout, with a "Try again" button. The app has `web/src/app/(app)/error.tsx` but nothing for the root.
- Update the last step of `deploy.yml`, agreed with the owner.
- `docs/DEPLOYMENT_OPERATIONS.md` sections 6 and 9 ("Failed deploy"): the new behaviour. Update the health-check guidance there and in `docs/setup/foundation-setup.md` to `/health/live`.

**Tests.** In `proxy.test.ts` and a test for `server-fetch`: each status with HTML and with JSON, a network error, an API 404 with JSON that must stay a 404, an `/auth/login` page load, an `/auth/callback` redirect that must not change, and a POST. End to end: stop the API, open `/`, `/signin` and `/auth/login`.

**Accept when:** with the API stopped, no page shows a raw error, `/health/live` on the public address is not 200, and the app recovers by itself when the API is back.

### 3.7 Item 7: practice interviews and a test with new people (PR 7)

**Owner work.** The agent does not play the user and does not use a real key.

- After PR 3 is live, the owner does one text and one voice interview of 30 minutes on a free Google key, on two different days. On a third day, the owner does one design round of 30 minutes, because no complete round with a real model is on record (D-182). Use .NET Backend Engineer at Mid-level for it. Then the owner looks at the Interview readiness card on Progress and at the guided .NET project (on Career Profiles, for .NET at Junior or Mid-level). The card needs three standard interviews of one profile and level in Interview mode, so open points are normal after two.
- Then three to five people, aged 18 or over, who do not know the app, use it while the owner watches.

**Agent part.** Read the notes of the owner. For each problem, count how many people it stopped.

| Result | Do |
|---|---|
| It stopped 2 or more people | Fix it in PR 7, the smallest change that works. Words first, then layout, then a feature. |
| It stopped 1 person | Write it in a list for the owner. |
| Two people asked the same question | Add it to the Help page. |
| A person wanted a new feature | Write it down. Do not build it now. |
| A design round, the readiness card or the .NET project misleads or stops people | Tell the owner, with the count. Offer two choices: fix it, or turn that one feature off (`docs/DEPLOYMENT_OPERATIONS.md` section 7). The owner decides. |

Write no names, answers or details of a test person on GitHub.

### 3.8 The release 1.0.0 (PR 8)

**Size S. No migration.**

#### Ready when

| Check | Who |
|---|---|
| PR 1 to PR 4 and PR 6 are live | Agent shows, owner confirms |
| The release checklist of the owner is done | Owner |
| The practice interviews and the design round ended with a report | Owner |
| The owner looked at the design checklist, the readiness card and the guided .NET project (or turned that feature off) | Owner |
| What stopped two or more test people is fixed | Both |
| The owner read `/terms`, `/privacy` and `/signin` in PROD | Owner |
| No open fault that loses data, blocks sign-in or stops an interview | Both |

If a row is open, name it and ask the owner.

#### The pull request

1. In `web`: `npm version 1.0.0 --no-git-tag-version`. This changes `package.json` and `package-lock.json` (today `0.1.0`). The API reports the commit as its version. Leave that.
2. One entry at the top of `web/src/lib/whats-new/updates.ts`, id `2027-01-version-1`. Use the month of the release. Keep it to what a user can do now.
3. `docs/HISTORY.md` and a decision in `docs/DECISION_LOG.md`: what 1.0.0 includes, and which features are on before a person checked them (D-180 to D-182).
4. Correct the status rows in `docs/HANDOFF_ALL_PLANNED_FEATURES.md` that this work changed, and the lines that 2.2 names.
5. Draft for the release note. The owner approves it:

> **AI Interview Coach 1.0.0**
> The first public release. Practise technical job interviews for 11 roles, by text or by voice, and get a report that shows the reason for each score.
> - Free practice with no key: drills, Prep Bank, Glossary, Coding Lab in C# and Python, reviews, certificates, and a guided .NET project.
> - New, and not yet reviewed by an expert: the system design round for .NET and AI engineers from mid-level, the .NET project, and the Interview readiness card on Progress, which uses AI scores and is not a hiring prediction.
> - Interviews and AI feedback use your own Google Gemini key. Google has a free level with daily limits.
> - For people aged 18 and over. AI scores can be wrong.
> - Your data is yours: export it or delete it at any time.

#### Release steps

Each line needs the owner's yes.

1. Merge PR 8.
2. Run **Deploy** for the merge commit.
3. Check in PROD: `/health/ready` reports the commit; the signed-out pages open; a person signs in; Coding Lab runs one C# and one Python answer; one drill saves; a saved report opens; the design round can be chosen in the interview set-up, and the Interview readiness card and the guided .NET project open (use .NET Backend Engineer at Mid-level); the log of the API shows no new errors for 30 minutes.
4. Tag the commit that is live: `git tag -a v1.0.0 <commit> -m "AI Interview Coach 1.0.0"` and `git push origin v1.0.0`.
5. Make the GitHub release from the tag with the approved note.

**If step 3 fails:** do not tag. Fix forward, or agree with the owner how to go back, and try again. If a fault shows after the tag, leave the tag and release `1.0.1`.

---

## 4. Soon after 1.0.0

One pull request for each, in this order. Items 8 and 9 (PR 5) come before the test with new people if possible.

### 4.1 Item 8: a clearer first page (PR 5)

**Size S. No migration. Depends on nothing. The Help link needs 4.2.**

**Problem.** On a phone, `/signin` does not say that the app is free, that interviews need a Google AI key, or that it is for tech roles. A shared link has no picture and no summary, because `web/src/app/layout.tsx` has only a title and a description.

**Change.**

- In the card of `web/src/app/signin/page.tsx`, above the button, three short lines: "Free. No card needed." / "For tech roles: software, data, AI, cloud, security and engineering management." / "Practice works right away. AI interviews need a free Google AI key. We show you how." Keep the title "Sign in or create an account". Remove a sentence for each one that you add, so that the button stays in the first phone screen (360 x 640).
- The word "free" is about the app. Do not promise that Google's free level works for everyone: some accounts do not get it.
- Link "How does it work?" to `/help`.
- In the root layout: `metadataBase` from the public address, `openGraph` (title, description, `type: "website"`, image 1200 x 630) and `twitter: { card: "summary_large_image" }`. One fixed image in `web/public/`, in the style of the app, with no person and no score of a real user. Title: "AI Interview Coach". Description: "Practise technical job interviews with an AI. Free, for people aged 18 and over."
- Signed-in pages must not put user data in the preview.

**Tests.** The metadata of `/signin`, `/terms`, `/help` and `/sample-report`; the image exists and has the right size; a phone test that the button is visible without scrolling at 360 x 640. The in-app browser notice still shows.

**Accept when:** a person who sees only the phone screen can say that it is free, for whom it is, and what a key is for. The owner checks a shared link in Messenger.

### 4.2 Item 9: a Help page (PR 5)

**Size S. No migration.** The full text plan is in `docs/HANDOFF_ALL_PLANNED_FEATURES.md`, section **H1.2**. Build that, with these changes:

- The Glossary, certificates and `/ready` exist now, so include the rows `#certificates` and "I am new to programming".
- Leave out the timed round (F10) and the call counter (E2). They are not built.
- The daily number of calls is not official. Write "Google sets the number, and it can change. Google shows your own limit in AI Studio."
- Add "Is this for me?" with the age line and a link to `/terms`.
- In `#daily-limit`, add that a design round uses about two calls for each answer, so a long one can need more than one day.
- In "Can I trust the score?", add that the Interview readiness card on Progress uses the same AI scores and does not say if a company will hire you.
- Link the page from the account menu (above "What's new"), `/signin`, the key step, the key section in Settings, and the daily-limit message of 3.4.

**Accept when:** the page works with no sign-in, calls no API, has a fixed address for each question, and works at 320 px. After the five-person test, each question that two people asked is on the page.

### 4.3 Item 10: feedback inside the app (PR 9)

**Size S. Has a migration.**

**Problem.** A user can report a wrong question, but not a problem with the app.

**Design.** A new table, because `content_reports` allows one row for each user and item and has check constraints for other types.

- Table `app_feedback`: `id`, `user_id`, `kind` (`problem`, `idea`, `question`), `message` (1 to 1,000 characters), `page` (path only, at most 200 characters, no query and no ids), `app_version`, `created_at`. Follow the list in 2.2 for new tables. Delete it with the account.
- `POST /api/v1/app-feedback`, signed in, with the antiforgery filter, at most 10 each UTC day for each user. Follow `ContentReportService.cs`. Do not log the message.
- "Send feedback" in the account menu and on the Help page for signed-in users. A dialog with three choices, a text box, and the line "Do not put passwords, keys or private data here. We can see which account sent it." After sending: "Thank you. We read every message. We cannot always answer here."
- No email is sent. New runbook `docs/runbooks/app-feedback.md` with a read-only query, like `content-reports.md`. D-164 says that the app has no admin page. Keep that.
- Add the new data to the privacy page text. The owner approves it. Ask if the consent version must change. The suggestion is no, because no AI gets this data.

**Tests.** Limits, length, another user's data, export, deletion, keyboard use of the dialog.

**Going back.** Hide the two links. The table stays.

### 4.4 Item 11: try one question with no sign-in (PR 10)

**Size S. No migration.** Build **F2** from `docs/HANDOFF_ALL_PLANNED_FEATURES.md` (sections F2.1 to F2.10): route `/try`, one reviewed drill for a role, nothing saved, no API call.

Changes to F2:

- Only `dotnet-backend-engineer` goes live, until a person who knows the role has read the starter drill of each other role (F2-Q1). Ask the owner.
- PR 5 already added `metadataBase` and a default preview. Add only the preview of `/try`.
- Add the age line and the link to `/terms` near "Sign in and keep going".
- Put the page live with no link to it first. The owner checks it. Then add the link on `/signin`.

**Accept when:** the eight criteria of F2.7 hold.

### 4.5 Item 12: owner settings (PR 11)

**Size S. Has a migration (one column).** A small settings change. Agree the design with the owner first. No admin page (D-164).

### 4.6 Item 13: backup workflow maintenance (PR 12)

**Size S. No migration. Owner and agent.** Agree the steps with the owner first.

### 4.7 Item 14: the AI consent step only for people who use AI (PR 13)

**Size S. No migration. Ask the owner question H1-Q1 first: "May a learner in limited mode finish sign-up without the AI consent?" The older handoff suggests yes.**

**Problem.** A person who chooses to use no key must still accept the AI notice to finish sign-up, although no AI runs.

**Design.**

- In `OnboardingService.GetAsync`, the consent step is not needed when the person chose limited mode, has no personal key and has never answered the notice. Add `required` to the step view, so that the web does not repeat the rule.
- In `onboarding-flow.tsx`, skip the step and finish after the key step. Show one line: "You can add a key later in Settings. We will ask about AI use then."
- When that person adds a key later, show the notice and save the key only after the answer. `GeminiProvider` already refuses each AI call with no consent. Keep that as the last guard, and test it.
- The notice also holds the sentence about leaderboards. A separate notice for leaderboards exists. Check that a person who skips the AI notice cannot show on a leaderboard without seeing that one.
- Change no notice text and no consent version. Do not write a consent that the person did not give.
- A person who **withdrew** consent keeps the behaviour of today.

**Tests.** Limited mode with no consent finishes; each AI route refuses; adding a key asks first; a person with a key still must accept; old accounts do not change; the leaderboard case.

### 4.8 Item 15: an expert review of questions and scores

**Size M for a person. No AI credits. No code in the app.**

**Do not** run `tools/InterviewCoach.GradingCheck`. It calls the paid API.

**Part 1: questions.** Make one review file outside the repository with 30 .NET questions: 15 from `content/interview-prep/dotnet-backend-engineer.json` and 15 from `content/knowledge-checks/dotnet-backend-engineer.json`, spread over topics and levels, chosen with a fixed random seed. For each: the question, the answer, the source, and empty fields "Correct? yes / no / not sure", "Level right?" and "Note". An experienced .NET developer fills it in. Add the four .NET problems of `content/design-problems/` to the same file, with the same questions about the problem, its constraints, its checklist and its sources. They are live and no person has reviewed them (D-182). Count them apart from the 30. A person who knows AI engineering does the same with the four AI Engineer problems. A problem changes from `released` to `reviewed` only after such a check, in a pull request of its own, with the tests that expect `released`.

| Result of 30 | Next step |
|---|---|
| 0 or 1 wrong | Good. Do the same with one other role and a person who knows it. |
| 2 or 3 wrong | Fix them, then check 30 more. |
| 4 or more wrong | Stop. The owner decides the next step. |

**Part 2: scores.** In the two practice interviews, the owner writes their own score for each answer before they look at the AI score, and compares the two. This also matters for the readiness card, which reads the same scores (D-180). The owner shares only the differences that they choose. A prompt change needs a paid grading run, so the owner decides.

**Accept when:** a dated note in `docs/reviews/` says how many questions were read and what was fixed, with no interview text in it.
