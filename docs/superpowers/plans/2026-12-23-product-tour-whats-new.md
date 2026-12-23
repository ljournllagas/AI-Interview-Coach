# Product Tour, What's New and Account Menu Implementation Plan

**Status:** approved

**Spec:** docs/superpowers/specs/2026-12-23-product-tour-whats-new-design.md

> To execute or resume this plan, invoke /planning.

**Goal:** Give each user one guided tour, a What's New page, a reliable sign-out and the Google account picker.

**Architecture:** The API stores two nullable values for each user in `app_settings`. It accepts them on `PUT /api/v1/settings` and returns them on `GET /api/v1/bootstrap`. Two client providers in the `(app)` layout hold the unread state and the tour state, so the header, the Dashboard and the pages share them. The tour player is a separate module that the tour provider imports only when a tour starts.

## Global Constraints

- Prefix shell commands with `rtk`. Run web commands from `web/` and `dotnet` commands from the repo root.
- Read the matching guide in `web/node_modules/next/dist/docs/` before you use a Next.js API. This version differs from older ones.
- Add no new library.
- Use only existing design tokens, plus the one `tour` duration from Task 8.
- Each interactive control must be at least 44 by 44 pixels. Each view must work from 320px, in both themes.
- Copy each user-visible string from the spec exactly.
- If the bootstrap fields from Task 3 are missing, treat the tour as seen and all Updates as read.
- Do not log email addresses, `whatsNewSeenId` values or tokens.
- Name the `R`s in each commit message.
- Integration tests need Docker. `scripts/e2e-up.ps1` recreates only the local test database in `docker-compose.test.yml`.

## Choices

- **Sign-out uses its own `fetch` calls, not `apiFetch`.** R4 forbids the shared 401 redirect, and `getBootstrap()` inside `apiFetch` has the same redirect. The request uses `redirect: "manual"`, so a failed load of `/signin` cannot look like a failed sign-out.
- **The Account menu is a popover with links and buttons, not an ARIA `menu`.** It holds an email address and error messages, which an ARIA `menu` must not contain.
- **"Take the tour" keeps the current behaviour of "Discard and leave".** The dialog clears the drafts before the tour starts. The spec protects drafts only for Sign out.
- **The Account menu reopens in a `setTimeout` of 0 after the unsaved-changes dialog.** Otherwise the click that confirms the dialog can count as a click outside the menu.
- **The tour uses the Base UI dialog with `modal="trap-focus"`.** `modal={true}` locks page scroll, and the tour must scroll the page (R44).
- **The tour checks the page every 100ms during a stop.** One check finds a ready page, an error screen and a redirect.
- **The bubble appears after the cursor arrives.** The 2-second limit in R39 starts when the bubble appears.
- **Text for the four first Updates is in Task 6.** The spec fixes their subjects, not their wording.
- **`publishedAt` of this release is set in Task 12.** A date in the future would mark the Update as unread for accounts created before that date.

## Review Focus

- A sign-out fails after the user clicked "Discard and leave": the session is still active, the drafts are still saved and the error is visible. (Tasks 4 and 7)
- `whatsNewSeenId` ends with a newline: the API returns 400. In .NET, `$` in a regular expression also matches before a final newline. (Task 3)
- The user presses Back during the tour: the tour ends one time, saves `tourSeen` and does not restart. (Task 10)
- The tour stops on a page that shows the error screen, which also has an `h1`: the tour ends and lights nothing. (Tasks 8 and 9)
- The user closes the Account menu while the tour code loads: no tour appears later. (Task 10)

---

### Task 1: Google account picker

**Covers:** R1
**Risk:** high — auth

**Files:**
- Modify: `src/InterviewCoach.Api/Auth/AuthSetup.cs` (`OnRedirectToIdentityProvider`, near line 120)
- Test: `tests/InterviewCoach.IntegrationTests/Auth/LoginChallengeTests.cs`

**Interfaces:**
- Consumes: none
- Produces: none

- [x] **Step 1: Write the failing test.** Add this line to `Login_redirects_to_google_with_public_origin_callback`:

```csharp
Assert.Equal("select_account", query["prompt"]);
```

- [x] **Step 2: See it fail.** Run `rtk dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~LoginChallengeTests"`. Expected: FAIL, expected `select_account`, actual `null`.
- [x] **Step 3: Implement.** Set `context.ProtocolMessage.Prompt = "select_account"` beside the existing `ResponseMode` line.
- [x] **Step 4: See it pass.** Run the same command. Expected: PASS.
- [x] **Step 5: Commit** `fix(auth): ask Google for the account picker (R1)`.

### Task 2: Seen-state columns

**Covers:** R14, R18
**Risk:** high — schema and persisted data

**Files:**
- Modify: `src/InterviewCoach.Domain/Settings/AppSettings.cs`
- Modify: `src/InterviewCoach.Infrastructure/Persistence/Configurations/AppSettingsConfiguration.cs`
- Create: the migration `AddTourAndWhatsNewSeenState` in `src/InterviewCoach.Infrastructure/Persistence/Migrations/`
- Modify: `src/InterviewCoach.Infrastructure/Users/AccountExportService.cs` (`settings` object, near line 274)
- Modify: `src/InterviewCoach.Infrastructure/Deletion/DeletionService.cs` (settings reset, near line 209)
- Modify: `docs/database/schema.sql` (`CREATE TABLE app_settings`)
- Test: `tests/InterviewCoach.IntegrationTests/Deletion/AllDataDeletionTests.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Endpoints/SettingsTests.cs`

**Interfaces:**
- Consumes: none
- Produces: `AppSettings.TourSeenAt : DateTimeOffset?` and `AppSettings.WhatsNewSeenId : string?`

