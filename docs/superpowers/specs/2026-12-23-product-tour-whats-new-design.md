# Product Tour, What's New and Account Menu

**Tier:** Full · **Status:** built · **Branch:** feat/product-tour-whats-new (from main)

## Goal

Three problems affect signed-in users:

- A new user gets no introduction to the app after onboarding. An existing user has no place to learn what changed.
- A user can look signed out while the session is still active. Tests on 2026-12-23 reproduced this for a 503 response, a network failure and an out-of-date antiforgery token. In each case `SignOutButton` ignored the error and opened `/signin`.
- A user cannot choose a different Google account, because the sign-in request does not ask Google for the account picker.

The work succeeds when:

- each user sees the Product Tour one time and can replay it
- each user can find updates on a What's New page
- sign-out either ends the session or shows an error
- each Google sign-in offers the account picker

## Terms

- **Product Tour:** the nine-stop guided walk through the real pages. It is separate from the guided setup, which is onboarding.
- **Update:** one entry on the What's New page.
- **Latest Update:** the Update with the newest `publishedAt`.
- **Coach:** the name on the tour bubble. It is a label, not an AI feature.
- **Account menu:** the menu that opens from the avatar in the header.

## Requirements

### Sign-in and sign-out

- **R1:** The Google authorization request from `/auth/login` must contain `prompt=select_account`.
- **R2:** While a sign-out request runs, the Sign out control must show "Signing out…" and must ignore more clicks.
- **R3:** If `POST /auth/logout` returns 400, the app must fetch a new bootstrap payload and retry the request one time with the new token.
- **R4:** If the logout request, the bootstrap request or the retry returns 401, the app must treat the sign-out as successful. These requests must not use the shared 401 redirect in `apiFetch`, which adds the current page as `returnUrl`.
- **R5:** If sign-out fails for any other reason, the app must stay on the current page. It must show "Couldn't sign you out. Check your connection and try again." in an element with `role="alert"`.
- **R6:** The app must clear drafts, saved drill progress and the cached bootstrap only after sign-out succeeds. It must then open `/signin` without a `returnUrl`.
- **R7:** The Delete account dialog and the Delete all data dialog must show the email address of the signed-in account.
- **R58:** The saved drafts of the New Interview form and the new job description form must belong to one account. Another account in the same browser tab must not see them.

### Account menu

- **R8:** The header must show the avatar as a button at every width from 320px. The button must have the accessible name "Account menu" and a minimum size of 44 by 44 pixels.
- **R9:** The Account menu must contain, in this order: the email address, "What's new", "Take the tour", "Settings" and "Sign out".
- **R10:** The header must no longer show the separate email text or the separate Sign out button. The Sign out control in Settings must stay, and must follow R2 to R6.
- **R11:** The Account menu must open with Enter, Space or a click. Escape must close it and return focus to the avatar button.
- **R12:** If the page has unsaved edits, Sign out and "Take the tour" must ask for confirmation through the existing unsaved-changes dialog. For Sign out, "Discard and leave" must not clear the drafts itself, because R6 clears them.
- **R13:** On an interview page (`/interviews/{id}`, but not `/interviews/new`), the Account menu must not show "Take the tour".
- **R47:** The Account menu must stay open while a sign-out request runs. During that time, Escape and a click outside must not close it. If the user started Sign out or "Take the tour" in the Account menu and confirmed it in the unsaved-changes dialog, the Account menu must open again before the action starts.
- **R48:** The R5 error must appear directly below the Sign out control that the user clicked, in the Account menu or in Settings. It must stay until the menu closes or the user tries again.

### Saved state

- **R14:** `app_settings` must gain two nullable columns: `tour_seen_at` (`timestamptz`) and `whats_new_seen_id` (`varchar(40)`). The migration must not backfill rows.
- **R15:** `PUT /api/v1/settings` must accept the optional field `tourSeen`. The only valid value is `true`; any other value must return 400 on the field `tourSeen`. If `tour_seen_at` is null, the API must set it to the current time. If it has a value, the API must keep that value.
- **R16:** `PUT /api/v1/settings` must accept the optional field `whatsNewSeenId`. It must be a string of 1 to 40 characters that matches `^[a-z0-9-]+$`; any other value must return 400 on the field `whatsNewSeenId`.
- **R17:** `GET /api/v1/bootstrap` must return `tourSeen` (boolean), `whatsNewSeenId` (string or null) and `accountCreatedAt` (timestamp).
- **R18:** The account export must include both columns in its `settings` object. Delete all data must set both columns to null.

