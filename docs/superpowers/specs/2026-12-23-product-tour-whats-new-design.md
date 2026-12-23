# Product Tour, What's New and Account Menu

**Tier:** Full · **Status:** draft · **Branch:** feat/product-tour-whats-new (from main)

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
- **R4:** If the logout request, the bootstrap request or the retry returns 401, the app must treat the user as signed out.
- **R5:** If sign-out fails for any other reason, the app must stay on the current page. It must show "Couldn't sign you out. Check your connection and try again." in an element with `role="alert"`.
- **R6:** The app must clear drafts, saved drill progress and the cached bootstrap only after sign-out succeeds. It must then open `/signin`.
- **R7:** The Delete account dialog and the Delete all data dialog must show the email address of the signed-in account.

### Account menu

- **R8:** The header must show the avatar as a button at every width from 320px. The button must have the accessible name "Account menu" and a minimum size of 44 by 44 pixels.
- **R9:** The Account menu must contain, in this order: the email address, "What's new", "Take the tour", "Settings" and "Sign out".
- **R10:** The header must no longer show the separate email text or the separate Sign out button. The Sign out control in Settings must stay, and must follow R2 to R6.
- **R11:** The Account menu must open with Enter, Space or a click. Escape must close it and return focus to the avatar button.
- **R12:** If the page has unsaved edits, Sign out and "Take the tour" must ask for confirmation through the existing unsaved-changes dialog.
- **R13:** On an interview page (`/interviews/{id}`), the Account menu must not show "Take the tour".

### Saved state

- **R14:** `app_settings` must gain two nullable columns: `tour_seen_at` (`timestamptz`) and `whats_new_seen_id` (`varchar(40)`). The migration must not backfill rows.
- **R15:** `PUT /api/v1/settings` must accept the optional field `tourSeen`. The only valid value is `true`; any other value must return 400 on the field `tourSeen`. If `tour_seen_at` is null, the API must set it to the current time. If it has a value, the API must keep that value.
- **R16:** `PUT /api/v1/settings` must accept the optional field `whatsNewSeenId`. It must be a string of 1 to 40 characters that matches `^[a-z0-9-]+$`; any other value must return 400 on the field `whatsNewSeenId`.
- **R17:** `GET /api/v1/bootstrap` must return `tourSeen` (boolean), `whatsNewSeenId` (string or null) and `accountCreatedAt` (timestamp).
- **R18:** The account export must include both columns in its `settings` object. Delete all data must set both columns to null.

### What's New

- **R19:** Updates must live in one typed file in `web/src/lib/whats-new/`. Each Update has `id`, `publishedAt` (ISO 8601 UTC), `title`, `body` and an optional link with `href` and `label`.
- **R20:** A unit test must fail if an `id` is duplicated or breaks the format in R16, if the Updates are not in newest-first order, or if an `href` is not a local path.
- **R21:** `/whats-new` must list all Updates, newest first, with the title, date, body and link of each one. The page title must be "What's new".
- **R22:** The Latest Update is unread when both conditions are true: its `id` differs from `whatsNewSeenId`, and its `publishedAt` is not earlier than `accountCreatedAt`.
- **R23:** While the Latest Update is unread, the avatar button and the "What's new" menu item must show a dot. The accessible name of the avatar button must then be "Account menu, new updates".
- **R24:** While the Latest Update is unread, the Dashboard must show a card directly below the hero section. The card must contain the title and body of the Latest Update, the link "See all updates" and a button with the accessible name "Dismiss update".
- **R25:** When the user opens `/whats-new` or dismisses the card, the app must save the `id` of the Latest Update as `whatsNewSeenId`. The card and both dots must disappear without a page reload.
- **R26:** If the save in R25 fails, the card and the dots must stay hidden until the next full page load. No error is shown.
- **R27:** The first release must contain at least four Updates: this release, "Ask about this", the AI answer coach and My Answers.

### Product Tour: start and end

- **R28:** The Product Tour must start by itself when all of these conditions are true:
  - the user is on `/`
  - onboarding is complete
  - `tourSeen` is `false`
  - the user has no open Interview
  - no tour has ended in this tab since the last full page load