- [x] **Step 1: Write the failing tests.**

In `Delete_all_empties_user_data_and_keeps_integrity_records`, seed both values beside the other settings (line 264) and assert the reset (line 329):

```csharp
settings.TourSeenAt = DateTimeOffset.UtcNow;
settings.WhatsNewSeenId = "2026-12-product-tour";
// after the delete
Assert.Null(resetSettings.TourSeenAt);
Assert.Null(resetSettings.WhatsNewSeenId);
```

In `SettingsTests`, add `Export_includes_tour_and_whats_new_state`. Set both columns through `factory.CreateDbContext()`, sign in, and read `/api/v1/account/export`. Set both columns back to null at the end of the test.

```csharp
var settings = export.GetProperty("settings");
Assert.Equal("2026-12-product-tour", settings.GetProperty("whatsNewSeenId").GetString());
Assert.Equal(JsonValueKind.String, settings.GetProperty("tourSeenAt").ValueKind);
```

- [x] **Step 2: See them fail.** Run `rtk dotnet build`. Expected: FAIL, `AppSettings` has no definition for `TourSeenAt`.
- [x] **Step 3: Implement.**
  - Add the two properties. Set `HasMaxLength(40)` on `WhatsNewSeenId`. Add no backfill and no check constraint.
  - Run `rtk dotnet ef migrations add AddTourAndWhatsNewSeenState --project src/InterviewCoach.Infrastructure --startup-project src/InterviewCoach.Api`.
  - Confirm that `Up` contains only two nullable `AddColumn` calls, and that `Down` contains only two `DropColumn` calls.
  - Add both values to the export and set both to null in the delete.
  - Add `tour_seen_at timestamp with time zone` and `whats_new_seen_id character varying(40)` to `schema.sql`.
- [x] **Step 4: See them pass.** Run `rtk dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~AllDataDeletionTests|FullyQualifiedName~SettingsTests|FullyQualifiedName~InitialMigrationTests"`. Expected: PASS.
- [x] **Step 5: Commit** `feat(settings): store tour and What's New state (R14, R18)`.

The spec section "Rollback" covers a rollback: the previous API version ignores the columns.

**Ruling:** `scripts/replay-tombstones.mjs` and its test also reset both columns — the script repeats "Delete all data" after a backup restore, so R18 applies there too.

### Task 3: Settings and bootstrap contract

**Covers:** R15, R16, R17
**Risk:** high — external contract

**Files:**
- Modify: `src/InterviewCoach.Api/Endpoints/SettingsEndpoints.cs` (`Update`)
- Modify: `src/InterviewCoach.Infrastructure/Settings/SettingsService.cs`
- Modify: `src/InterviewCoach.Application/Settings/SettingsService.cs` (new record)
- Modify: `src/InterviewCoach.Api/Endpoints/BootstrapEndpoints.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Endpoints/SettingsTests.cs`
- Test: `tests/InterviewCoach.IntegrationTests/Endpoints/BootstrapTests.cs`

**Interfaces:**
- Consumes: `AppSettings.TourSeenAt`, `AppSettings.WhatsNewSeenId` (Task 2)
- Produces, in C#:
  - `public sealed record SeenState(bool TourSeen, string? WhatsNewSeenId, DateTimeOffset AccountCreatedAt);`
  - `Task<SeenState> SettingsService.GetSeenStateAsync(CancellationToken cancellationToken)`
- Produces, in JSON:
  - `PUT /api/v1/settings` accepts `tourSeen` and `whatsNewSeenId`
  - `GET /api/v1/bootstrap` returns `tourSeen`, `whatsNewSeenId` and `accountCreatedAt`

- [x] **Step 1: Write the failing tests.** Reset both columns to null at the start of each test that reads them, because the collection shares one database.

`SettingsTests`:

```csharp
[Theory]
[InlineData("""{"tourSeen":false}""", "tourSeen")]
[InlineData("""{"tourSeen":null}""", "tourSeen")]
[InlineData("""{"tourSeen":"true"}""", "tourSeen")]
[InlineData("""{"whatsNewSeenId":null}""", "whatsNewSeenId")]
[InlineData("""{"whatsNewSeenId":7}""", "whatsNewSeenId")]
[InlineData("""{"whatsNewSeenId":""}""", "whatsNewSeenId")]
[InlineData("""{"whatsNewSeenId":"Has-Capitals"}""", "whatsNewSeenId")]
[InlineData("""{"whatsNewSeenId":"ends-with-newline\n"}""", "whatsNewSeenId")]
[InlineData("""{"whatsNewSeenId":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"}""", "whatsNewSeenId")] // 41
public async Task Invalid_seen_state_is_400(string json, string field)
// Assert: 400, and errors has the property `field`.
```

Add `First_tour_seen_time_is_kept`. Send `{"tourSeen":true}` two times. Assert that `TourSeenAt` in the database has the same non-null value after both calls.

`BootstrapTests`, new test `Returns_seen_state_and_account_creation_time`:

```csharp
Assert.False(before.GetProperty("tourSeen").GetBoolean());
Assert.Equal(JsonValueKind.Null, before.GetProperty("whatsNewSeenId").ValueKind);
Assert.Equal(user.CreatedAt, before.GetProperty("accountCreatedAt").GetDateTimeOffset());
// after PUT {"tourSeen":true,"whatsNewSeenId":"2026-12-product-tour"}
Assert.True(after.GetProperty("tourSeen").GetBoolean());
Assert.Equal("2026-12-product-tour", after.GetProperty("whatsNewSeenId").GetString());
```

