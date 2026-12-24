# Design System — .NET AI Interview Coach

**Version:** 4.13.0 | **Status:** Approved for MVP implementation

**Visual direction:** Signal Studio / Stagecraft - a rehearsal-room console with an ink studio rail, lit stages, editorial type and bento surfaces | **Accent:** Signal Mint

## 1. Product feel

A focused rehearsal studio for serious interview preparation. The UI should feel alive, precise, and technically capable — a room you step into to practise, not a report you read. It is not a gamified quiz, social network, or generic chatbot.

The one signature motif is the **signal**: a waveform that breathes while the coach is listening, a lit orb behind the live question, and oversized numerals for anything scored. It gives the product a face without borrowing meaning — the motif is always decorative, and the same state is always stated in text.

## 2. Design principles

1. Studio, not dashboard: large type, one saturated accent, quiet chrome.
2. One primary action per logical area.
3. Calm, professional feedback; no exaggerated praise or shame.
4. Every score must be supported by evidence and an actionable next step.
5. Interview history is a first-class product feature.
6. Accessibility and responsive behavior are release requirements.
7. Keep the interface focused on a single user's workflow; do not design admin, team, or multi-tenant surfaces.

## 3. Source of truth

`design-tokens.json` is the source of truth for colors, typography, spacing, radius, layout, motion, and accessibility. Do not scatter arbitrary values in components. Use semantic tokens rather than raw palette values.

### Visual foundation
- Primary accent (Signal Mint): teal `#057C6E` in light, bright mint `#3DEBB0` in dark. It is exposed as `--color-primary`, and the decorative signal as `--signal` (light `mint-700`, dark `mint-400`) so the motif stays legible on either canvas.
- Waveform gradients: `--wave-from`/`--wave-to` - `mint-600 → cyan-600` in light, `mint-500 → cyan-300` in dark.
- Success is a forest green (`#276B2B` / `#5BE58C`), deliberately a full step away from the teal primary so a status pill never reads as a button.
- Palette: warm-green-tinted neutrals - paper `#F3F4EE` in light, near-black `#060B09` in dark, with surfaces `#FFFFFF` / `#0B1310` and raised surfaces `#101B17`.
- Light and dark themes; System is default. The persistent navigation rail and the "stage" panels stay ink-dark in both themes.
- Inter for UI; Bricolage Grotesque (free, SIL OFL, bundled by `next/font`) for headings, hero statements and metric numerals; Cascadia Code / Consolas for code.
- Gradient and glow are allowed only through the named surfaces: `.studio-rail`, `.studio-panel`, `.stage-panel`, `.studio-rule`, `.signal-text`, `.halo`, `.wave-bar`, `.brand-mark`, `.studio-hero-grid`, `.hero-aura`, `.studio-page-glow`, `.paper-dots`, and the `signal` tokens. Do not hand-roll new gradients in components.
- Primary buttons use the solid accent in light and the mint→cyan gradient with near-black text in dark. On a `.stage-panel` use the `stage` / `stageGhost` button variants so contrast stays intentional in both themes.
- Radius: controls/fields 12px, tiles/stage cards 16px, panels/cards 20px, dialogs/hero cards 24px, pills fully round. Components use the named `rounded-field`, `rounded-tile`, `rounded-panel`, `rounded-modal` utilities backed by the tokens; raw pixel radii are not used in TSX.
- Stage tokens live in `design-tokens.json` under `color.palette.stage` (ink gradient stops, card surfaces, stage danger/warning) and are mapped to `stage-*` Tailwind colours; components never hardcode the stage hex values.
- Solid accent fills are reserved for primary CTAs - one per screen. Status is text + dot + a 10% tint, never a solid fill.
- Career Profile identity uses dedicated non-semantic accents (`data-profile-accent`: mint, sky, indigo, lime) with light and dark values, plus a profile icon and short hook. Status colours stay reserved for success, warning, danger and info.
- The **stage** is the one lit room in the product: sign-in hero, dashboard welcome, the New Interview session pass and the latest-score card on Progress. The **studio rail** is the persistent ink navigation on desktop, tablet and in the mobile drawer.
- **Bento composition:** the dashboard is a bento of a stage hero, setup checklist, stat tiles and a two-column content area; New Interview is a single booking sheet with meaningful step numbers plus a session pass. Avoid stacks of identical icon-heading-text cards.
- **Editorial scale:** page titles use the display face at 30-48px with tight tracking; section titles stay 20-24px; UI labels and micro-labels never drop below 12px. Full-sentence instructions and explanations are at least 14px (`text-sm`); only labels, counts, pills, dates and metadata may stay at 12px (`text-xs`). Empty states are dotted studio canvases with one clear next action, not dashed boxes.

### Theme behavior
- Default follows operating-system theme.
- User can explicitly select Light, Dark, or System.
- Persist explicit selection; System follows OS changes.
- Validate contrast separately in both themes.

## 4. Information architecture

Primary navigation (thirteen destinations grouped in the ink studio rail and the mobile drawer):

- Unlabelled: **Dashboard** — quick start, learning track next step, recent interviews, current progress, recommendations; **Today's review** — the spaced-review queue at `/review` (its own item, current on `/review`).
- **Learn**: **Career Profiles** — explore the eight published Career Profiles, learning map, competencies, rubric dimensions and hands-on practice; **Study** — Guided Study workspace index and workspaces (mission, resources, lessons, retrieval quiz, learning records, reference, notes); **Glossary** — curated key-free plain-language glossary scoped to the learner's primary Career Profile with search, filters, related term/competency/Prep Bank links and inline term explainers.
- **Practice**: **Interview Drills** — key-free per-Career-Profile interview questions and Prep Bank, one tool at a time via `?view=drills|prep-bank`; **Coding Lab** — C# and Python challenges with real test execution, side-by-side editor from 1280px and optional AI coaching (for a learner whose selected Career Profiles are all interview-only it stays reachable but is de-emphasised, never removed; D-141); **New Interview** — configure and launch a session.
- **Track**: **Interview History** — chronological completed/interrupted sessions and reports; **Progress & Insights** — skill proficiency, trends, learning plan, learning activity and recommendations per Career Profile.
- **Job search**: **Job Descriptions** — create, edit, archive, reuse; **Resume** — upload, version, inspect extracted text.
- Unlabelled last: **Settings** — appearance, Developer Profile, Career Profiles, Gemini API key, AI budget, privacy/consent, data deletion, account export/deletion.

**Mandatory onboarding** sits outside the main shell and gates the app until complete: Profile basics → Career Profiles (with primary) → Gemini API key or limited mode → Privacy & AI consent. Signed-out entry is `/signin`; `/privacy` is public.

No user management, invitations, role management, team settings, or admin dashboard. Every account has an isolated single-user workspace, apart from the leaderboard fields of a visible member.

## 5. App shell