- **R29:** "Take the tour" must start the Product Tour at stop 1 from any page that shows it, whatever the value of `tourSeen`.
- **R30:** When the user finishes or skips the Product Tour, the app must send `tourSeen: true`. A browser Back or Forward action during the tour counts as a skip.
- **R31:** If the user reloads or closes the page during the tour, the app must not save `tourSeen`.
- **R32:** If the user skips, the app must stay on the current page. When the tour ends, focus must move to the avatar button.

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
| 8 | `/settings#gemini-key` | Gemini API key card | Add your Gemini API key here to turn on the AI features. |
| 9 | `/` | Avatar button | Find updates, this tour and Sign out here. That's it. Start whenever you're ready. |

- **R34:** Below 768px, stops 2 to 7 must light the `h1` of the page, because the menu is hidden.
- **R35:** If the user has an open Interview, stop 4 must not open a page. It must light the "Resume interview" menu item, or show an unlit bubble below 768px.
- **R36:** If the lit element does not exist, the tour must light the `h1` of the page. If neither element appears within 5 seconds of the start of the stop, the tour must show the bubble in the centre with nothing lit.

### Product Tour: look and controls

- **R37:** During a stop, the page must be dimmed except for the lit element. A cursor must move to the lit element, and a bubble with the brand mark, the name "Coach" and the message must appear beside the cursor.
- **R38:** The bubble must stay inside the viewport at every width from 320px, in both themes.
- **R39:** The cursor must move in 600ms or less. The message must appear one character at a time and finish in 2 seconds or less.
- **R40:** A control bar at the bottom of the screen must show "Tap anywhere to continue", nine progress marks and a "Skip" button. At stop 9 the text must be "Tap anywhere to finish" and "Skip" must be hidden.
- **R41:** A click outside "Skip", or the Enter, Space or Right Arrow key, must complete the message if it is still being typed. Otherwise it must open the next stop. When "Skip" has focus, Enter and Space must skip.
- **R42:** Escape must skip the tour. At stop 9 Escape must finish it.
- **R43:** While the next page loads, the bar must show "Loading…" and must ignore clicks on the page. "Skip" and Escape must still work.
- **R44:** If the lit element is outside the viewport, the tour must scroll it into view. After a resize or a scroll, the lit area and the bubble must follow the element.
- **R45:** If the user prefers reduced motion, the cursor must not move gradually and the full message must appear at once.
- **R46:** The tour must be a modal dialog with the accessible name "Product tour". Focus must stay inside it. A screen reader must receive each full message one time, together with "Step N of 9".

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
- Browser Back counts as a skip. Otherwise Back to the Dashboard would restart the tour at once. (default)

## States

- **Old API with new web app:** if the bootstrap fields in R17 are missing, the app must treat the tour as seen and all Updates as read. The deploy workflow releases the API first, so this state is short.
- **Rollback:** the columns are nullable and additive. The previous API version ignores them, so a rollback needs no down migration.
- **Session expires during the tour:** the existing 401 redirect opens `/signin`. The tour starts again on the next Dashboard visit.
- **Two tabs:** each tab can show the tour until one tab saves `tourSeen` and the other tab reloads.
- **Save of `tourSeen` fails:** the tour does not restart in this tab. It can start again after the next full page load.
- **Limited mode:** the tour runs unchanged. No stop calls an AI endpoint or creates a record.

## Quality needs

- **Security:** the new fields use the existing authorization, onboarding gate and antiforgery filter of `PUT /settings`. Updates render as plain text.
- **Performance:** the tour code must load only when a tour starts.
- **Observability:** not applicable. The existing request logs cover `/auth/logout` and `/settings`.
- **Tests:** xUnit covers the API. Vitest covers the components and the unread rule. Playwright covers one full tour, one skip, the 320px layout, reduced motion and sign-out.
- **Existing tests:** the Playwright sign-in helper must save `tourSeen: true`, so the tour does not cover other tests. Tests that click "Sign out" in the header must open the Account menu first.
- **Manual check:** after deployment, confirm the real Google account picker. The local stack uses a fake sign-in.

## Out of scope

- An admin screen for Updates.
- Email or push notifications.
- Analytics for the tour.
- Sign-out from all devices, and revocation of sessions on the server.
- Tour stops for Glossary, Interview History, Job Descriptions and Resume.
- A Back control inside the tour.
- Read state for each separate Update.