- [x] **Step 2: See them fail.** Run `rtk dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~SettingsTests|FullyQualifiedName~BootstrapTests"`. Expected: FAIL. The invalid values return 200, and `tourSeen` is missing from bootstrap.
- [x] **Step 3: Implement.**
  - Validate in `Update` with the pattern of the existing fields. Check the characters of `whatsNewSeenId` in code (`a`–`z`, `0`–`9`, `-`), not with a `$` pattern.
  - Use these messages: `Send true to mark the tour as seen.` and `Send an update id of 1 to 40 lowercase letters, digits or hyphens.`
  - In `UpdateAsync`, set `TourSeenAt` only if it is null.
  - `GetSeenStateAsync` reads `CreatedAt` from `db.Users` with the `UserId` of the settings row.
- [x] **Step 4: See them pass.** Run the same command. Expected: PASS.
- [x] **Step 5: Commit** `feat(settings): accept and return tour and What's New state (R15, R16, R17)`.

### Task 4: Reliable sign-out

**Covers:** R2, R3, R4, R5, R6, R12 (Sign out)
**Risk:** high — auth

**Files:**
- Create: `web/src/lib/sign-out.ts`
- Create: `web/src/lib/sign-out.test.ts`
- Modify: `web/src/lib/use-unsaved-changes.ts`
- Modify: `web/src/components/app-shell/unsaved-changes-guard.tsx`
- Modify: `web/src/components/app-shell/sign-out-button.tsx`
- Test: `web/src/components/app-shell/sign-out-button.test.tsx`

**Interfaces:**
- Consumes: `getCachedBootstrap()` and `invalidateBootstrap()` from `@/lib/api/client`
- Produces:

```ts
// sign-out.ts
export const signOutError = "Couldn't sign you out. Check your connection and try again.";
export async function endSession(): Promise<boolean>; // true = signed out
export type SignOutStatus = "idle" | "pending" | "failed";
export function useSignOut(): { status: SignOutStatus; signOut: () => Promise<void>; reset: () => void };

// use-unsaved-changes.ts
export function requestLeave(leave: () => void, options?: { keepDrafts?: boolean }): void;
export function takeLeaveRequest(): { leave: () => void; keepDrafts: boolean } | null;
```

- [x] **Step 1: Write the failing tests.**

`sign-out.test.ts` stubs `fetch` and covers `endSession`:

| Logout response | Bootstrap response | Retry | Result | Logout calls |
|---|---|---|---|---|
| `type: "opaqueredirect"` | cached | none | `true` | 1 |
| 400 | 200, token `fresh` | opaque redirect | `true` | 2, the second with `X-CSRF-TOKEN: fresh` |
| 400 | 200 | 400 | `false` | 2 |
| 400 | 401 | none | `true` | 1 |
| 400 | 503 | none | `false` | 1 |
| 401 | cached | none | `true` | 1 |
| 503 | cached | none | `false` | 1 |
| `fetch` rejects | cached | none | `false` | 1 |

Also assert that `window.location.href` does not change in the 401 cases.

In `sign-out-button.test.tsx`, replace the `apiFetch` mock with a stub of `fetch`. Do not mock `endSession`: `useSignOut` calls it inside the same module, so `vi.mock` cannot replace it. Return `{ type: "opaqueredirect" }` for a successful logout and status 503 for a failed one. Keep the current cases and add these:

```ts
it("shows_progress_and_ignores_more_clicks") // "Signing out…", one POST /auth/logout after 2 clicks
it("shows_the_error_and_stays_when_sign_out_fails")
// role="alert" has signOutError; push not called; drill progress still stored
it("keeps_the_drafts_when_sign_out_fails_after_discard")
// dirty page → "Discard and leave" → logout returns 503 → the unsaved-draft key is still in sessionStorage
```

- [x] **Step 2: See them fail.** Run `rtk npx vitest run src/lib/sign-out.test.ts src/components/app-shell/sign-out-button.test.tsx`. Expected: FAIL, `sign-out` cannot be resolved.
- [x] **Step 3: Implement.**
  - `endSession` uses plain `fetch`. It sends `POST /auth/logout` with `redirect: "manual"`. It reads the token from `getCachedBootstrap()`, or from a new `GET /api/v1/bootstrap` if there is none.
  - Success is an opaque redirect, a 2xx status or a 401.
  - `useSignOut` clears drafts, drill progress and the bootstrap cache only when `endSession` returns `true`. It then calls `router.push("/signin")` and `router.refresh()`.
  - The guard skips `discardDrafts()` if `keepDrafts` is true. Sign out passes `keepDrafts: true`.
  - `SignOutButton` shows the error directly below the button, in an element with `role="alert"`.
- [x] **Step 4: See them pass.** Run the same command, plus `src/components/app-shell/unsaved-changes-guard.test.tsx` and `src/components/settings/account-section.test.tsx`. Expected: PASS.
- [x] **Step 5: Commit** `fix(auth): sign out only when the session ends (R2-R6, R12)`.

### Task 5: Account email in the delete dialogs

**Covers:** R7

**Files:**
- Modify: `web/src/components/settings/delete-account-dialog.tsx`, `web/src/components/settings/account-section.tsx`
- Modify: `web/src/components/deletion/delete-all-data.tsx`, `web/src/app/(app)/settings/page.tsx` (line 226)
- Test: `web/src/components/settings/delete-account-dialog.test.tsx`, `web/src/components/deletion/delete-all-data.test.tsx`

**Interfaces:**
- Consumes: none
- Produces: `DeleteAccountDialog({ email }: { email: string })` and `DeleteAllData({ email }: { email: string })`

- [x] **Step 1: Write the failing tests.** Pass `email="ada@example.com"` in each existing render. Add one test for each dialog that opens it and asserts:

```ts
expect(within(screen.getByRole("dialog")).getByText("ada@example.com")).toBeTruthy();
```

- [x] **Step 2: See them fail.** Run `rtk npx vitest run src/components/settings/delete-account-dialog.test.tsx src/components/deletion/delete-all-data.test.tsx`. Expected: FAIL, unable to find `ada@example.com`.
- [x] **Step 3: Implement.** Show `Signed in as <email>` below the description, with the markup from `account-section.tsx`. Long addresses must wrap.
- [x] **Step 4: See them pass.** Run the same command. Expected: PASS.
- [x] **Step 5: Commit** `feat(settings): name the account in the delete dialogs (R7)`.

### Task 6: What's New data, page and Dashboard card

**Covers:** R19, R20, R21, R22, R24, R25, R26, R27, R49

**Files:**
- Create: `web/src/lib/whats-new/updates.ts`, `web/src/lib/whats-new/updates.test.ts`
- Create: `web/src/components/whats-new/whats-new-provider.tsx`, `web/src/components/whats-new/whats-new-card.tsx`, `web/src/components/whats-new/mark-seen.tsx`, `web/src/components/whats-new/whats-new.test.tsx`
- Create: `web/src/app/(app)/whats-new/page.tsx`
- Modify: `web/src/lib/api/client.ts` (`Bootstrap` type), `web/src/app/(app)/layout.tsx`, `web/src/app/(app)/page.tsx` (after the hero section, line 321), `web/src/components/app-shell/nav.ts` (`pageTitles`)
- Test: `web/src/components/app-shell/app-shell.test.tsx`

**Interfaces:**
- Consumes: the bootstrap fields from Task 3
- Produces:

```ts
// client.ts, optional because an older API does not send them
tourSeen?: boolean; whatsNewSeenId?: string | null; accountCreatedAt?: string;

// updates.ts
export type Update = { id: string; publishedAt: string; title: string; body: string; link?: { href: string; label: string } };
export const updates: readonly Update[];           // newest first
export const latestUpdate: Update;                 // updates[0]
export function isLatestUnread(
  seen: { whatsNewSeenId?: string | null; accountCreatedAt?: string }, list?: readonly Update[]): boolean;

// whats-new-provider.tsx
export function WhatsNewProvider(props: { initialUnread: boolean; children: React.ReactNode }): React.JSX.Element;
export function useWhatsNew(): { unread: boolean; markSeen: () => void }; // default: { unread: false, markSeen: no-op }
```

- [x] **Step 1: Write the failing tests.**

`updates.test.ts` checks the real file (R20):

- each `id` is unique and matches `/^[a-z0-9-]{1,40}$/`
- each `publishedAt` is later than the next one
- each `href` matches `/^\/(?!\/)/`
- the file has at least four Updates

It checks `isLatestUnread` with a list of `b` (2026-12-20) and `a` (2026-12-10):

| `whatsNewSeenId` | `accountCreatedAt` | Unread |
|---|---|---|
| `null` | 2026-12-01 | true |
| `"a"` | 2026-12-01 | true |
| `"b"` | 2026-12-01 | false |
| `"z"` (unknown) | 2026-12-01 | false |
| `null` | 2026-12-21 | false |
| `null` | 2026-12-20, the same instant as `b` | true |
| `undefined` | `undefined` | false |

`whats-new.test.tsx`:

```ts
it("card_shows_the_latest_update_and_dismiss_hides_it") // PUT body {"whatsNewSeenId": latestUpdate.id}; one call
it("failed_save_keeps_the_card_hidden_without_an_error")
it("card_stays_hidden_after_a_failed_save_when_the_provider_mounts_again") // unmount, render with initialUnread
it("opening_the_page_marks_the_latest_update_as_seen_only_while_unread")
it("page_lists_every_update_newest_first_with_h1_whats_new")
```

`app-shell.test.tsx`: `pageTitle("/whats-new")` and `pageShortTitle("/whats-new")` are `What's new`. `navItems` still has 12 entries.

- [x] **Step 2: See them fail.** Run `rtk npx vitest run src/lib/whats-new src/components/whats-new src/components/app-shell/app-shell.test.tsx`. Expected: FAIL, the modules do not exist.
- [x] **Step 3: Implement.**
  - The layout computes `initialUnread` with `isLatestUnread(bootstrap)` and wraps the shell in `WhatsNewProvider`.
  - `markSeen` does nothing if `unread` is false. Otherwise it sets `unread` to false first, then sends the `PUT` and ignores a failure.
  - `markSeen` also sets a module-level variable. While it is set, a new mount of the provider starts with `unread` false, whatever `initialUnread` is. The layout mounts again after "Re-run guided setup" without a page load, and R26 still applies then. Call `vi.resetModules()` between tests.
  - The card uses the existing `Card`, a link "See all updates" to `/whats-new` and a button with the accessible name "Dismiss update".
  - The page uses `PageHeader`, `formatManilaDate` and plain text.
  - Put this comment above `updates`: `// Never change or remove the id of a published Update: accounts store it.`
  - Use these Updates:

| `id` | `publishedAt` | Title | Body | Link |
|---|---|---|---|---|
| `2026-12-product-tour` | `2026-12-23T00:00:00Z` until Task 12 | A tour, and a place for updates | Take a short tour of the app from the Account menu. New features now appear on this page. Sign out has moved into the same menu, and you can choose a Google account each time you sign in. | `/settings` "Open Settings" |
| `2026-12-explain-this` | `2026-12-22T07:58:13Z` | Explain this | Ask for a simpler explanation, an example or the reason behind a Study lesson or a Prep Bank answer. | `/study` "Open Study" |
| `2026-12-my-answers` | `2026-12-22T03:29:10Z` | My Answers | Find the answers from your past practice in one place. | `/answers` "Open My Answers" |
| `2026-12-answer-coach` | `2026-12-22T02:35:34Z` | AI answer coach | Write an answer to a practice question and get feedback on it. | `/drills` "Open Interview Drills" |