- Ink studio rail: 256px expanded / 64px collapsed, with a rounded pill active state and the `Signal` brand tile. Icon-only links (tablet rail, collapsed sidebar, collapsed brand) show a CSS tooltip on hover and `:focus-visible` built from `data-tooltip`, while keeping `aria-label` as the accessible name. In dark mode the rail is the same ink room as the canvas, separated by a hairline.
- Header: 64px, translucent, with the "Studio / page" breadcrumb on desktop and compact page title on mobile.
- Main content max width: 1280px with 16px mobile, 24px tablet and 40px desktop horizontal padding; interview workspace may use wider layout.
- Desktop (1024-1279px): persistent rail, single-column task and insight grids where two columns would crowd; two-column grids only from 1280px.
- Tablet (640-1023px): 64px icon rail, flexible one-column flows, bottom action bars for long forms. With thirteen grouped destinations the tablet rail and the collapsed and expanded sidebar nav scroll vertically (`min-h-0 flex-1 overflow-y-auto`; tablet links `shrink-0`), so `Settings` stays reachable at compact heights such as 768×650 and 1280×650 with the collapsed sidebar.
- Mobile (<640px): dismissible ink drawer, compact header, single-column flows, safe-area bottom action bars.
- Preserve page context and ensure the active task remains obvious.
- `/review` has its own `Today's review` nav item and marks it `aria-current="page"`; the Dashboard item matches `/` only. Page titles are `Today's review` (short `Review`), and the header aliases stay as below.
- The narrow header title uses short aliases that never truncate to a fragment at 320px: `/` renders `Home` (full title `Dashboard` stays on wider widths and the desktop breadcrumb), `/review` `Review`, `/career-profiles*` `Profiles`, `/study*` `Study`, `/interviews/new` `New`, `/job-descriptions/new` `New job`, `/interviews/{id}` `Interview`, `/interviews*` `History`, `/job-descriptions*` `Jobs`, `/drills*` `Drills`, `/practice/{id}` `Practice` (full title `Practice drill`), `/progress*` `Progress`, `/answers` `Answers`; `/coding` (`Coding Lab`), `/resumes` (`Resume`) and `/settings` (`Settings`) keep their full short titles. Below 400px the header uses tighter horizontal padding and gaps (`max-[400px]:px-3`, `max-[400px]:gap-1`) so every route's compact title fits its measured width with `scrollWidth <= clientWidth` and no page overflow; the menu, search, theme and Account menu controls stay 44px and the drawer is unchanged.
- Account menu: the initials avatar is a 44px button at every width from 320px. Its initials come from the Developer Profile display name (first and last word, or the first two letters of one word), else from the email. Its accessible name starts with the visible initials (WCAG 2.5.3), for example `AL, Account menu`. It opens a popover with, in order, the email address, `What's new`, `Take the tour`, `Settings` and `Sign out`. The header has no separate email text or sign-out button. `Take the tour` is hidden on `/interviews/{id}`, because an Interview has a clock. While the latest update is unread, the avatar and `What's new` show a dot and the name is `{initials}, Account menu, new updates`. The menu stays open while `Signing out…` runs. A failure shows directly below the control in a `role="alert"`. `Sign out` and `Take the tour` use the unsaved-changes dialog first when the page has edits.
- Global search command palette: a 44px ghost icon `Search` trigger sits in the header right cluster before the theme toggle at every width (visible at 320px) with `aria-label="Search"`, `title="Search (Ctrl/Cmd+K)"`, `aria-haspopup="dialog"` and `aria-keyshortcuts="Control+K Meta+K"`. Clicking it or pressing Ctrl/Cmd+K (when no other modal is open; ignored without `preventDefault()` when another `[aria-modal="true"]` dialog is present) opens the shared `Dialog` (`sm:max-w-xl`, `max-h-[calc(100dvh-2rem)]`, internal scrolling, close button with reserved right padding, title `Search`, sr-only description `Search Prep Bank questions, drills, coding challenges, competencies, study content and reports.`) and focuses the search input. Opening resets query/filters/results; Escape, overlay or Close closes and restores trigger focus; selecting a result closes/navigates without refocusing the trigger.
- Palette controls and states: search input (`type="search"`, combobox semantics, `aria-label="Search content"`, `maxLength={100}` intentional UTF-16 client cap stricter than the server's 100-code-point limit for astral text, placeholder `Search Prep Bank, drills, coding, study and reports`) with three labeled selects `Content type` (`All types` plus the ten type labels), `Career Profile` (`All profiles` plus layout-loaded profile options; failed/non-array fetch falls back to `All profiles`) and `Level` (`All levels`, `Junior`, `Mid-level`, `Senior`; Prep Bank only). Typing debounces 250ms; any change to trimmed non-empty query or filters immediately clears the listbox/active option and shows `Searching…`; blank query returns to idle with no request. Copy: idle `Search Prep Bank questions, drills, coding challenges, study content and reports.`; loading `role="status"` `Searching…`; error `role="alert"` `Couldn't search right now. Try again.` with outline `Retry` (`min-h-11`); activating `Retry` refocuses the search combobox as the retry starts so `ArrowDown`/`ArrowUp`/`Home`/`End`/`Enter` navigation continues after either success or another failure; empty `No matching content. Try a different search or filter.`; subset summary `Showing {items.length} of {totalCount} results. Refine your search to see more.` when `totalCount > items.length`.
- Palette results: listbox `Search results` groups items in fixed order `prep_question`, `drill`, `coding_challenge`, `competency`, `study_workspace`, `study_lesson`, `study_resource`, `study_learning_record`, `study_reference_doc`, `interview_report` with labels `Prep Bank questions`, `Interview Drills`, `Coding Lab challenges`, `Competencies`, `Study workspaces`, `Study lessons`, `Study resources`, `Learning records`, `Reference documents`, `Interview reports` and the group count. Each option is a real link with `role="option"`, `aria-selected`, `tabIndex={-1}`, `min-h-11`, wrapping title, snippet only when non-empty and different from the title, and metadata badges in order profile display name, competency display name (when different from the title), level label (`Junior`/`Mid-level`/`Senior`), difficulty (`Easy`/`Medium`/`Hard`) and language (`C#`/`Python`). Keyboard focus stays on the input: ArrowDown/ArrowUp wrap, Home/End jump, Enter selects and navigates; `aria-activedescendant` names only the active option and is omitted when none/no listbox; Tab stays trapped in the dialog. Styling uses existing semantic tokens (`bg-popover`, `border-border`, `rounded-modal`, text tokens, `primary-subtle`, focus-visible rings), no new colors/gradients/animation, and wraps cleanly down to 320px.
- Deep-link focus: Study workspace disclosures for Resources, Reference documents and Learning records are controlled and accept optional `resource`/`record`/`reference` query values (first array value, trimmed, blank ignored). A matching target opens its section and focuses/scrolls the item anchor (`study-resource-{id}`, `study-reference-{id}`, `study-record-{id}`, `tabIndex={-1}`, `scroll-mt-36`, focus-visible ring); prop changes re-sync focus without remounting or closing user-opened sections, and unknown/blank/stale ids are ignored. The report `#report-score` section is programmatically focusable (`tabIndex={-1}`, focus-visible ring) and focuses/scrolls on fresh load, `hashchange`, `popstate` and the palette's synchronous `app:search-navigate` event when the target pathname/hash match; ordinary non-hash loads do not steal focus and missing targets do nothing.

## 6. Core screens

### Sign-in and onboarding
- `/signin` keeps the Stagecraft layout (its first feature names the real breadth: `11 Career Profiles` across engineering, data, AI, cloud, security and engineering management roles; a unit test keeps the count equal to the folders in `content/career-profiles`): ink stage hero with product still-life on one side, `ThemeToggle`, and a focused Google sign-in card on the other. At phone widths the layout is a single column; content and the sign-in CTA must wrap and stay fully inside the viewport down to 320px (no clipped text or controls).
- `/onboarding` is the first act of the studio, not a generic admin form: it uses the `BrandLockup`, a compact dark stage panel/header with concise "what to expect" bullets (one per step, four in all, matching "Four short steps") and a decorative `SignalWave`, the paper setup card, `Button`/`LinkButton` (44px minimum), and `ThemeToggle`.
- Stepper: semantic ordered progress with "Step N of 4", `aria-current="step"`, decorative check icons (`aria-hidden`), 12px (`text-xs`) step number badges and 44px targets for any clickable completed steps.
- Profile basics: required fields explained visibly, `Button` disabled only with a nearby reason (or validated inline on submit), proper autocomplete/input modes. With no stored default target level, the level control pre-selects a level inferred from the typed role (junior, graduate, intern → Junior; mid → Mid-level; senior → Senior; staff, principal, architect → Architect); the learner can change it and a stored level is never overwritten (D-142).
- Career Profiles step: selectable tiles render each profile's icon, accent, name, short hook and a uniform 2-line-clamped description from `profilePresentation`; tile heights and row positions stay stable when tiles are selected (no expansion, grid holes or row jumps). Profiles matching the entered current role are labelled "Suggested for you" without excluding the rest. Primary selection lives in a separate `<fieldset>` with `<legend>Primary profile</legend>` below the grid, showing 44px radio rows only for selected profiles with the explanation "powers your dashboard quick start, Coding Lab default and Progress view; change later in Settings".
- Gemini API key step: one two-option choice — "Use my Gemini API key" (input, "Get a Gemini API key" external link, single primary "Add & verify key" action) or "Continue in limited mode" (one primary action, short reassurance that Study workspaces, Career Profiles, available Coding Lab challenges and key-free Interview Drills stay available). No duplicate checkbox + button. Owner accounts see the app-managed key state and tier disclosure.
- Checkbox accessible names are the short profile display name with hook/description/suggestion exposed as `aria-describedby`; each primary radio is named `Primary profile: <Profile name>` with its decorative "Selected" tag hidden from accessible names.
- Consent step: plain-language heading and scannable bold-lead summary bullets; the exact notice text stays available in an expandable "Show full notice text" details block; show a human-readable "Updated <date>" instead of a raw notice version id; the external link "Open the privacy page (new tab)" opens `/privacy` with an external-link icon. Consent copy uses plain "workspace owner may use the app-managed key" wording rather than internal "legacy owner" jargon.
- Edit mode (`/onboarding?mode=edit`) keeps a persistent "Back to Settings" path and honest step state, and is reachable from Settings → Developer Profile via "Re-run guided setup".

### Dashboard
- Stage hero: greeting H1 ("Welcome" for a new learner, "Welcome back" for a returning learner) and a plain date line below. The primary action is review-first. When a review is due and no interview is open, "Start today's review" goes to `/review` and "Start interview" is the secondary action; this also applies when AI works. Otherwise, AI-available learners see Start or Resume interview. With AI blocked, a returning learner gets a key-free primary: "Start today's review" when due, else "Practice an interview drill". The key or consent link is secondary. The hero omits "Progress & insights" when a due review takes the primary action.
- New learner (no interview, study workspace or learning plan item with evidence): the "Your first week" card comes after the hero and before What's New. Each step is a link. "Done" shows only for a study workspace, a drill rating or a completed interview. With AI blocked, the primary action is "Start your first drill" or "Continue your drills", and the interview step links to the unlock page with a key or consent note. The limited-mode notice, AI budget card, review card and Recent interviews card do not render. The AI consent callout stays.
- Returning learners without AI see one compact limited-mode row with one settings link. The learning track card honours the primary Career Profile and default level; a chip beside the profile H2 names the track.
- `Due for review` card: shows `{totalCount} due today`, non-zero source counts and up to 3 previews. From 1024px the previews use columns. `Open today's review` is an outline button in the card header when items exist. Empty copy includes the next review date when one exists. Loading shows `Loading today's review.`; a failed load shows `Couldn't load today's review. Try again.` and `Retry`.
- Leaderboard card: after the learning track (`Your next step`), the first-session callouts, the open interview and `Due for review`, and before the stat tiles, so learning comes first.
- What's New card: below the hero (below the first-week card for a new learner) while the latest update is unread. It shows the update title and body, `See all updates` and a 44px `Dismiss update` button.
- Other cards: open interview with Resume, stat tiles after a completed interview or report, Recent interviews, Focus next improvements, latest job description reuse and AI budget. From 1280px the AI budget card sits below Recent interviews. In limited mode the budget card is inactive.

### What's New
- `/whats-new` lists all updates, newest first, with date, title, body and an optional link. Opening the page marks the latest update as read. The page has no nav entry; the Account menu and the Dashboard card link to it.
- Updates live in `web/src/lib/whats-new/updates.ts`. Write one or two short sentences for the user. Never change the `id` of a published update.

### Product tour
- Nine stops over the real pages. It starts one time by itself on the Dashboard after onboarding, and again from `Take the tour`.
- Layers: the page is dimmed with `--tour-dim` except for the lit element (2px `stage-mint-strong` outline, 6px margin), a mint cursor, a `Coach` bubble on `popover`, and an ink control bar at the bottom. The layer is above all dialogs (`z-60`).
- Control bar: nine progress marks, one `stage` button (`Tap anywhere to continue`, `Tap anywhere to finish`, or `Loading…` while a page opens) and a `stageGhost` `Skip`. A click anywhere or Right Arrow continues; Escape skips. `Skip` and Escape return the learner to the page where the tour started (the Dashboard after onboarding) with a replace; browser Back or Forward ends the tour where the browser went, and the last stop's Escape finishes in place.
- Motion: the cursor moves in `--duration-tour` and the message types in at most 1.8 seconds. With reduced motion both appear at once.
- Below 768px the menu is hidden, so stops 2 to 7 light the page `h1`. The bubble always stays inside the viewport and above the bar.
- It is a modal dialog named `Product tour`. Focus stays on the continue button, and moves to the avatar at the end. A polite live region gives each full message one time, with `Step N of 9`.
- `Coach` is a label. The tour makes no AI call.

### Career Profiles
- Profile picker shows icon, name, hook and selected state. It honours the saved primary/default profile and pins it first. Each picker tile holds its `Add to my profiles` button inside the tile border, pinned to the tile's bottom edge (`mt-auto`), so actions line up across a row.
- Learning map has categories, table of contents, exclusive competency accordions, per-skill `Evidence details` disclosures, rubric dimensions, suggested learning order, hands-on practice and the interview-only Engineering Manager state. Each competency card has an `Open competency hub` link with accessible name `Open competency hub for {displayName}`.
- Closed competency summaries stay at most 72px high (`min-h-14`, card `gap-0 py-0`). A linked skill shows `Evidence details` only when `evidenceCount > 0`. The coding capability pill uses `w-fit` and matches its text width.
- Profile explorer action row: with AI available, `Start interview` is the solid primary and `Interview Drills` is outline. With AI blocked, `Interview Drills` is the solid primary and the key or consent link is outline (`Add Gemini API key` -> `/settings#gemini-key`, or `Review AI consent` -> `/settings#privacy`).

### Competency Learning Hub
- Route `/career-profiles/{profileKey}/competencies/{competencyKey}` has no navigation item. H1 is the competency name. The description names the profile, category and weight. `Back to Learning Map` returns to `/career-profiles?profile=`. H2 cards are `Target-level expectation`, `Your mastery`, `Your study workspaces`, `Practice and study`, `Curated study resources`, `Prep Bank questions`, `Interview Drills` and `Coding Lab practice`. Target-level expectation has an `All level expectations` disclosure. Your mastery shows state, score, evidence parts, last practiced and review date.
- Each list card renders only when its list has items: study workspaces, curated resources, Prep Bank questions, Interview Drills and Coding Lab practice. With no resources, the `#hub-resources` card and link do not render. Each Prep Bank question is a link to that question in the Prep Bank. It renders inline code and hides answers, rubric and source.
- `Practice and study`: with AI available, `Practice` is the solid primary and `Study` and `Review questions` are outline. Each of the three actions has one caption below it (`Practice`: `Starts a learning interview on this competency at your target level.`, or the blocked note), so the buttons and captions share a baseline. With AI blocked, `Review questions` (Prep Bank for this competency) is the solid primary. The key or consent link is outline and the blocked note sits under it. `Study` opens a prefilled workspace form; nothing is created until submit.
- `Start here` guided path: `Recall and practice` checks itself, disabled, with `Done from your practice history` when the hub has drill or Coding Lab evidence; `Prove it` does the same with interview evidence or a study workspace. Steps the learner checks are saved in this browser's local storage per account (a hashed email tag) and competency, with no schema change, and cleared by data or account deletion; without an account they stay on the page. The card copy says so and that the checklist is not mastery, Proficiency, Prep Bank progress or review evidence. A `10 min`/`20 min`/`30 min` selector shows 3, 4 or 5 steps. Each step has a checkbox label, a description and its links. From 1024px each step is one row: step left, links right, with the links top-aligned to the step's title row (both 44px high), never centred between the title and the description. Links go to the target anchor, Prep Bank question, glossary, interview drill, Coding Lab challenge, `Start learning interview` or the key/consent link when blocked, and `Open Study`.

### Study
- Index lists workspaces first with resume-first emphasis. The creation form stays collapsed unless prefilled and respects the default Career Profile. With a primary Career Profile and no workspaces, the empty state offers up to three starting topics from the first not-proficient learning plan items, else the highest-coverage-weight competencies. Each topic opens the existing workspace form prefilled, also on `/study`. Without a primary profile the current empty state stays. Copy separates key-free tools (mission, notes, resources, learning records, Interview Drills) from key-gated generation (lessons, retrieval quizzes, references).
- Workspace is two columns at XL: Mission, Lessons and Resources on the left; Reference, Learning records and Notes on the right, with a sticky section nav and counts. The `Workspace sections` nav stays one row; when its links overflow (for example at 390px) the row scrolls sideways with the scrollbar hidden, and the edge that hides more links fades out (a `mask-image` fade on the scroll row, right edge at the start, both edges mid-way, left edge at the end), so the row never clips with no cue. Scroll padding keeps a focused link clear of the fade. Mission renders first with an Edit toggle. Secondary sections use closed disclosures. On load only the first incomplete lesson is open; if all lessons are complete, all are closed. Marking a lesson complete keeps it open. A generated lesson opens, and a lesson link opens that lesson.
- Header: `Back to Study` sits above the workspace row. From 640px the row shows the linked profile, competency, `Open competency hub` link and `Rename workspace` button in one wrapping row. `Delete this workspace` is in a full-width Danger zone at the end of the page. Rename uses an inline `Workspace topic` form; save, cancel on Escape and restore focus to the trigger. Delete uses the shared dialog and returns to `/study`.
- With AI available, the Gemini key's billing-tier note (`AiTierNotice`, for example `Gemini key is on the free tier`) sits inside the lesson generator controls and under `Generate reference`, next to the actions that send content to Gemini, not at the top of the workspace. With AI blocked, the compact AI notice stays below the section nav.
- Lessons come before the generator controls. When at least one lesson is incomplete, `Generate next lesson` is outline; it is solid only when there are no lessons or all lessons are complete. With no lessons, the empty line says `No lessons yet. Add a resource, then generate your first lesson.` only when the workspace has no resources; otherwise `No lessons yet. Generate your first lesson from this resource.` or `…from these {n} resources.` The `Lesson outline` nav renders only for four or more lessons. Lesson prose uses H2 page, H3 lesson and H4 Markdown headings. Inline code stays at 12px or larger and renders backticks in student text as code.
- Lesson body: explain-back prompts come before the retrieval quiz; `Mark lesson complete` comes after the recall prompts and quiz. The primary source is named once when it is also the only citation; otherwise the card shows `Primary source` and the citations. The source card uses `text-sm` sentences.
- Quiz: the whole-quiz button is `Finish quiz`. A single-question quiz has no per-question `Check answer` button. Multi-question quizzes can check one answer, show feedback, retry missed questions and show attempt history. Prompts, options and explanations render backticks as inline code.
- Explain it back: each prompt has `Your explanation` textarea, then `Reveal key points` and `Save as learning record` in one wrapping row from 640px at natural width; revealed content follows. Revealed content mounts only while open. Save is disabled for blank, saving or unchanged answers. Titles strip backtick delimiters; prompts render inline code.
- Generator controls: `Lesson style` select and `Focus on a sub-topic (optional)` input share one visible disabled reason and send `{ style, focus }` only when set. In limited mode the compact AI notice never competes with a task primary.

### Glossary
- `/glossary` server-loads entries and best-effort progress. With no profile, search text, practice term or hash in the URL, it opens on the learner's primary Career Profile from `/api/v1/bootstrap`; if that call fails or the profile is unknown it shows all profiles. `All profiles` stays in the select, and a hash link reaches a term in any profile.
- Controls: `Search glossary`, `Career Profile` and `Competency` selects, and one `Clear filters` button only while a filter is active. Search is a synchronous case-insensitive literal substring over term, aliases and definition. Status reads `Showing {visible} of {total} terms.`. Search, filter and clear never change history. Keyboard and screen-reader labels, `min-h-11` targets and focus rings apply.
- Entries group by uppercase letter under sections with `h2#glossary-letter-{letter}`. When more than one letter is visible, a `Glossary letters` nav has `Jump to {letter}` links with `min-h-11 min-w-11`. Each article shows term, definition, optional example, `Progress: ...`, a `Save term`/`Saved` toggle and one closed `Related learning` disclosure with related terms, competencies and prep questions. Related prep question links render inline code. Links in related lists have 44px targets.
- Hash and related-term links focus the target. If the target is hidden by filters, the page resets the filters and replaces the URL with `/glossary#{id}`. If the target is visible, the query, filters and URL stay unchanged. Unknown ids do nothing. Load errors show `Couldn't load the glossary. Try again.` with `Retry`; progress errors show their alert and `Retry glossary progress`; loading is `role="status"`.
- `Practice terms` opens the `Glossary practice` panel and hides the filters and entry list. The session caps at 8 terms. It orders `needs-practice` by rating time first, then unrated, then `got-it`. Within the same rating band, specific terms come before topic areas; a topic area is an entry whose name equals one of its competencies, ignoring case. A `?practice=` term opens first and may add up to 7 visible terms.
- Practice panel: heading `Practice terms`, `Term {n} of {total}`, `Exit practice`, term heading and aliases. Before reveal, `Reveal definition` is the only primary button and the way forward; rating buttons do not render and `Next term` is never offered as a peer of `Reveal definition` (only a quiet skip may remain). After reveal, focus moves to the definition; definition and example show, a `Tick what you recalled` checklist offers `I explained what it means in my own words` (and `I gave an example of it in use` when the term has an example), ticking suggests a rating (all ticked suggests `Got it`, otherwise `Needs practice`) with a `Suggested` tag on that button, and `Needs practice`/`Got it` render. The checklist never saves a rating. `Save term`/`Saved` stays available. `Next term` (the last term: `Finish practice`) is outline until the term is revealed and rated, then solid. Pending controls disable and errors use scoped `role="alert"` text.
- Inline explainers: `MarkdownView` uses the layout glossary provider. Its trigger is a dotted-underline button. Hover or focus previews without moving focus. Click or Enter/Space pins the preview. The popover is a non-modal dialog with term, definition, optional example and `Open in glossary` link. Escape, outside click, scroll, resize or hash change closes it; closed definitions stay out of the DOM. Inline code is never matched.

### Coding Lab
- One toolbar has labelled selects for Career Profile, Challenge, Language and Difficulty. Each Challenge option shows its difficulty and practice status. All eleven profiles stay reachable; Engineering Manager is interview-only.
- From 1280px the problem is in the left column and the editor, `Run tests` and results are in the right column. Below 1280px the order is problem, editor, `Run tests`, results. At 1440x900 with the sidebar expanded, the editor top and whole `Run tests` button are visible without scrolling, including without a key.
- The first example is open. Remaining examples are in one closed `More examples (n)` disclosure with a chevron. `Input` and `Output` use monospace code blocks. Hints reveal one tier at a time (`Show hint 1`, `Show hint 2`, `Show hint 3`); collapsed hints are not rendered. Hints work without AI.
- Failed or non-passed results keep the result block and add a short guidance sentence. `Reference solution` opens freely after a passed attempt or an existing passed history row. Otherwise it unlocks only after a run of the learner's own code: a run whose code differs from the starter code (whitespace-normalized) shows `Reveal reference solution`, which opens an inline confirm that says opening it means the challenge can no longer earn Signal Points. If every run so far used the unchanged starter code, the panel says `Change the starter code and run the tests to unlock the reference solution.`; once every hint tier is revealed it also offers `I'm stuck, show the reference solution` (the same inline confirm), and before that it says `Still stuck? Work through the hints first.` With no run yet it asks for a changed-code run. A 403 `CODING_SOLUTION_LOCKED` response locks the panel for the page session. The solution shows complexity, explanation and a focusable monospace code region. Buttons stay outline so `Run tests` is the only solid primary in limited mode.
- In limited mode the compact AI notice sits below the challenge when the profile has a challenge. If the profile has no challenge, the notice stays above the empty state. The notice shows one settings link. If only consent is missing, labels ask for `Review AI consent` and link to `/settings#privacy`; the interview link and feedback reason ask for consent, not a key. With no challenge, `Open Interview Drills` is solid and the key or consent link is outline. With AI available, `Practice in an interview` is solid and `Open Interview Drills` is outline.
- Editor keyboard help: the code editor carries the visible note `To leave the editor, press Ctrl+M (Mac: Ctrl+Shift+M), then Tab.`, also linked to the editor by `aria-describedby`, because Tab indents inside Monaco. A `Skip to Run tests` link sits before the editor; it is sr-only until focused, then shows as a 44px text link and moves focus to `Run tests` (or its row while the button is disabled).
- With AI available, the billing-tier note sits under `Get feedback` with the feedback description, next to the action that sends code to Gemini.
- Editor themes use Signal Studio tokens (`studio-light`/`studio-dark`) with accessible colors. The Monaco loader is self-hosted under `/monaco/vs`. Code diff uses visible `+`/`-` markers, sr-only labels, colour as a secondary cue and one focusable code-comparison region.

### Interview Drills
- `/drills` (optional `?view=drills|prep-bank`, `?profile=`, `?drill=`, `competency`, `question`) is key-free for every profile. One tool renders at a time, chosen by a `Practice type` nav with `Practice drills` and `Prep Bank` links. The links set `?view=drills` or `?view=prep-bank` and keep the selected Career Profile. The Career Profile picker is one labelled select.
- Without a `view`, a URL with `competency` or `question` opens Prep Bank; other URLs open Practice drills. An unknown `view` counts as no `view`. Unsaved text in both tools survives a view switch. A `?drill=` value focuses its drill or falls back to the first.
- Below `xl` the drill list, Prep Bank filters and Prep Bank question list are closed `details` disclosures with chevron summaries above the question. On a 390x844 phone the prompt or selected question starts within the first screen without horizontal overflow. Choosing a question closes the list and focuses the question heading.
- Practice drills: prompt, answer draft, `Reveal key points`, revealed key points, model answer outline, follow-up and rating, then the AI answer coach. Revealing moves focus to the Key points heading. The draft hint says where the draft lives: signed in, `Your draft stays in this browser tab until you request AI feedback or sign out. Requesting feedback saves your answer with the feedback.` (session storage keyed by a hashed account tag, profile and drill); without an account, `Your draft stays on this page until you request AI feedback. …`. The revealed key points become a `Tick each point your answer covered` checklist (`KeyPointsChecklist`); ticking suggests a rating (three levels: under half the lowest, all the highest, otherwise the middle) with a polite status `You covered {n} of {total}. Suggested rating: {label}. Choose a rating to save it.` and a `Suggested` tag on that rating button. The checklist never saves a rating. On the wide layout an sr-only `Skip to current drill` link before the drill list becomes visible on focus and moves focus to the current drill title. Rating saves per user from the server; reset confirms inline and waits for the server. The drill list and reset controls use 44px targets.
- Rating vocabulary (canonical): Interview Drills use `Needs practice` / `Solid` / `Strong`; Prep Bank questions, glossary terms and quiz-style recall use `Needs practice` / `Got it`. A pill, badge or saved-rating line for a rated item uses the same words as the button that set it. Stored values and API contracts are unchanged; the web client maps them to these labels.
- Code samples in model answers: Prep Bank and drill model answers keep paired C# and Python examples in content (D-097). When the learner's Career Profile has a code-sample language (C# for .NET Backend and Full-Stack, Python for the Python-track profiles), each adjacent C#/Python pair shows that language's sample open and the other in a closed `Python version` / `C# version` disclosure. With no profile language (for example Engineering Manager) both samples stay open.
- Prep Bank: the question text never shows raw backticks. The full question, list items and mobile list summary render inline code; plain-text labels strip the delimiters. Search and hub links reach the exact question. `Showing n of total questions` stays `text-sm`.
- Prep Bank list rows show a practice status pill only after the learner rates that question, with the same words as the rating button that set it (`Needs practice` or `Got it`). Unrated rows show no status. The selected question header shows that status (`Not practiced` before a rating) when progress is ready, and `Saved` when saved. Filters (Level, Competency, Status, `Saved only`) appear when ready.
- Prep Bank default level: with no level chosen in this tab and no deep link, the Level filter starts at the learner's default target level from the Developer Profile when that level has questions, and the summary says `…, starting at your target level: {Level}.` with a link-style `Show all levels`. A level the learner picks is remembered for this tab per account (session storage). Without a default level, or when that level has no questions, it opens on all levels.
- Prep Bank active practice has `Write your answer first (optional)`, `Save draft`, `Save question`/`Saved`, then `Reveal model answer` (focus moves to Model answer), `Rubric signal` (its sentences also form an `I covered this` checklist that suggests `Needs practice` or `Got it`; only all points ticked suggests `Got it`, and nothing saves until the learner rates), a compact explainer, `Source`, rating buttons (`Needs practice`/`Got it`, `Clear rating`), and the AI answer coach. Saves never reset the reveal; filter changes reset selection and reveal. Announcements use the sr-only `Prep Bank practice updates` status region; errors use scoped alerts.

### Limited mode and Gemini API key access
- AI features require the user's own verified, encrypted Gemini API key (the workspace owner may use the app-managed key). Users without a usable key or current AI consent are in limited mode: Career Profiles, Study workspaces with existing content (plus manual resources/notes/records), Coding Lab test execution, Interview Drills, Job Descriptions and Resume remain usable.
- Wherever AI is unavailable, show a canvas-token notice at the point of action (never a canvas-token notice inside a `.stage-panel`). The default limited-mode notice is one compact row (`compact`) with a short message and one link, always shown even where a caller hides actions: both key and consent missing -> `Add Gemini API key` to `/settings#gemini-key`; only consent missing -> `Review AI consent` to `/settings#privacy`. Settings, onboarding, New Interview, and the interview and voice rooms keep the full notice with its 44px action(s) and external "Get a Gemini API key" help link. Where a task primary still works (Coding Lab, Study workspace) the compact notice never outranks it. Full-notice copy stays accurate about what stays available: key-free Study tools, Career Profiles, available Coding Lab challenges and Interview Drills (never "everything else still works"). Disabled generation/feedback/submit buttons reference their visible explanation via `aria-describedby`.
- `/settings#gemini-key` places keyboard focus on the key input (or the key card) and the key card avoids repeating an inline "Add API key" link beside the input and button.
- Tier disclosure (free/paid/unknown) is shown in Settings and onboarding key entry; on other AI surfaces it is a compact expandable note rather than a repeated full-width banner.
- "Get a Gemini API key" links to Google AI Studio with `target="_blank"` and `rel="noreferrer noopener"`.
- Grounded explainers in limited mode render the compact notice with its single key/consent settings link and keep all three mode buttons disabled while lesson and reference content remains fully readable and unchanged; no explainer request is made until AI is available and the learner explicitly clicks a mode.

### New Interview
- Career profile selector, showing all active published Career Profiles with a profile-specific hint and competency coverage preview. Profile tiles keep one height: each tile shows icon, name and hook, carries its description for screen readers only, and the selected profile's description shows once below the grid (`aria-hidden`, since the tile already names it).
- Target role/title and JD selector/editor.
- Display a short profile-specific competency coverage preview after profile/JD selection.
- Optional resume version selector.
- Text / Voice mode.
- Target level: Junior, Mid-level, Senior, Architect, or AI-assessed.
- Duration presets: 15, 30, 45, 60, 90, 120 minutes.
- Interview Mode / Learning Mode.
- Show estimated AI budget reservation before start.
- Review concise interview coverage summary; do not expose hidden rubrics or answer keys.
- The submit action is "Review session plan" (desktop and mobile) because it creates a ready session for review on `/interviews/{id}` before the final "Start interview" action.
- Limited/consent-blocked users see a focused unlock gate card (no fillable blocked form) with a single solid key/consent CTA, outline Study/Interview Drills/Coding Lab or Career Profile routes, and no dead-end controls. In limited mode alone the gate says limited mode once: the badge names it, one description sentence explains it, and only the `Add Gemini API key` button and `Get a Gemini API key` link follow, with no second limited-mode notice.

### Interview workspace
- Keep active question, answer area, timer, and controls visually distinct.
- Show one active question at a time.
- Adaptive interviews should not imply a fixed question count.
- Text mode: answer composer, submit, draft preservation.
- Text Learning Mode active unanswered Turn only: a `Learning hints` panel between the current-question card and answer form (plain non-heading label, empty-state copy `You can ask for up to 3 hints per question. Scores stay hidden until the report.`, ordered stored hints with tier labels `Nudge`/`Concept reminder`/`Worked example`, plain `whitespace-pre-wrap break-words` text, `{n} of 3 hints used`). The outline `min-h-11` trigger relabels 0 → `Give me a hint`, 1 → `Explain the concept`, 2 → `Show a worked example`; after three it is removed and the status `All 3 hints used for this question.` receives focus. In-flight busy shows `Getting a hint…`/`Explaining the concept…`/`Preparing an example…` with `aria-busy` and `role="status"`, disables the answer form and other room actions, and preserves the draft; errors render in `role="alert"` with `Retry` reusing the same generated `hintId`; consent accept retries the same `hintId` and cancel leaves state/draft unchanged; AI-blocked disables the trigger with visible `Add a Gemini API key or review AI consent to get hints.` linked by `aria-describedby` while the top `AiUnavailableNotice` owns the CTA. No scores, rubric or evaluation data appear in the panel. Previous-question and ended transcript lists show a `Hinted answer` marker with the stored `HintExchange` for hinted Turns. The panel is hidden for Interview Mode, every voice room, ready/paused/interrupted/expired/ended/abandoned states and answered Turns.
- Voice mode: microphone permission, visible live state, mute/pause/end, live transcript, AI speaking state, reconnect state.
- Show 90-minute warning and 120-minute maximum.
- Interview Mode must not display scores or evaluation coaching.
- Voice must never be the only path; allow text fallback.
- Player card actions (not on your own card): each profile section has `Send kudos`/`Take back kudos` and, when a challenge can be sent, a labelled `select` with `Challenge`; the card foot has `Follow`/`Unfollow`, `Block` and `Report name`, all outline buttons. `Block` shows its consequence and a destructive `Block member` before it acts.
- Leaderboard `Challenges` list: a card above the board tabs, shown only when a challenge is open; each row has the sentence, the profile, `Open in Coding Lab` and `Decline`, or the reason it cannot count with `Decline` only.
- Monaco Editor appears only when a coding exercise is active; use C#/Python syntax highlighting. Editor themes are defined from Signal Studio tokens (`studio-light`/`studio-dark`): light background `#FFFFFF`, dark background `#0B1310`, accessible comments (`#5C6E68` light 5.40:1; `#8FA59E` dark 7.21:1) and AA syntax colors. The loader stays self-hosted under `/monaco/vs` for the self-only CSP.

### Interview results
- Report order: score, strengths and priority improvements, per-question review, dimensions (with language and delivery inside the same card), recommended practice, study prompt, transcript. The `Report sections` navigation follows this order: Score, Improvements, Per-question, Dimensions, Study prompt, Transcript. Language & delivery has no entry of its own; its `#report-language` anchor still works. Each section stays visible in print.
- Score card: `ScoreRing` overall score, band pill, comparability caveat and change from the previous score as displayed. When any assessed dimension score exists, `Work on your weakest answer` is the solid primary. It opens and focuses the question with the lowest mean assessed score; ties pick the earlier question. `Start another interview` is outline. Without an assessed score, `Start another interview` is primary and `See evidence` is outline. `See evidence` does not render beside `Work on your weakest answer`. The card keeps the `Print report` button.
- Per-question review opens the weakest question first, or the first question when none is scored. Each question is a disclosure. The row header shows `Question n`, `Judged at level`, an optional `Hinted` marker and dimension scores. Inside are hints used, your answer, `What worked`, `What to improve`, `Stronger answer`, the answer diff and the full-width `Dimension scores` list. `Study this gap` and `Re-answer this question` follow. Question prompts and review items render inline code.
- `Explain this` is a text disclosure button with a chevron, not an outline button. There is one per section: priority improvements, each question, and dimensions (technical and language dimensions share it). With several items it opens a `What to explain` select above the shared grounded explainer; each option names its item by its first words (backticks dropped, cut at a word boundary to at most 60 characters with `…`), or the dimension name, or `Stronger answer`, and a new choice starts a fresh explainer; with one item it names that item (`Explain this (priority improvement 1)`) and opens the explainer directly. When AI is unavailable, the explainer shows the compact notice and disabled mode buttons.
- Rubric band guidance: in the Dimensions card the weakest assessed dimension (the two weakest from three assessed dimensions) shows its guidance open under a `Rubric band guidance` label; every other scored technical and language dimension in that card has a closed `Rubric band guidance` disclosure with a chevron. In per-question review, only the question's weakest dimension that has rubric guidance (the first on a tie) shows its closed `Rubric band guidance` disclosure; when two or more dimensions have guidance, one `Show guidance for all dimensions` text button with a chevron (`aria-expanded`, `aria-controls` the question's `Dimension scores` list, print-hidden) reveals the others and reads `Hide guidance for other dimensions` while open. Opening shows `Band {band}: {description}` and `To reach band {band}: {description}` under `Rubric guidance for {dimension}` in `text-sm`. It hides on missing rubrics, unassessed dimensions or version mismatch.
- Dimensions card: technical dimensions with score, target gap, weight, bar with the target tick, evidence and evidence link, then `Technical subtotal`. When language dimensions exist, an H3 `Language & delivery` part (`section#report-language`) follows in the same card with the line `Scored separately from technical depth, so language never reads as an engineering verdict.`, one row per dimension (score, weight, bar without a target tick or target gap, evidence, `View questions`, closed rubric guidance) and `Language subtotal`. The card's single `Explain this` comes last.
- Answer diff: when both answers have substance, `What the stronger answer adds` follows `Stronger answer`. `Added points` stays visible. The full comparison is a closed `Full comparison` disclosure with labels `Added`, `Only in your answer`, `Changed`, `Your answer:` and `Stronger answer:`. It never says `Removed`, never uses a danger tint and never uses strikethrough. If the added points equal the whole stronger answer, the diff does not render.
- Study prompt: closed `Show study prompt` disclosure with a `Study prompt preview` monospace region. `Copy prompt` and `Download .md` are outline buttons. If copy fails, the disclosure opens and an alert tells the learner to select the prompt manually. The section is print-hidden. `Recommended practice` sits before it.
- Footer: `Comparable interviews` list, `Back to the top of the report` and `All interviews`. Print-hidden controls stay hidden in print.