### What's New

- **R19:** Updates must live in one typed file in `web/src/lib/whats-new/`. Each Update has `id`, `publishedAt` (ISO 8601 UTC), `title`, `body` and an optional link with `href` and `label`.
- **R20:** A unit test must fail if an `id` is duplicated or breaks the format in R16, if the Updates are not in newest-first order, or if an `href` is not a local path.
- **R21:** `/whats-new` must list all Updates, newest first, with the title, date, body and link of each one. The `h1` and the header title must be "What's new".
- **R22:** The Latest Update is unread when all of these conditions are true:
  - its `id` differs from `whatsNewSeenId`
  - its `publishedAt` is not earlier than `accountCreatedAt`
  - `whatsNewSeenId` is null, or it is the `id` of an Update in the file
- **R23:** While the Latest Update is unread, the avatar button and the "What's new" menu item must show a dot. The accessible name of the avatar button must then be "Account menu, new updates".
- **R24:** While the Latest Update is unread, the Dashboard must show a card directly below the hero section. The card must contain the title and body of the Latest Update, the link "See all updates" and a button with the accessible name "Dismiss update".
- **R25:** When the user opens `/whats-new` or dismisses the card while the Latest Update is unread, the app must save its `id` as `whatsNewSeenId`. The card and both dots must disappear without a page reload.
- **R26:** If the save in R25 fails, the card and the dots must stay hidden until the next full page load. No error is shown.
- **R27:** The first release must contain at least four Updates: this release, "Explain this", the AI answer coach and My Answers.
- **R49:** The Updates file must carry a comment that says: never change or remove the `id` of a published Update.

### Product Tour: start and end

- **R28:** The Product Tour must start by itself when all of these conditions are true:
  - the user is on `/`
  - onboarding is complete
  - `tourSeen` is `false`
  - a new request to `GET /api/v1/interviews` succeeds and returns no open Interview
  - no tour has ended in this tab since the last full page load
- **R29:** "Take the tour" must start the Product Tour at stop 1 from any page that shows it, whatever the value of `tourSeen`.
- **R30:** When the user finishes or skips the Product Tour, the app must send `tourSeen: true`. A browser Back or Forward action that does not reload the browser page counts as a skip.
- **R31:** If the browser page reloads, closes or unloads during the tour, for any reason, the app must not save `tourSeen`.
- **R32:** If the user skips with "Skip" or Escape, the app must return to the page where the tour started (the Dashboard after onboarding), with a replace so history does not grow. A browser Back or Forward that ends the tour leaves the learner where the browser went. When the tour ends, focus must move to the avatar button. (Changed 2026-12-24 from "stay on the current page", after the UI/UX audit found that skipping left learners on an unrelated stop such as `/study`.)
- **R50:** The tour must replace the current browser history entry when it changes page. It must not add entries.
- **R51:** The tour must end without a message and without saving `tourSeen` if a stop shows one of these:
  - the app error screen
  - the "Connecting" screen
  - a path that is neither the page that was open when the stop began nor the page of the stop
- **R57:** Escape and a click outside must close the Account menu during the load in R53 and after its error. If the user closes the menu during the load, the tour must not start.
- **R56:** R51 has priority over R36. A Back or Forward action follows R30 or R31, not R51.
- **R52:** If the tour code fails to load on an automatic start, the app must show nothing and must not save `tourSeen`.
- **R53:** If the tour code fails to load after "Take the tour", the Account menu must stay open. When the tour code has loaded, the menu must close and the tour must start. If the load fails, the menu must show "Couldn't start the tour. Reload the page and try again." in an element with `role="alert"`.

### Product Tour: stops

- **R33:** The Product Tour must have these nine stops, in this order, with this text:

| # | Page | Lit element | Message |
|---|---|---|---|
| 1 | `/` | "Your next step" section | This is your Dashboard. Your next step is always waiting here. |
| 2 | `/career-profiles` | Career Profiles menu item | Career Profiles show what each role expects and what to learn first. |
| 3 | `/study` | Study menu item | Study turns a topic into short lessons and quizzes. |
| 4 | `/interviews/new` | New Interview menu item | Start a practice interview here. Answer by text or by voice. |
| 5 | `/coding` | Coding Lab menu item | Coding Lab runs your code against real tests. |
| 6 | `/drills` | Interview Drills menu item | Drills are quick practice questions. You don't need a Gemini API key for them. |
| 7 | `/progress` | Progress & Insights menu item | Progress shows your scores, the evidence behind them and what to work on. |
| 8 | `/settings` | Gemini API key card (`#gemini-key`) | Add your Gemini API key here to turn on the AI features. |
| 9 | `/` | Avatar button | Find updates, this tour and Sign out here. That's it. Start whenever you're ready. |

- **R34:** Below 768px, stops 2 to 7 must light the `h1` of the page, because the menu is hidden.
- **R35:** When the tour starts, it must request `GET /api/v1/interviews`, or use the result from R28. Until the request finishes, stop 4 must show "Loading…" as in R43. Stop 4 must then follow the result:
  - No open Interview: stop 4 follows the table in R33, and R34 below 768px.
  - An open Interview: stop 4 must not open a page. It must light the New Interview or Resume interview menu item, or nothing below 768px. The message must be "You have an interview in progress. Resume it from the menu."
  - The request failed: stop 4 must not open a page. It must light the same item, or nothing below 768px, with the message in R33.
- **R36:** A page is ready when the browser path is the page of the stop and the main content contains an `h1`. The loading skeleton has no `h1`. If a stop opens no page, the current page is ready. The tour must not light an element or show the bubble before the page is ready.
- **R54:** If the page is ready and the lit element does not exist or is not visible, the tour must light the `h1` of the page.
- **R55:** If R35 says that stop 4 lights nothing, R34 and R54 do not apply, and the bubble must appear in the centre of the screen.

### Product Tour: look and controls

- **R37:** During a stop, the page must be dimmed except for the lit element. A cursor must move to the lit element, and a bubble with the brand mark, the name "Coach" and the message must appear beside the cursor.
- **R38:** The bubble must stay inside the viewport at every width from 320px, in both themes.
- **R39:** The cursor must move in 600ms or less. The message must appear one character at a time and finish in 2 seconds or less.
- **R40:** A control bar at the bottom of the screen must show nine progress marks, a continue button and a "Skip" button. The continue button must have the text "Tap anywhere to continue". At stop 9 its text must be "Tap anywhere to finish", and "Skip" must be hidden.
- **R41:** A click anywhere outside "Skip", or the Right Arrow key, must act as the continue button. The continue button must complete the message if it is still being typed. Otherwise it must open the next stop, or finish the tour at stop 9. Enter and Space must activate the button that has focus.
- **R42:** Escape must skip the tour. At stop 9 Escape must finish it.
- **R43:** Until the page is ready, the continue button must show "Loading…", must keep focus and must do nothing. "Skip" and Escape must still work. The tour must wait with no time limit.
- **R44:** If the lit element is outside the viewport, the tour must scroll it into view. After a resize or a scroll, the lit area and the bubble must follow the element.
- **R45:** If the user prefers reduced motion, the cursor must not move gradually and the full message must appear at once.
- **R46:** The tour must be a modal dialog with the accessible name "Product tour". Focus must start on the continue button and must stay inside the dialog, also after a page change. When a new stop starts, focus must return to the continue button. A screen reader must receive each full message one time, together with "Step N of 9".

## Decisions