- [x] **Step 4: See them pass.** Run the same command, plus `"src/app/(app)/app-layout.test.tsx"` and `"src/app/(app)/dashboard.test.tsx"`. Expected: PASS.
- [x] **Step 5: Commit** `feat(whats-new): add the updates page and Dashboard card (R19-R22, R24-R27, R49)`.

### Task 7: Account menu

**Covers:** R8, R9 (without "Take the tour"), R10, R11, R12, R23, R47, R48

**Files:**
- Create: `web/src/components/app-shell/account-menu.tsx`, `web/src/components/app-shell/account-menu.test.tsx`
- Modify: `web/src/components/app-shell/header.tsx`, `web/src/components/app-shell/sign-out-button.tsx`, `web/src/components/settings/account-section.tsx`
- Test: `web/src/components/app-shell/app-shell.test.tsx` (lines 88–125 and 232–237), `web/src/components/app-shell/sign-out-button.test.tsx`
- Modify: `web/e2e/helpers.ts`, `web/e2e/drills.spec.ts` (lines 122 and 231), `web/e2e/foundation-smoke.spec.ts` (line 71)
- Create: `web/e2e/account-menu.spec.ts`

**Interfaces:**
- Consumes: `useSignOut`, `signOutError`, `requestLeave` (Task 4); `useWhatsNew` (Task 6)
- Produces:
  - `AccountMenu({ email }: { email: string })`; its trigger has `data-tour="account-menu"`
  - e2e helper `signOutFromHeader(page: Page): Promise<void>`

- [x] **Step 1: Write the failing unit tests** in `account-menu.test.tsx`:

```ts
it("opens_from_the_avatar_with_items_in_order") // email, What's new, Settings, Sign out
it("escape_closes_and_returns_focus_to_the_avatar")
it("shows_dots_and_the_unread_name") // button name "Account menu, new updates"; dot on the item too
it("stays_open_while_signing_out") // Escape and an outside click do nothing; "Signing out…"
it("shows_the_error_below_sign_out") // role="alert" with signOutError, inside the menu
it("clears_the_error_when_the_menu_closes")
it("reopens_after_discard_and_then_signs_out") // dirty page; use findBy because of the 0 ms timer
```

In `app-shell.test.tsx`, replace the avatar and Sign out assertions. At each route, the header has a button "Account menu" with the class `size-11`, no class `max-[400px]:hidden`, no "Sign out" button and no visible email.

- [x] **Step 2: See them fail.** Run `rtk npx vitest run src/components/app-shell`. Expected: FAIL, `account-menu` cannot be resolved.
- [x] **Step 3: Implement.**
  - Build the menu on `web/src/components/ui/popover.tsx` with a controlled `open` value. Ignore each close request while `status` is `pending`.
  - Move `initials` from `header.tsx` into `account-menu.tsx`.
  - Close the menu when the user activates "What's new" or "Settings".
  - `SignOutButton` is now used only in Settings. Remove its `showLabel` prop and its header styles.
- [x] **Step 4: See them pass.** Run the same command, plus `src/components/settings`. Expected: PASS.
- [x] **Step 5: Write the e2e tests.** `signOutFromHeader` opens "Account menu" and clicks "Sign out". Use it at the three existing places. In `account-menu.spec.ts`, use `resetAppState` and `signIn`, then cover:
  - 320px and 1280px: the avatar is visible, at least 44 by 44 pixels, and the page has no horizontal overflow with the menu open
  - logout returns 503 through `page.route`: the alert is visible, the URL is unchanged and `/auth/me` returns 200
  - logout is aborted through `page.route`: the same result
  - the first logout request has a changed `X-CSRF-TOKEN` header: the retry succeeds, the URL is `/signin` and `/auth/me` returns 401
- [x] **Step 6: Run them.** Run `rtk proxy pwsh scripts/e2e-up.ps1`, then `rtk npx playwright test account-menu foundation-smoke drills` from `web/`. Expected: PASS.
- [x] **Step 7: Commit** `feat(shell): move account actions into an Account menu (R8-R12, R23, R47, R48)`.

### Task 8: Tour stops, page state and geometry

**Covers:** R33, R34, R35, R36, R38, R39, R51, R54, R55, R56

**Files:**
- Create: `web/src/lib/tour/stops.ts`, `web/src/lib/tour/page-state.ts`, `web/src/lib/tour/geometry.ts`, and one `.test.ts` beside each
- Modify: `web/src/components/app-shell/nav.ts`, `sidebar.tsx`, `tablet-rail.tsx` (add `data-tour`)
- Modify: `web/src/app/(app)/page.tsx` ("Your next step" section), `web/src/app/(app)/error.tsx`, `web/src/components/connecting-shell.tsx`
- Modify: `docs/design-tokens.json`, then run `rtk npm run tokens` to regenerate `web/src/app/tokens.css`

**Interfaces:**
- Consumes: `data-tour="account-menu"` (Task 7)
- Produces:

```ts
// stops.ts
export type TourStop = { page: string; target: string; message: string };
export const tourStops: readonly TourStop[]; // nine, text from R33
export type OpenInterview = "none" | "open" | "unknown";
export type ResolvedStop = { page: string | null; target: string; fallbackToHeading: boolean; message: string };
export function resolveStop(index: number, openInterview: OpenInterview): ResolvedStop;

// page-state.ts
export type PageState = "loading" | "ready" | "failed";
export function readPageState(input: { page: string | null; startPath: string; path: string; root: ParentNode }): PageState;
export function findTarget(stop: ResolvedStop, root: ParentNode): HTMLElement | null;

// geometry.ts
export type Box = { left: number; top: number; width: number; height: number };
export function cursorPoint(target: Box | null, viewport: { width: number; height: number }): { x: number; y: number };
export function placeBubble(input: {
  target: Box | null; bubble: { width: number; height: number };
  viewport: { width: number; height: number }; barHeight: number }): { left: number; top: number };
export const cursorMoveMs = 600;
export function typedLength(message: string, elapsedMs: number): number;
```

- [x] **Step 1: Write the failing tests.**

`stops.test.ts`: the nine `page` and `message` values equal the R33 table. For index 3:

| `openInterview` | `page` | `fallbackToHeading` | `message` |
|---|---|---|---|
| `none` | `/interviews/new` | true | Start a practice interview here. Answer by text or by voice. |
| `open` | `null` | false | You have an interview in progress. Resume it from the menu. |
| `unknown` | `null` | false | Start a practice interview here. Answer by text or by voice. |

`page-state.test.ts` (jsdom):

| Condition | Result |
|---|---|
| path is the start path, not the page | `loading` |
| path is the page, no `#main-content h1` | `loading` |
| path is the page, with an `h1` | `ready` |
| `page` is `null` and path is the start path | `ready` |
| `[data-app-state="error"]` is present with an `h1` | `failed` |
| `[data-app-state="connecting"]` is present | `failed` |
| path is neither the start path nor the page | `failed` |

For `findTarget`, stub `getClientRects`, because jsdom returns no boxes. A hidden target with `fallbackToHeading` returns the `h1`. A hidden target without it returns `null`. If two elements match, the visible one wins.

`geometry.test.ts`: for viewports 320×568, 768×650 and 1280×800, with `barHeight` 88, test a target in each corner, a full-width target, a target taller than the viewport and `null`. The bubble must stay at least 12px from each edge and above the bar. With `null`, the bubble is centred. `typedLength(message, 2000)` equals `message.length` for each stop, and `typedLength(message, 0)` is 0.

- [x] **Step 2: See them fail.** Run `rtk npx vitest run src/lib/tour`. Expected: FAIL, the modules do not exist.
- [x] **Step 3: Implement.**
  - Targets are CSS selectors: `[data-tour="next-step"]`, `[data-tour="career-profiles"]`, `[data-tour="study"]`, `[data-tour="new-interview"]`, `[data-tour="coding"]`, `[data-tour="drills"]`, `[data-tour="progress"]`, `#gemini-key` and `[data-tour="account-menu"]`.
  - Add `tourId?: string` to `NavItem` and set it on the six items. `navFor` copies it, so "Resume interview" keeps `new-interview`. Both rails render `data-tour={item.tourId}`.
  - Add `data-app-state="error"` to the root element of `error.tsx`. Add `data-app-state="connecting"` to both `main` elements of `ConnectingShell`.
  - `readPageState` checks `failed` before `ready` (R56).
  - `placeBubble` tries four positions, 16px from the target: right, below, above, left. It uses the first position that fits. If none fits, it clamps the "below" position to the limits.
  - `cursorPoint` returns the point `min(width - 12, 160)` from the left edge and `min(12, height / 2)` above the bottom edge of the target. It clamps the point to the viewport. With `null`, it returns the centre.
  - `typedLength` shows one character each `min(30, 1800 / length)` milliseconds.
  - Add `"tour": 600` to `motion.durationsMs`.
- [x] **Step 4: See them pass.** Run `rtk npx vitest run src/lib/tour src/components/app-shell scripts/build-tokens.test.ts`. Expected: PASS.
- [x] **Step 5: Commit** `feat(tour): add tour stops, page state and geometry (R33-R36, R38, R39, R51, R54-R56)`.

**Ruling:** `readPageState` looks for the error and "Connecting" screens only after the browser path is the page of the stop. Otherwise a tour that starts on an error screen would end at once, before it could leave that screen.

### Task 9: Tour player

**Covers:** R37, R38, R39, R40, R41, R42, R43, R44, R45, R46, R50, R51

**Files:**
- Create: `web/src/components/tour/tour-player.tsx`, `web/src/components/tour/tour-player.test.tsx`
- Modify: `web/src/components/app-shell/brand-mark.tsx` (export `BrandTile`)

**Interfaces:**
- Consumes: everything that Task 8 produces
- Produces:

```ts
export type TourOutcome = "finished" | "skipped" | "aborted";
export default function TourPlayer(props: {
  openInterview: Promise<OpenInterview>; // never rejects
  onEnd: (outcome: TourOutcome) => void; // called one time
}): React.JSX.Element;
```

- [x] **Step 1: Write the failing tests.** Use fake timers. Mock `usePathname` and `useRouter`. Render the target elements and an `h1` in `#main-content`.

```ts
it("is_a_modal_dialog_named_product_tour_with_focus_on_the_continue_button")
it("first_click_completes_the_message_and_the_second_opens_the_next_stop") // router.replace("/career-profiles"), never push
it("enter_and_space_on_skip_end_the_tour_as_skipped")
it("right_arrow_advances_while_skip_has_focus")
it("held_enter_does_not_advance_more_than_one_step") // keydown with repeat: true
it("shows_loading_and_ignores_clicks_until_the_page_is_ready") // skip and Escape still work
it("stop_4_waits_for_the_open_interview_result")
it("stop_4_with_an_open_interview_opens_no_page")
it("last_stop_hides_skip_and_finishes_on_click_and_on_escape") // outcome "finished"
it("popstate_ends_the_tour_as_skipped_one_time")
it("error_screen_or_redirect_ends_the_tour_as_aborted")
it("reduced_motion_shows_the_full_message_at_once")
it("announces_step_and_full_message_one_time_for_each_stop") // "Step 1 of 9", live region
it("returns_focus_to_the_continue_button_when_the_page_takes_it")
```