### Practice Drills
- The page title is `Practice drill` (short header title `Practice`). The question card is labelled `Interview question` (uppercase micro-label) above the source question, which renders inline code.
- Ready drills from an interview show a closed `Your first answer and what to improve` disclosure above the answer form when the source turn has something to show. Opening it shows `First answer`, `What to improve` (the first evaluation's weaknesses) and `Rubric focus` (the weakest assessed first-answer dimensions with `first score n.n` and the next band's `To reach band …` guidance). The improved (stronger) answer stays withheld until the new answer is evaluated. With AI available the billing-tier note sits under the answer form, next to the submit and retry actions.
- Before-and-after comparison rows explain each assessed new dimension with the same rubric-band guidance beneath its new score, and standalone evaluated drills show it beneath each assessed row in the `Dimension scores` list; unassessed or original-only dimensions show none. The page best-effort loads the rubric for the drill's exact profile version; scores, deltas, answers and evaluation text stay unchanged when rubric data is missing or fails.
- Evaluated drills show the same shared plain-text answer diff: the before-and-after view compares the original answer with the new answer under `What the new answer adds` after the two-answer grid, while the standalone evaluated view compares the submitted answer with the stronger answer under the default `What the stronger answer adds` immediately after the existing `Stronger answer` block as a sibling. Both use the same visible `Added points` and closed `Full comparison` disclosure with labels `Added`, `Changed`, `Your answer`/`Stronger answer` (practice drill labels `First answer`, `New answer`, `Only in your first answer` for learner-vs-learner), no "Removed", no danger tint and no strikethrough, muted tints, print visibility and up to 4 clipped points, gated by substance on the compared texts so missing, blank, punctuation-only, identical or over-limit answers show no diff while answers, scores, evidence, buttons and navigation remain unchanged.