- The tour copies the reference video: gliding cursor, typed messages, real pages. (user)
- Every user sees the tour one time, including existing users. (user)
- What's New has a page, an unread dot and a Dashboard card. (user)
- Sign out moves into an Account menu under the avatar. (user)
- The user confirmed all other decisions in the design summary on 2026-12-23, including the nine stops and the account picker on each sign-in. (user)
- `prompt=select_account` applies to every sign-in, not only after a sign-out. The API keeps no record of a recent sign-out, and one rule is easier to test. (default)
- R7 also covers Delete all data. That dialog has the same risk as Delete account: a user can re-authenticate as a different account and then delete its data. (default)
- State is stored on the server for each account, so it follows the user across devices. `app_settings` already holds the preferences of each user, and `PUT /settings` already accepts partial updates. (default)
- Updates live in the web app, not in the database. The design system excludes admin surfaces, and a deploy is already the way that features ship. (default)
- One value drives the dot and the card. Two separate states would let a user dismiss one and still see the other. (default)
- Unread compares the Latest Update with the account creation time, so a new user does not see old news. (default)
- The tour is custom code with no new library. The cursor, the typing and the page changes would be custom work on top of any tour library. (default)
- The tour does not start by itself while an Interview is open, because an Active Interview has a running clock. (default)
- A failed sign-out keeps the drafts, also after "Discard and leave". The user agreed to lose the edits in exchange for signing out, and that did not happen. (default)
- The "Tap anywhere to continue" text is a real button with initial focus. The look stays as in the video, and keyboard and screen reader users get a named control. (default)
- Stop 8 opens `/settings` without the hash. With the hash, the Gemini key section moves focus to its input. (default)
- A slow page keeps "Loading…" with no time limit, because "Skip" always works. This replaces the 5-second fallback in the design summary. (default)
- The tour asks the API for open Interviews. The value in the layout can be out of date or missing after a failed request. (default)
- An unknown `whatsNewSeenId` means that a newer version of the app saved it, so the older app shows no dot. (default)
- Browser Back counts as a skip when the page does not unload. Otherwise Back to the Dashboard would restart the tour at once. When the page unloads, the app cannot tell Back from a reload. (default)
- R58 is part of this work, because the account picker makes a change of account in one tab easy, and a job description can hold private text. The two Settings forms already name the account in their drafts. (default)

## States

- **Old API with new web app:** if the bootstrap fields in R17 are missing, the app must treat the tour as seen and all Updates as read. The deploy workflow releases the API first, so this state is short.
- **Rollback:** the columns are nullable and additive. The previous API version ignores them, so a rollback needs no down migration.
- **Session expires during the tour:** the existing 401 redirect opens `/signin`. The tour starts again on the next Dashboard visit.
- **Two tabs:** each tab can show the tour until one tab saves `tourSeen` and the other tab reloads.
- **Save of `tourSeen` fails:** the tour does not restart in this tab. It can start again after the next full page load.
- **Browser Back unloads the page during the tour:** R31 applies. For example, Back right after onboarding loads `/onboarding`, which redirects to the Dashboard, and the tour starts again. This is accepted, because "Skip" ends it.
- **Old tab opens What's New after a newer tab did:** the old tab can save an older `id`, and the Latest Update then shows as unread again. This is accepted.
- **Limited mode:** the tour runs unchanged. No stop calls an AI endpoint or creates a record.

## Quality needs

- **Security:** the new fields use the existing authorization, onboarding gate and antiforgery filter of `PUT /settings`. Updates render as plain text.
- **Performance:** the tour code must load only when a tour starts.
- **Observability:** not applicable. The existing request logs cover `/auth/logout` and `/settings`.
- **Tests:** xUnit covers the API. Vitest covers the components and the unread rule. Playwright covers one full tour, one skip, the 320px layout, reduced motion and sign-out.
- **Existing tests:** the Playwright sign-in helper must save `tourSeen: true`, so the tour does not cover other tests. Tests that click "Sign out" in the header must open the Account menu first. These specs finish onboarding through the UI, so they must skip the tour on the Dashboard before they continue: `foundation-smoke`, `onboarding-limited`, `drills` and `explainer`.
- **Documents:** the build must update these files:
  - `docs/DESIGN_SYSTEM.md`: the avatar, the header controls below 400px, the tour and What's New
  - `docs/design-tokens.json`: a `tour` duration of 600ms. The `tokens` script in `web/package.json` then regenerates `web/src/app/tokens.css`
  - `docs/API_SPEC.md`, `docs/DATABASE_SCHEMA.md` and `docs/database/schema.sql`: the new fields and columns
  - `docs/DECISION_LOG.md`: the decisions of this spec
- **Manual check:** after deployment, confirm the real Google account picker. The local stack uses a fake sign-in.

## Out of scope

- An admin screen for Updates.
- Email or push notifications.
- Analytics for the tour.
- Sign-out from all devices, and revocation of sessions on the server.
- Tour stops for Glossary, Interview History, Job Descriptions and Resume.
- A Back control inside the tour.
- Read state for each separate Update.