- [x] **Step 2: See them fail.** Run `rtk npx vitest run src/components/tour`. Expected: FAIL, `tour-player` cannot be resolved.
- [x] **Step 3: Implement.** Read the `hallmark` and `impeccable` skills before you style it.
  - Use the Base UI dialog primitive with `modal="trap-focus"`, `aria-modal="true"`, and a popup that covers the viewport above all other layers (`z-[60]`). Set `initialFocus` to the continue button and `finalFocus` to `[data-tour="account-menu"]`.
  - Put one click handler on the popup. The continue button has no handler of its own, because its click bubbles to the popup. Clicks on "Skip" do not reach it. Prevent the default of `mousedown` on the popup, so focus stays on the button.
  - Prevent the default of each `keydown` event that has `repeat: true` for Enter, Space or Right Arrow. Otherwise the browser sends a click for each repeat.
  - Dim the page with one fixed element at the lit box and a very large `box-shadow`. If nothing is lit, dim the full viewport.
  - Measure the lit element on resize, on scroll (capture phase) and with a `ResizeObserver` on `document.body`. If it is outside the viewport or under the control bar, call `scrollIntoView({ block: "center" })` one time at the start of the stop.
  - Move the cursor with a CSS transform and `--duration-tour`. Use no transition with reduced motion.
  - The typed text is `aria-hidden`. One separate live region holds `Step N of 9. <message>`.
  - The continue button uses `aria-disabled` while the page loads, so it keeps focus.
  - Open each page with `router.replace`, and only if the current path is different.
- [x] **Step 4: See them pass.** Run the same command. Expected: PASS.
- [x] **Step 5: Commit** `feat(tour): add the tour player (R37-R46, R50, R51)`.

**Ruling:** one `requestAnimationFrame` loop reads the page state, measures the lit element and types the message. It replaces the separate resize, scroll and `ResizeObserver` listeners. It is less code, and it also follows CSS animations, which those listeners do not report.

### Task 10: Tour start, end and saved state

**Covers:** R9, R12, R13, R28, R29, R30, R31, R32, R35, R52, R53, R57

**Files:**
- Create: `web/src/components/tour/tour-provider.tsx`, `web/src/components/tour/tour-provider.test.tsx`
- Modify: `web/src/app/(app)/layout.tsx`, `web/src/components/app-shell/account-menu.tsx`
- Test: `web/src/components/app-shell/account-menu.test.tsx`
- Modify: `web/e2e/helpers.ts`, `web/e2e/foundation-smoke.spec.ts`, `web/e2e/onboarding-limited.spec.ts`, `web/e2e/drills.spec.ts` (line 297), `web/e2e/explainer.spec.ts` (line 40)

**Interfaces:**
- Consumes: `TourPlayer`, `TourOutcome` (Task 9); `OpenInterview` (Task 8)
- Produces:

```ts
export function TourProvider(props: { autoStart: boolean; children: React.ReactNode }): React.JSX.Element;
export function useTour(): { startTour: (signal: AbortSignal) => Promise<"started" | "failed" | "cancelled"> };
export const tourError = "Couldn't start the tour. Reload the page and try again.";
```

- e2e helper `skipTour(page: Page): Promise<void>`: waits for the dialog "Product tour", clicks "Skip" and waits until the dialog is hidden

- [x] **Step 1: Write the failing tests.** Mock `@/components/tour/tour-player`.

`tour-provider.test.tsx`:

```ts
it("starts_on_the_dashboard_when_no_interview_is_open")
it("does_not_start_when_autoStart_is_false_or_the_path_is_not_the_dashboard")
it("does_not_start_with_an_open_interview_or_after_a_failed_list_request")
it("shows_nothing_and_saves_nothing_when_the_tour_code_fails_on_automatic_start")
it("saves_tourSeen_when_finished_or_skipped") // PUT body {"tourSeen":true}
it("saves_nothing_when_aborted_or_unmounted")
it("does_not_start_again_in_this_tab_after_any_end_even_if_the_save_fails")
it("start_from_the_menu_passes_unknown_when_the_list_request_fails")
```

`account-menu.test.tsx`:

```ts
it("lists_take_the_tour_between_whats_new_and_settings")
it("hides_take_the_tour_on_an_interview_page_only") // hidden on /interviews/abc, shown on /interviews/new and /interviews
it("closes_when_the_tour_starts")
it("stays_open_with_an_alert_when_the_tour_code_fails") // tourError
it("escape_during_the_load_closes_the_menu_and_aborts_the_start")
it("reopens_after_discard_and_then_starts_the_tour")
```

- [x] **Step 2: See them fail.** Run `rtk npx vitest run src/components/tour src/components/app-shell`. Expected: FAIL, `tour-provider` cannot be resolved.
- [x] **Step 3: Implement.**
  - The layout passes `autoStart={bootstrap?.tourSeen === false && bootstrap.onboarding?.complete === true}`.
  - The provider imports the player with `import("./tour-player")` and keeps the component in state. It must not import the player statically.
  - "Ended in this tab" is a module-level variable in `tour-provider.tsx`. A ref would reset when the layout mounts again without a page load, which breaks R28. Set the variable at each end, before the save. Call `vi.resetModules()` between tests.
  - The interview request uses `apiFetch("/api/v1/interviews")` and `openInterviewStatuses`. An automatic start waits for it. A start from the menu passes the promise to the player.
  - Before an automatic start shows the player, check that the path is still `/`.
  - While the tour code loads, the menu closes only for the reasons `escape-key`, `outside-press` and `trigger-press`. It ignores `focus-out`, because the closing dialog moves focus.