### Interview history
- Chronological list; no chart-heavy timeline.
- Show date, target role/JD, target level, mode, duration, score, and status.
- Allow opening complete saved transcript and feedback.
- Interrupted sessions show resume availability and expiry.

### Job descriptions and resume
- Reusable records and immutable versions.
- Show extracted text and allow corrections.
- Resume upload uses the intent, presigned PUT and complete flow: Production targets the R2 bucket with short-lived presigned URLs, while Testing substitutes same-origin `/api/v1/test-storage/incoming/<uuid>` URLs backed by in-memory test storage with production behavior unchanged.
- Keep original files private.
- Clearly show which version was used by each interview.
- Detail pages render the saved name as a real visible H1 (`Job description: {title}` / `Resume: {name}` in the accessible name through an `sr-only` prefix span; one H1 per page, wrapping long titles with `break-words`), plus a 44px outline `Edit title` button with an `aria-hidden` pencil icon. `Edit title` switches the H1 to the labelled `Name` textarea (`maxLength={200}`, `rows={1}`, `aria-describedby="inline-name-help"`, helper `Edit the title here; it saves when you leave the field.`), auto-focuses it, saves trimmed changes on blur or Enter via the existing PUT, cancels on Escape and returns focus to `Edit title` without saving, returns to display mode after a successful or unchanged save, shows save errors in a focusable `role="alert"` (`tabIndex={-1}` with a 2px `focus:ring-2` ring for both pointer-blur and keyboard-origin failures) while keeping edit mode, disables the field while saving, and syncs server-filled name changes into display and the next edit draft without clobbering active typing. Empty titles render the visible fallback `Untitled job` (JD) / `Untitled resume` (Resume) as H1 and textarea placeholder so the placeholder fits the field at 320px without clipping.

### Progress & Insights
- The Career Profile selector shows one profile at a time. Skill catalogue and proficiency labels cover that profile only. Scores and proficiency levels from different profiles do not mix. Confidence and evidence are separate from the proficiency label.
- Order: Career Profile chips, Learning plan, the profile heading, latest comparable score with the gap to its target level (`Senior target 7.5 · 0.5 below target`), dimension breakdown, recurring gaps and recent reports, learning recommendations, skill catalogue, then Learning activity and Signal Points. The chips show the learner's selected Career Profiles (plus the default and the viewed profile); the rest sit in a closed `Other profiles (n)` disclosure. The Learning plan description says that mastery is a 0–100 practice-evidence score and interview scores are out of 10.
- Learning plan comes before Learning activity. Each learning plan item shows the next best action for the first item, mastery, evidence, last practiced date and review date. The metadata line uses one `text-sm` size and wraps as one line. With AI available, actions are `Practice` (solid for the first item, outline after), `Open competency hub` and `Mark complete`. With AI blocked, `Practice questions` is the first action and opens the Prep Bank for that competency; the first item is solid and later items are outline. Items do not repeat the key or consent link and do not offer both `Study` and `Study this gap`.
- Learning recommendations show `Study this gap` links only for current published competencies. The page loads current competencies best-effort and omits links when the fetch fails without failing the page. Free-text recurring gaps keep an inline `See evidence` link.
- Dimension breakdown rows show the rubric-band disclosure under each score bar only when the exact versioned rubric matches the latest comparable report. When the guidance is closed, it shares one row with `See evidence`. When it opens, it takes the full row. A version mismatch, missing data or a failed fetch hides guidance only.
- A recurring gap keeps `See evidence` inside the sentence with a space, so no blank line appears before it. The link uses `tap-link` without `min-h-11`; the tap area still stays at least 44px high.
- Learning activity shows only counts above zero in fixed order. It never shows `Asia/Manila`. Empty weeks show the positive empty copy; the timeline still renders. Timeline rows of the same kind on the same Manila day collapse into one row (`Rated 4 glossary terms`) that links to the newest event. The timeline links are 44px targets. Data loads best-effort; a failure shows an inline alert without hiding the rest of the page.
- Progress headers have an outline `My Answers` link to `/answers` in every branch. The app shell keeps My Answers out of the navigation. The score change uses the two displayed scores to one decimal.
- Do not imply that a score predicts hiring outcomes.