- [x] **Step 4: See them pass.** Run the same command, plus `"src/app/(app)/app-layout.test.tsx"`. Expected: PASS.
- [x] **Step 5: Update the e2e files.** `completeOnboardingViaApi` must always send `{ tourSeen: true }` to `PUT /api/v1/settings` as its last step. This includes the case where onboarding is already complete, which returns early today. The four specs that finish onboarding through the UI must call `skipTour` directly after they reach `http://localhost:3000/`.
- [x] **Step 6: Run the full e2e suite.** Run `rtk proxy pwsh scripts/e2e-up.ps1`, then `rtk npm run e2e` from `web/`. Expected: PASS.
- [x] **Step 7: Commit** `feat(tour): start, end and remember the tour (R9, R12, R13, R28-R32, R35, R52, R53, R57)`.

### Task 11: Tour end-to-end tests

**Covers:** R28 to R46 and R50, in a real browser

**Files:**
- Create: `web/e2e/product-tour.spec.ts`

**Interfaces:**
- Consumes: `enterOnboarding`, `completeOnboardingViaApi`, `signIn`, `skipTour`, `resetAppState`
- Produces: `completeOnboardingViaApi(page, profile?, options?: { tourSeen?: boolean })`; the default of `tourSeen` is `true`

- [x] **Step 1: Write the tests.** Give `completeOnboardingViaApi` the option above. Cover:
  - **Full tour, 1280×800:** a new user goes through nine stops. Assert the URL and the message of each stop. After the last stop, the avatar has focus. After a reload, no tour appears.
  - **Skip at stop 3:** the URL stays `/study`. After a reload of `/`, no tour appears.
  - **Reload at stop 2:** on the next visit to `/`, the tour starts again.
  - **Back at stop 2:** set up a user with `tourSeen: false`. Run `page.goto("/study")`, then click the Dashboard menu item. The tour starts by itself. Press Back at stop 2. The tour closes, and the URL is `/study` without a new document load. `/api/v1/bootstrap` returns `tourSeen: true`. Click the Dashboard menu item again. No tour appears.
  - **320×568:** at each stop, the bubble and the control bar are inside the viewport, and stop 2 lights the `h1`.
  - **Reduced motion:** with `page.emulateMedia({ reducedMotion: "reduce" })`, the full message is visible at once.
  - **Keyboard only:** Enter goes to stop 2, Tab moves to "Skip" and back, and Escape skips.
  - **Stop 8:** the focus stays on the continue button, not on the Gemini key input.
  - **Slow page:** delay the request for `/study` by 3 seconds with `page.route`. The bar shows "Loading…", and "Skip" works.
  - **Failed tour code:** sign in with `tourSeen: true` and wait for the Dashboard. Then abort each new request to `**/_next/static/**` with `page.route`. "Take the tour" shows the alert, and the menu stays open.
- [x] **Step 2: Run them.** Run `rtk npx playwright test product-tour` from `web/`. Expected: PASS. If a test finds a defect, fix it in the owning file and add a unit test there.
- [x] **Step 3: Check the look by hand.** Take screenshots of stops 1, 2, 4, 8 and 9 at 320, 768 and 1280 pixels, in both themes. Expected: no clipped text, no overlap with the bar, and a clear lit element.
- [x] **Step 4: Commit** `test(tour): cover the tour in a real browser (R28-R46, R50)`.

**Ruling:** the tour scrolls a lit element to the start of the view, not to its centre. At 320px the Dashboard and Gemini cards are taller than the screen, and centring hid their headings behind the sticky header. The cursor also stays above the control bar when the card continues below it.

### Task 12: Documents and release date

**Covers:** spec section "Documents"

**Files:**
- Modify: `docs/DESIGN_SYSTEM.md`, `docs/design-tokens.json`, `docs/API_SPEC.md`, `docs/DATABASE_SCHEMA.md`, `docs/DECISION_LOG.md`
- Modify: `web/src/lib/whats-new/updates.ts` (`publishedAt` of `2026-12-product-tour`)

**Interfaces:**
- Consumes: all earlier tasks
- Produces: none

- [x] **Step 1: Update the documents.**
  - `DESIGN_SYSTEM.md` and `design-tokens.json`: raise the version to 4.10.0, then run `rtk npm run tokens` from `web/`. Correct the text about the avatar and the sign-out control on line 81. Add the Account menu, What's New, the tour and the 600ms duration.
  - `API_SPEC.md`: add the two fields of `PUT /settings`, the three fields of `/bootstrap`, and `prompt=select_account` on `/auth/login`.
  - `DATABASE_SCHEMA.md`: raise the schema version to 2.9 and describe the two columns on line 44.
  - `DECISION_LOG.md`: add D-118 with the decisions of the spec, in the format of the existing rows.
- [x] **Step 2: Set `publishedAt`** to the current UTC time. It must not be in the future.
- [x] **Step 3: Run all checks.** From the repo root: `rtk dotnet build` and `rtk dotnet test`. From `web/`: `rtk npm run lint`, `rtk npx next typegen`, `rtk npx tsc --noEmit`, `rtk npm run test`, `rtk npm run build` and `rtk npm run e2e`. Expected: all pass.
- [x] **Step 4: Commit** `docs(tour): document the tour, What's New and Account menu`.

After deployment, one manual check remains: sign out in production, click "Continue with Google" and confirm that Google shows the account picker.