### My Answers
- `/answers` is a server page that best-effort loads `GET /api/v1/answer-library` (`UnauthorizedError` redirects to `/signin?returnUrl=...`, `NotReadyError` renders `ConnectingShell`, API errors or invalid payloads pass the load-failed state; no other endpoint is loaded). It renders `PageHeader` title `My Answers` and description `Revisit your saved answers, practice drills, interview answers, coding attempts and AI feedback in one read-only place.` over `AnswerLibraryBrowser`.
- Progress header `My Answers` outline link to `/answers` appears in every Progress branch; the app-shell navigation keeps `My Answers` out of the nav with only `pageTitle` `My Answers` and `pageShortTitle` `Answers` for `/answers` (no current nav item on that route).
- State flow: loading `role="status"` `Loading your answers.`; error `role="alert"` `Couldn't load your answers. Try again.` with `Retry` `Button` (`min-h-11`); `Retry` calls `loadAnswerLibrary` with request-id and mounted guards ignoring stale/unmounted responses. No auto-fetch, polling, storage, cookie/URL writes or AI calls occur on render or filtering. A ready library with zero entries renders `EmptyState` (icon `BookMarked`) title `No answers yet` and description `Save a Prep Bank draft, answer an interview question, run a practice drill or try a Coding Lab challenge; your answers and attempts will show up here.` with no filters or status.
- Ready controls: source button group `role="group" aria-label="Answer sources"` with six `type="button"` `min-h-11` buttons (`aria-pressed`) labelled from counts `All ({total})`, `Prep Bank ({prepBank})`, `Practice Drills ({practiceDrill})`, `Interviews ({interview})`, `Coding Lab ({codingAttempt})`, `AI feedback ({answerCoach})`. Labeled filter controls: `Search answers` (`id="answer-library-search"`, `type="search"`, `maxLength=100`, placeholder `Search answers`), `Competency` (`id="answer-library-competency"`, default `All competencies` value `all`, options `${competencyDisplayName} - ${profileDisplayName}` at value `${profileKey}:${competencyKey}`), `Sort` (`id="answer-library-sort"`, `Recently updated first` value `recent` default and `Oldest first` value `oldest`). `Clear filters` (`min-h-11`, outline) renders only when the trimmed query, competency, source or sort differs from defaults and resets all four. Filtering is client-side literal case-insensitive substring matching across titles/questions, answers/drafts, before/stronger previews and profile/competency display names with competency filtering excluding coding entries; the search field spans two grid columns from `sm` and its shortened placeholder fits at 320px without clipping; sorting is by timestamp (recent descending or oldest ascending) with entry-key ordinal tie-break.
- Status and notes: `role="status"` `Showing {visible} of {entries} answers.`. When any per-source count exceeds 20, show the muted note `Only the latest 20 items per source are shown here.`. A filtered empty result renders `EmptyState` (icon `Search`) title `No answers match these filters.` and description `Try a different search, source or competency.` while keeping the status and cap note visible.
- Cards: `<ul aria-label="My answers">` of `<li><Card>` rows; the meta line joins non-empty parts with ` · `: kind label (`Prep Bank`, `Practice drill`, `Interview answer`, `Coding Lab attempt`, `AI feedback (Prep Bank)`, `AI feedback (Interview Drill)`), profile display name, competency display name when present, and date label `Updated {formatManilaDate(updatedAt)}` (Prep Bank/Practice Drill), `Answered {formatManilaDate(answeredAt)}` (Interview), `Attempted {formatManilaDate(createdAt)}` (Coding Lab) or `Evaluated {formatManilaDate(evaluatedAt)}` (AI feedback). Titles are plain text paragraphs (never headings), previews are plain React text with `break-words`/`min-w-0` (no Markdown, HTML or `dangerouslySetInnerHTML`). Server clipping keeps question/challenge titles within 120 Unicode scalar values and previews within 240 by cutting at a word boundary when possible, trimming trailing whitespace and appending `…`; a single over-length word hard-cuts before `…` and surrogate pairs never split.
- Card bodies and actions: Prep Bank shows `Your draft: {answerDraft}` when non-empty, `Rating: {Needs practice|Got it}` only when rated, `Saved` when saved, and `Open question`; Practice Drill shows `Status: {Answered|Evaluated}`, `Your answer:`, `Before:` and `Stronger answer:` only when present, `Open drill`, and `Open report`/`Open Prep Brief` when a source link exists; Interview shows `Your answer:` and `Open report` when ended else `Open interview`; Coding Lab shows `codingStatusSummary(...)` and `Open in Coding Lab` (never code); AI feedback shows `Your answer:`, `Stronger answer:` when non-empty and `Open AI feedback`. Every action is a `LinkButton` `variant="outline"` `size="sm"` with `min-h-11 w-full justify-center sm:w-auto` in a `flex-wrap` row and an `aria-label` that starts with the visible text and adds the card title (WCAG 2.5.3): `Open question: {title}`, `Open drill: {title}`, `Open report: {title}`, `Open Prep Brief: {title}`, `Open interview: {title}`, `Open in Coding Lab: {title}`, `Open AI feedback: {title}`.
- Accessibility and responsive behavior: keyboard/screen-reader accessible labels, groups, `aria-pressed`, `role="status"`/`role="alert"` states, 44px targets, plain text output only, controls and card actions stack/wrap without horizontal overflow at 320px; no storage, AI calls or writes occur from the library UI.

### Review
- `/review` renders `Today's review`. The server loads `/api/v1/review`, developer-profile level and bootstrap access; auth redirects and not-ready shows the connecting shell. Other failures fall back per section.
- Session header: `Item {n} of {N}` (then `All {N} items done`), `· about {m} min left` only when every remaining item has in-place recall (rough minutes: drill and Prep Bank 3, Explain It Back 2, quiz and glossary 1), `{totalCount} due today` or `{totalCount} due today · showing {N}`, a decorative `ScoreBar` of done items and the fixed-order non-zero source breakdown. With AI blocked, a key or consent link appears once near the summary; items do not repeat it. Item titles and descriptions render inline code; Prep Bank titles clamp to two lines (`line-clamp-2`, full text stays in the DOM and the recall prompt shows it whole).
- Actions, in order: `Practice question`/`Hide practice` (when the item has in-place recall), the item's links, then `Skip for today` (outline). Learning plan items show `Practice` (AI available) or `Practice questions` (AI blocked; opens the Prep Bank for the competency) then `Study`, and end with `Mark reviewed` instead of `Skip for today`. Quiz and explain-back items show `Open lesson`; drills `Open drill`; Prep Bank `Open question`; glossary `Practice term`; Coding Lab `Open challenge`; practice drills show `Open practice drill`, plus `Open report` or `Open prep brief` when a source exists. The current item (the first not done) has a primary-tinted border and its first action is the only solid button; all other buttons are outline.
- Session flow (no refetch per item): `Skip for today` posts `{ source, itemKey, outcome: "skip" }`, marks the item `Skipped` (neutral pill, `Skipped for today. Back on {date}.`, actions and recall hidden) and moves focus to the next item still to do. `Mark reviewed` posts `{ source, itemKey }`, marks it `Done` with `Marked reviewed. Next review on {date}.` and moves focus the same way. An in-place recall result marks the item `Done` (success pill) and keeps focus where it is. While a skip or mark saves, those buttons are `aria-disabled` (still focusable) and read `Saving…`; a failure focuses a `role="alert"` message. When every shown item is done, `Review session done` (H2, focused after a skip or mark) says how many more are due with `Load next items` (refetches and focuses the first item), or `Nothing else is due today. Rated items come back on their next review date.` with `Open Interview Drills`. Loading uses `Loading today's review…`; failure uses `Couldn't load today's review. Try again.` with `Retry`.
- In-place recall (quiz, Prep Bank, Interview Drill, glossary, Explain It Back) always runs prompt → optional `Your answer (optional)` field → reveal → answer content → `How well did you recall it?` ratings. Rating buttons and any saved rating appear only after reveal; reveal moves focus to the revealed heading (`Key points`, `Model answer` or `Definition`). Drill: `Reveal key points`, then `Reveal model outline` with follow-up, ratings `Needs practice`/`Solid`/`Strong`. Prep Bank: the answer field holds the saved Prep Bank draft and a changed draft is saved on `Reveal model answer`; reveals `Model answer`, `Rubric signal` and `Source`, then `Needs practice`/`Got it` and `Save question`. Glossary: `What does {term} mean?`, `Reveal definition`, definition and example, `Needs practice`/`Got it`. Explain It Back: `Reveal key points` shows key points and the model answer, then `Needs practice`/`Got it` (recorded as recalled or missed). Drill, glossary and Explain It Back answers aren't saved. Quiz: choose, `Check answer`, `Correct`/`Incorrect` with explanation; the first check of a visit is recorded and `Try again` is practice only. A rating posts `{ source, itemKey, rating }` (or `outcome`) once per visit and shows `Saved rating: {label}. Next review on {date}.`; the rating buttons then stay `aria-disabled` with the chosen one pressed and focused. Prompts, options and explanations render inline code.
- Spaced review (D-136): rated and recalled items return after 1, 3, 7, 16 then 35 days (00:00 Manila); a miss returns the next day; a skip returns the next day without changing the step.
- Action rows wrap at 320px; from 640px each button uses its natural width. A learner with no review history sees `Start your review queue` with `Rate a drill, Prep Bank question or term to start your review queue. Items come back here on a spaced schedule.` and a solid `Open Interview Drills`. Otherwise the empty state shows `Nothing due today` with its next-review date when present, `Open Interview Drills` and `Study next topic`. The empty heading receives focus after a reload. Headings stay H1 to H2 to H3. Controls have 44px targets and wrap to one column at 320px.

### Settings
- Anchored section cards with a sticky section nav on desktop and a "Jump to section" select on mobile; the grid uses `minmax(0,1fr)` and `min-w-0` so it never overflows at 320px.
- Appearance (Light / Dark / System).
- Developer Profile and interview preferences.
- Career Profiles selection: add/remove, make primary, with the primary explained.
- Developer Profile includes a 44px "Re-run guided setup" link to `/onboarding?mode=edit`.
- Gemini API key: saved key metadata, masked key, tier disclosure, replace/revoke, owner app-managed toggle, limited-mode status and a "Get a Gemini API key" help link.
- AI Budget: monthly cap, default duration and usage; annotated as inactive in limited mode.
- Privacy & AI: AI consent and voice consent state, scannable notice bullets and withdrawal.
- Data: delete all data with a typed confirmation whose vocabulary is consistent across trigger/title/confirm; confirmation input is linked to the consequence text via `aria-describedby`.
- Account: signed-in email, export data, sign out and delete account with typed confirmation, `aria-describedby` consequence text and re-auth notice.
- Destructive triggers stay visually calmer than primary save actions (shared `destructiveOutline` variant); the solid destructive fill is reserved for the confirmation dialog action.

## 7. Component rules

### Buttons
- Primary, Secondary, Subtle, Destructive (`destructive`, solid confirmation only) and `destructiveOutline` (calm destructive trigger: outline surface + danger text/border, hover danger tint) variants. Use `destructiveOutline` for every destructive trigger across the app (Settings delete data/account, delete interview/document, ready-review Abandon, End/Abandon in interview/voice rooms, Study resource/record delete triggers); reserve solid `destructive` for the final confirmation button inside the confirmation dialog or inline confirm step.
- Primary reserved for the key action; one solid primary per logical area/viewport (limited-mode notices use the compact row with one inline settings link).
- Use verb-led labels.
- Disabled state explains why when not obvious.
- Loading state prevents duplicate submission.
- Confirm irreversible delete actions.

### Disclosures
- Closed disclosures use native `<details>` with a chevron summary that rotates when open, `min-h-11`, focus-visible ring and semantic tokens. They hold More examples, Related learning, Rubric band guidance, Full comparison, Show study prompt, lesson and workspace lists, phone drill lists, Prep Bank filters and lists, and per-question review rows.
- Open answer-first: prompt, answer field with save actions, reveal button, revealed content and rating, then the AI answer coach. Focus moves to the revealed heading and returns to the reveal button when closed. `Explain this` on the report is a text disclosure button with a chevron.
- Evidence links: a link inside a sentence uses `tap-link` without `min-h-11`, so line spacing stays even. The `.tap-link::after` overlay keeps the tap area at least 44px high. A link that stands alone uses `min-h-11`. This rule covers report dimensions (technical and language) and recurring gaps.

### Notices
- The compact AI notice is one wrapping row with a short message and exactly one internal settings link; use `text-primary-hover` for links on warning-tinted surfaces in the light theme. Full notices are limited to Settings, onboarding, New Interview, interview rooms and voice rooms.
- The billing-tier note (`AiTierNotice`, a closed `Details` disclosure) sits next to the AI action it concerns (Coding Lab `Get feedback`, the practice drill answer form, Study lesson and reference generators), not at the top of a page.

### Forms
- Persistent visible labels; placeholders are examples only.
- Clear required/optional indicators.
- Inline validation and preserved user input.
- Standard field height 44px minimum; text areas at least 96px. Buttons and selects also keep a 44px touch height at their smallest size.
- Keyboard and screen-reader associations for labels, hints, and errors.

### Cards and panels
- Default, Interactive, Selected variants only.
- Use cards to group meaningful content, not every small item.
- Static cards must not look clickable.
- Selected cards need a visual indicator beyond color.

### Score and progress display
- Always show numeric score and descriptive label.
- Never rely on color alone.
- Show rubric version and target level alongside historical scores.
- Provide evidence access from every score.
- A single score may use the signal ring (`ScoreRing`); multi-item comparisons use bars (`ScoreBar`). The number is always real text.

### The signal motif
- `SignalWave` is a deterministic bar strip (seeded, server/client safe). It may animate only while the coach is listening.
- `SignalOrb` is one lit halo plus a waveform. At most one orb is visible per screen.
- Both are `aria-hidden`; the state they suggest ("listening", "in session") must also appear as text.
- Under `prefers-reduced-motion` the motif is static.

### Loading, empty, and error states
- Explain what is being processed.
- State whether data has been saved when an error occurs.
- Never discard a completed answer because evaluation failed.
- Provide retry/recovery for AI evaluation failures.
- Keep important errors visible until addressed.
- Shared in-shell 404 (`(app)/not-found.tsx`) uses one H1 `This page doesn't exist`, neutral copy `The page you asked for was moved, deleted or never existed. Your dashboard, study workspaces and practice history are still here.`, and three 44px recovery links: solid primary `Go to the dashboard` -> `/`, outline `Interview history` -> `/interviews`, and outline `Study` -> `/study` wrapping cleanly at 320px. The public root `app/not-found.tsx` keeps its session-aware copy and actions.

## 8. Responsive behavior
- Mobile: single column, 16px horizontal content padding, touch-first controls. The sign-in stage headline and session pass fold into compact dark stage cards instead of disappearing.
- Tablet: compact ink icon rail, flexible columns, one-column setup and insight stacks.
- Desktop: full workspace and persistent rail at 1024px+; the two-column dashboard bento and sticky session pass activate at 1280px+.
- Dashboard `Due for review` previews use columns from 1024px. The AI budget sits below Recent interviews from 1280px. The report opens the weakest question and shows full-width score rows.
- Study workspace header shows profile, competency, hub link and Rename in one wrapping row from 640px. Explain-back recall actions (`Reveal key points`, `Save as learning record`) sit in one wrapping row at natural width from 640px. The Danger zone spans the page content at the end.
- Competency hub guided path steps become one row (step left, links right) from 1024px. Career Profiles closed competency summaries stay at most 72px high.
- Below `xl` (1280px), drill lists, Prep Bank filters and Prep Bank question lists are closed disclosures above the question. On a 390x844 phone the prompt or question starts inside the first screen. Choosing a question closes the list and moves focus to the question.
- Voice controls remain reachable with the mobile keyboard open.
- No horizontal overflow at 320, 390, 768, 1024, 1280 or 1440px in light or dark.
- Minimum target size 44x44 CSS px where practical. A link inside a sentence keeps its 44px hit area with the `.tap-link` overlay, without changing line spacing.

## 9. Accessibility

Target WCAG 2.2 AA:
- Normal text contrast 4.5:1; large text 3:1; essential UI graphics 3:1.
- Full keyboard operation and visible focus.
- Logical focus order and focus restoration after dialogs.
- Semantic landmarks and heading hierarchy.
- Accessible names for icon-only controls.
- Announce important state changes, not every timer tick.
- Respect reduced motion: the breathing signal motif stops, nothing else depends on it.
- Full-sentence instructions and explanations render at 14px (`text-sm`) or larger; only labels, counts, pills, dates and metadata may stay at 12px (`text-xs`). Links on warning-tinted notice rows use `text-primary-hover` in light theme to keep at least 4.5:1 contrast.
- Provide text transcripts for spoken questions and answers where available.
- Never make voice the only interaction path.
- Decorative gradients and glows must never be the only way a status is shown.

## 10. Privacy cues

- Before first AI use, explain what data is sent to Google Gemini (onboarding consent step and Settings Privacy).
- `/privacy` and onboarding show human-readable notice dates ("Updated December 19, 2026") instead of raw version ids, and use plain "workspace owner" wording rather than internal "legacy owner" jargon. `/privacy` renders one H1 `Privacy & data use` with no duplicate eyebrow or kicker above it.
- Each account is isolated, apart from the leaderboard fields of a visible member; user Gemini API keys are verified, encrypted at rest and never shown back. Show masked key metadata and free/paid/unknown tier disclosure where relevant.
- Show microphone permission and active voice state clearly.
- State that the application stores text transcripts but does not retain audio recordings.
- Also disclose transient provider-side Live session state when session resumption is enabled.
- Keep data deletion and account deletion actions clear and explicit, with typed confirmations and consequence descriptions tied to the input.

## 11. Design acceptance checklist

- [ ] UI reads tokens from `design-tokens.json`.
- [ ] Signal Mint is used consistently in light and dark themes.
- [ ] No Fluent Blue (`#0F6CBD`) remains in tokens or components.
- [ ] Signal motif is decorative only, `aria-hidden`, and static under reduced motion.
- [ ] All thirteen grouped navigation destinations (including Today's review) are represented.
- [ ] Full-sentence instructions and explanations render at 14px or larger.
- [ ] Interview workspace prioritizes the question and answer.
- [ ] Interview Mode hides scores and coaching until completion.
- [ ] Voice and text fallback states are clear.
- [ ] C# Monaco editor fits the workspace without overwhelming it.
- [ ] Mobile/tablet/desktop behavior is tested.
- [ ] WCAG 2.2 AA checks pass for primary flows.

## 12. Reference direction

The visual language was extracted (not copied) from two Dribbble shots found through the connected Dribbble MCP server:

- **Vox Mode - AI Interview Coach LMS Dashboard** by Rakibul Ism
  <https://dribbble.com/shots/27517386-AI-Voice-SaaS-App-AI-Interview-Coach-LMS-Dashboard-UI-UX>
  Extracted: near-black console surface, one mint accent with a cyan partner, the lit
  waveform orb behind the live question, oversized metric numerals with a signal strip,
  a persistent right-hand performance rail, and pill chips for rubric facets.
- **AI Interview Coach - Mock Interview & Speech Analytics** by NICKELFOX
  <https://dribbble.com/shots/27865301-AI-Interview-Coach-Mock-Interview-Speech-Analytics-App>
  Extracted: bold display type against the dark canvas, the waveform as a brand motif
  (including the logo mark), neon-outlined selectable tiles, and a single bright CTA per view.

The v4.0.0 Stagecraft pass (16 December 2026) revisited seven free-inspiration catalogues and
integrated only patterns, never paid assets or lifted components:

- **One Design** <https://one.design/> - a dark, product-led stage with warm/cool light and one
  framed product moment; became the ink studio rail, stage hero and loud display scale.
- **Libraries.dev** <https://libraries.dev/> - floating tiles orbiting a centre and a waveform
  voice motif; became the sign-in still-life of tilted mock interview / report / focus cards and
  the Progress signal strip.
- **BoardUI** <https://www.boardui.com/> - editorial sans headline over a clean light canvas,
  pastel edge glows and rounded bento cards; became the paper canvas, larger radii, calmer cards
  and the dashboard/bento composition. The public read-only MCP endpoint is
  `https://www.boardui.com/mcp`.
- **affectUI** <https://www.affectui.com/> - white space, restrained pill controls and crisp
  black-on-light centred forms; became the sign-in card, pill chips and calm form hierarchy.
- **HorizonX** <https://horizonx.so/explore> and **Inspora** <https://www.inspora.design/> -
  discovery galleries with rounded cards, left filter rails and pill filters; became the
  profile/status filter pills and rounded list-row treatment in History and Progress.
- **Appllama** <https://appllama.io/> - a cinematic dark first viewport with floating rounded
  cards and a single warm accent CTA; became the dark hero stage and session pass.

What was deliberately **not** taken: the always-dark-only app canvas (this product still supports
both themes, with the dark stage used only for focused moments), paid/proprietary catalogue
assets, voice-recording controls, and the facial-expression panel - none of those exist in this MVP.
No new runtime dependency, stock image, icon pack or font licence cost was added; Bricolage
Grotesque is free under SIL OFL and bundled through `next/font/google`, while icons remain
open-source Lucide.

