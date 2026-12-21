# Design System — .NET AI Interview Coach

**Version:** 4.2.0 | **Status:** Approved for MVP implementation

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
- **Editorial scale:** page titles use the display face at 30-48px with tight tracking; section titles stay 20-24px; UI labels and micro-labels never drop below 12px. Empty states are dotted studio canvases with one clear next action, not dashed boxes.

### Theme behavior
- Default follows operating-system theme.
- User can explicitly select Light, Dark, or System.
- Persist explicit selection; System follows OS changes.
- Validate contrast separately in both themes.

## 4. Information architecture

Primary navigation (all twelve destinations appear in the ink studio rail and the mobile drawer):

1. **Dashboard** — quick start, learning track next step, recent interviews, current progress, recommendations.
2. **Career Profiles** — explore the eight published Career Profiles, learning map, competencies, rubric dimensions and hands-on practice.
3. **Study** — Guided Study workspace index and workspaces (mission, resources, lessons, retrieval quiz, learning records, reference, notes).
4. **Glossary** — curated key-free plain-language glossary with search, Career Profile and Competency filters, related term/competency/Prep Bank links and inline term explainers in Markdown content.
5. **New Interview** — configure and launch a session.
6. **Interview History** — chronological completed/interrupted sessions and reports.
7. **Job Descriptions** — create, edit, archive, reuse.
8. **Resume** — upload, version, inspect extracted text.
9. **Coding Lab** — C# and Python challenges with real test execution, attempt history and optional AI coaching.
10. **Interview Drills** — key-free, per-Career-Profile interview questions with hidden key points, model answer outlines, follow-up probes and self-rating; works without a Gemini key for every profile including Engineering Manager.
11. **Progress & Insights** — skill proficiency, trends, recurring gaps, learning plan, recommendations per Career Profile.
12. **Settings** — appearance, Developer Profile, Career Profiles, Gemini API key, AI budget, privacy/consent, data deletion, account export/deletion.

**Mandatory onboarding** sits outside the main shell and gates the app until complete: Profile basics → Career Profiles (with primary) → Gemini API key or limited mode → Privacy & AI consent. Signed-out entry is `/signin`; `/privacy` is public.

No user management, invitations, role management, team settings, or admin dashboard. Every account has an isolated single-user workspace.

## 5. App shell

- Ink studio rail: 256px expanded / 64px collapsed, with a rounded pill active state and the `Signal` brand tile. Icon-only links (tablet rail, collapsed sidebar, collapsed brand) show a CSS tooltip on hover and `:focus-visible` built from `data-tooltip`, while keeping `aria-label` as the accessible name. In dark mode the rail is the same ink room as the canvas, separated by a hairline.
- Header: 64px, translucent, with the "Studio / page" breadcrumb on desktop and compact page title on mobile.
- Main content max width: 1280px with 16px mobile, 24px tablet and 40px desktop horizontal padding; interview workspace may use wider layout.
- Desktop (1024-1279px): persistent rail, single-column task and insight grids where two columns would crowd; two-column grids only from 1280px.
- Tablet (640-1023px): 64px icon rail, flexible one-column flows, bottom action bars for long forms. With twelve destinations the tablet rail and the collapsed and expanded sidebar nav scroll vertically (`min-h-0 flex-1 overflow-y-auto`; tablet links `shrink-0`), so `Settings` stays reachable at compact heights such as 768×650 and 1280×650 with the collapsed sidebar.
- Mobile (<640px): dismissible ink drawer, compact header, single-column flows, safe-area bottom action bars.
- Preserve page context and ensure the active task remains obvious.
- No new sidebar or mobile nav entry is added for `/review`: page titles are `Today's review` (short `Review`), and the Dashboard nav item's match also covers `/review` so the visible Dashboard link carries `aria-current="page"`.
- Global search command palette: a 44px ghost icon `Search` trigger sits in the header right cluster before the theme toggle at every width (visible at 320px) with `aria-label="Search"`, `title="Search (Ctrl/Cmd+K)"`, `aria-haspopup="dialog"` and `aria-keyshortcuts="Control+K Meta+K"`. Clicking it or pressing Ctrl/Cmd+K (when no other modal is open; ignored without `preventDefault()` when another `[aria-modal="true"]` dialog is present) opens the shared `Dialog` (`sm:max-w-xl`, `max-h-[calc(100dvh-2rem)]`, internal scrolling, close button with reserved right padding, title `Search`, sr-only description `Search Prep Bank questions, drills, coding challenges, competencies, study content and reports.`) and focuses the search input. Opening resets query/filters/results; Escape, overlay or Close closes and restores trigger focus; selecting a result closes/navigates without refocusing the trigger.
- Palette controls and states: search input (`type="search"`, combobox semantics, `aria-label="Search content"`, `maxLength={100}` intentional UTF-16 client cap stricter than the server's 100-code-point limit for astral text, placeholder `Search Prep Bank, drills, coding, study and reports`) with three labeled selects `Content type` (`All types` plus the ten type labels), `Career Profile` (`All profiles` plus layout-loaded profile options; failed/non-array fetch falls back to `All profiles`) and `Level` (`All levels`, `Junior`, `Mid-level`, `Senior`; Prep Bank only). Typing debounces 250ms; any change to trimmed non-empty query or filters immediately clears the listbox/active option and shows `Searching…`; blank query returns to idle with no request. Copy: idle `Search Prep Bank questions, drills, coding challenges, study content and reports.`; loading `role="status"` `Searching…`; error `role="alert"` `Couldn't search right now. Try again.` with outline `Retry` (`min-h-11`); empty `No matching content. Try a different search or filter.`; subset summary `Showing {items.length} of {totalCount} results. Refine your search to see more.` when `totalCount > items.length`.
- Palette results: listbox `Search results` groups items in fixed order `prep_question`, `drill`, `coding_challenge`, `competency`, `study_workspace`, `study_lesson`, `study_resource`, `study_learning_record`, `study_reference_doc`, `interview_report` with labels `Prep Bank questions`, `Interview Drills`, `Coding Lab challenges`, `Competencies`, `Study workspaces`, `Study lessons`, `Study resources`, `Learning records`, `Reference documents`, `Interview reports` and the group count. Each option is a real link with `role="option"`, `aria-selected`, `tabIndex={-1}`, `min-h-11`, wrapping title, snippet only when non-empty and different from the title, and metadata badges in order profile display name, competency display name (when different from the title), level label (`Junior`/`Mid-level`/`Senior`), difficulty (`Easy`/`Medium`/`Hard`) and language (`C#`/`Python`). Keyboard focus stays on the input: ArrowDown/ArrowUp wrap, Home/End jump, Enter selects and navigates; `aria-activedescendant` names only the active option and is omitted when none/no listbox; Tab stays trapped in the dialog. Styling uses existing semantic tokens (`bg-popover`, `border-border`, `rounded-modal`, text tokens, `primary-subtle`, focus-visible rings), no new colors/gradients/animation, and wraps cleanly down to 320px.
- Deep-link focus: Study workspace disclosures for Resources, Reference documents and Learning records are controlled and accept optional `resource`/`record`/`reference` query values (first array value, trimmed, blank ignored). A matching target opens its section and focuses/scrolls the item anchor (`study-resource-{id}`, `study-reference-{id}`, `study-record-{id}`, `tabIndex={-1}`, `scroll-mt-36`, focus-visible ring); prop changes re-sync focus without remounting or closing user-opened sections, and unknown/blank/stale ids are ignored. The report `#report-score` section is programmatically focusable (`tabIndex={-1}`, focus-visible ring) and focuses/scrolls on fresh load, `hashchange`, `popstate` and the palette's synchronous `app:search-navigate` event when the target pathname/hash match; ordinary non-hash loads do not steal focus and missing targets do nothing.

## 6. Core screens

### Sign-in and onboarding
- `/signin` keeps the Stagecraft layout: ink stage hero with product still-life on one side, `ThemeToggle`, and a focused Google sign-in card on the other. At phone widths the layout is a single column; content and the sign-in CTA must wrap and stay fully inside the viewport down to 320px (no clipped text or controls).
- `/onboarding` is the first act of the studio, not a generic admin form: it uses the `BrandLockup`, a compact dark stage panel/header with concise "what to expect" bullets and a decorative `SignalWave`, the paper setup card, `Button`/`LinkButton` (44px minimum), and `ThemeToggle`.
- Stepper: semantic ordered progress with "Step N of 4", `aria-current="step"`, decorative check icons (`aria-hidden`), and 44px targets for any clickable completed steps.
- Profile basics: required fields explained visibly, `Button` disabled only with a nearby reason (or validated inline on submit), proper autocomplete/input modes.
- Career Profiles step: selectable tiles render each profile's icon, accent, name, short hook and a uniform 2-line-clamped description from `profilePresentation`; tile heights and row positions stay stable when tiles are selected (no expansion, grid holes or row jumps). Profiles matching the entered current role are labelled "Suggested for you" without excluding the rest. Primary selection lives in a separate `<fieldset>` with `<legend>Primary profile</legend>` below the grid, showing 44px radio rows only for selected profiles with the explanation "powers your dashboard quick start, Coding Lab default and Progress view; change later in Settings".
- Gemini API key step: one two-option choice — "Use my Gemini API key" (input, "Get a Gemini API key" external link, single primary "Add & verify key" action) or "Continue in limited mode" (one primary action, short reassurance that Study workspaces, Career Profiles, available Coding Lab challenges and key-free Interview Drills stay available). No duplicate checkbox + button. Owner accounts see the app-managed key state and tier disclosure.
- Checkbox accessible names are the short profile display name with hook/description/suggestion exposed as `aria-describedby`; each primary radio is named `Primary profile: <Profile name>` with its decorative "Selected" tag hidden from accessible names.
- Consent step: plain-language heading and scannable bold-lead summary bullets; the exact notice text stays available in an expandable "Show full notice text" details block; show a human-readable "Updated <date>" instead of a raw notice version id; the external link "Open the privacy page (new tab)" opens `/privacy` with an external-link icon. Consent copy uses plain "workspace owner may use the app-managed key" wording rather than internal "legacy owner" jargon.
- Edit mode (`/onboarding?mode=edit`) keeps a persistent "Back to Settings" path and honest step state, and is reachable from Settings → Developer Profile via "Re-run guided setup".

### Dashboard
- Primary action follows AI access: when AI is available, Start/Resume interview; when limited or consent is blocked, the primary entry is "Add Gemini API key" (or consent link) and Learning Track actions lead to usable Study/Coding Lab paths instead of a blocked interview form.
- Learning track: "Your learning track" next-step card honours the saved primary Career Profile and default level; for new users with no reports or plan, give one concrete first action and a compact first-week checklist (study one competency → try a Coding Lab challenge → run a learning interview), with the limited-mode alternative pointing to Coding Lab/Study.
- Continue/reuse recent JD.
- Recent interview sessions.
- Latest comparable performance summary.
- A short list of priority skill gaps/recommendations.
- A limited-mode status is visible in the main content; the stage owns the single primary "Add Gemini API key" action, with the status notice showing only the external "Get a Gemini API key" help link. The AI budget card is replaced or annotated as inactive until a key is added (no duplicate unlock link). The "Your first step" card names key-free Interview Drills alongside Study/Career Profile/Coding Lab; "Your first week" keeps guidance text without a repeated action-button row (single solid primary per area).
- Avoid dense charts in MVP.
- `Due for review` card: heading `Due for review`, due summary `{totalCount} due today`, source breakdown using only non-zero sources in fixed order learning plan -> quiz miss -> drill -> Prep Bank joined ` · ` with singular/plural copy (`1 learning plan` / `{n} learning plans`, `1 quiz miss` / `{n} quiz misses`, `1 drill` / `{n} drills`, `1 Prep Bank question` / `{n} Prep Bank questions`), up to 3 previews (title + source label `Learning plan` / `Quiz question` / `Interview drill` / `Prep Bank`), and link `Open today's review` -> `/review`. Empty copy is `Nothing due today; next review on {formatManilaDate(nextReviewAt)}.` when a next review date exists, else `Nothing due today.`. A failed server fetch renders `role="alert"` `Couldn't load today's review. Try again.` with a 44px `Retry` button; while retrying show `role="status"` `Loading today's review…`, then replace with the queue on success or restore the alert on failure.

### Career Profiles
- Profile picker uses icon + name + hook + selected state; saved primary/default profile is honoured and pinned first.
- Learning map, category table of contents, exclusive competency accordions, per-skill 44px "Evidence details" disclosures, rubric dimensions, suggested learning order, hands-on practice and interview-only Engineering Manager state. Each competency card includes a `Learning hub` link (accessible name `Open learning hub for {displayName}`) to `/career-profiles/{profileKey}/competencies/{competencyKey}` alongside the existing Practice and Study links.

### Competency Learning Hub
- Route `/career-profiles/{profileKey}/competencies/{competencyKey}` (no new navigation item; the Career Profiles prefix already marks it current) backed by the read-only hub endpoint and server-fetched developer profile and bootstrap best-effort (`serverApiJsonOrNull`: rethrow auth/not-ready, downgrade other failures). H1 is the competency display name; description names the profile, category and coverage weight; a `Back to Learning Map` link returns to `/career-profiles?profile=`. H2 sections: `Target-level expectation` (resolved level label `Junior`/`Mid-level`/`Senior`/`Architect` and expectation, or `No level expectation is recorded for this level.`, with an expandable `All level expectations` disclosure listing levels in fixed order and H3 labels), `Your mastery` (`Not started`/`Developing`/`Proficient`, nullable `Mastery {score}/100`, `Evidence: {n} · {parts}` or `No evidence yet — practice or study this topic to start.`, `Last practiced {date}`, `Review due` or `Next review {date}`, and the mastery-evidence note), `Your study workspaces` (`Open workspace` links to `/study/{id}` with topic in the aria label or `No study workspace for this competency yet.`), `Practice and study` (`Practice` -> `/interviews/new?profile=&level=&mode=learning&competency=` when AI is available, otherwise `Add Gemini API key`/`Review AI consent` settings link and blocked note; `Study` -> `/study?profile=&competency=`; `Review questions` -> `/drills?profile=&competency=[&question=]#prep-bank`; key-free and hint copy), `Curated study resources` (external links `target="_blank" rel="noopener noreferrer"` with sr-only `(opens in a new tab)`, `Knowledge`/`Community` kind labels, notes and empty copy), `Prep Bank questions` (level label and question previews only, no answers/rubric/source, plus `Review questions` link and empty copy), `Interview Drills` (links `/drills?profile=&drill=`, key-free note and empty copy) and `Coding Lab practice` (links `/coding?challenge={key}#challenge-{key}` with visible title, `C#`/`Python` and `Easy`/`Medium`/`Hard` labels, accessible `Practice: {title}`, note and empty copy).
- Heading order H1 -> H2 sections -> H3 items; real links/buttons, min-h-11 tap targets, focus-visible rings, existing Card/PageHeader/LinkButton tokens and light/dark support; layouts wrap and stack at 320px with no horizontal overflow. Every section renders its empty copy instead of disappearing. 404 maps to the shared generic `notFound()` page copy; auth redirects to sign-in; not-ready shows the connecting shell; other errors rethrow to the existing error boundary.
- `Start here` guided path card renders inside `<section aria-label="Guided learning path">` immediately after `PageHeader` and before the target/mastery grid, keyed by profile and competency so switching hubs resets it. `CardTitle` `Start here` carries the honesty copy `Follow this short path at your own pace. Your checklist stays in this tab only: it is not saved and is not mastery, Proficiency, Prep Bank progress or review evidence.` A `role="group" aria-label="Session length"` holds outline `min-h-11` buttons `10 min`/`20 min`/`30 min` (default `10 min`, `aria-pressed`) revealing the first 3/4/5 of five ordered steps (`<ol aria-label="Guided competency path steps">`): `Know the target` (`Read the {level} expectation for this competency.`; anchor `#hub-target-expectation` `Read target expectation`), `Learn` (`#hub-resources` `Curated resources` and `Open Prep Bank question`), `Check terms` (`Open glossary for this competency`), `Recall and practice` (`Practice Prep Bank question`, or `Open curated resources` plus `No Prep Bank question is available for this competency yet.`; `Open Interview Drill: {title}` or `No Interview Drill is linked to this competency yet.`; `Practice Coding Lab: {title}` with the visible text as its accessible name or `No Coding Lab challenge is linked to this competency yet.`) and `Prove it` (`Start learning interview` when AI is available; when AI is blocked, `Add Gemini API key`/`Review AI consent` links to `/settings#gemini-key`/`/settings#privacy` with accessible names `... for guided practice` and locked copy `Guided practice stays locked until you add a Gemini API key.`/`Guided practice stays locked until you review AI consent.`; always `Open Study` and the study note). Each step uses a native checkbox with a `min-h-11` label; checked state is retained per step across session-length switches, lives only in component memory (no storage, API, fetch or writes) and a `role="status"` line reads `Next step: {title}` for the first visible unchecked step or `All steps in this session are checked.` when all visible steps are checked. Profile/competency destinations use the shared `links.ts` helpers with raw profile/competency keys (in-page anchors and settings links are inline); the hub keeps `id="hub-target-expectation"` and `id="hub-resources"` (`scroll-mt-32 xl:scroll-mt-24`) only on those two cards and its existing links/URLs stay identical.
- `/glossary?profile=&competency=` prefilter: the page reads the first raw query values (trimmed, capped at 100 characters), requires a valid profile before applying a competency, maps a valid raw pair to the browser's composite `{profileKey}:{competencyKey}` competency select value and falls back to `all` (an invalid profile ignores any competency). Initial load never writes history.
- "Study this gap" links use the shared hub href helper and render only for current published competency keys: report per-question completed-only action row (`Study this gap` beside `Re-answer this question`, accessible name `Study this gap: {competencyName}`, raw-key fallback) and missed-coverage chips; Progress learning recommendations (`Study this gap: {recommendation.title}`) and learning-plan items (`Study this gap: {competencyDisplayName}`); explorer competency cards show `Learning hub`. Covered chips, free-text recurring gaps and report-level rubric dimensions keep their existing presentation and get no guessed hub link. Missing or failed competency fetches omit links without failing the page, while auth/not-ready still redirects or shows the connecting shell.
- CTA row includes an outline "Interview Drills" link to the selected profile's deck. With AI available, "Start interview" is the solid primary; in limited mode it becomes "Add Gemini API key" (solid) linking to Settings so the limited CTA matches the key gate.

### Study
- Index lists existing workspaces first with resume-first emphasis; creation form is collapsed unless prefilled and respects the default Career Profile. Page and workspace copy distinguish what works without a key (mission, notes, resources, learning records, Interview Drills) from key-gated generation (lessons, retrieval quizzes, references).
- Workspace is a two-column layout at XL (left: Mission, Lessons, Resources; right sticky rail: Reference, Learning records, Notes) with a sticky section nav and counts. Mission renders first with an Edit toggle; secondary sections use collapsed disclosures.
- Lesson prose caps at 15–16px and ~68ch; Markdown headings inside a lesson sit at H4 under the lesson H3 (page sections H2); one-win callout, source chips, follow-up and retrieval quiz are grouped; quiz exposes a per-question check, retry missed only, feedback/explanation and expandable attempt history. "One win" and "Retrieval quiz" are labels, not skipped heading levels.
- Lessons section shows a compact `Lesson outline` before the lesson list only when lessons exist: a plain `<p>Lesson outline</p>` label (no heading level), ordered plain anchor links `Lesson {number}: {title}` (`min-h-11`, visible focus ring, wrapping `min-w-0 break-words`, synchronous `focus({ preventScroll: true })` to the `study-lesson-{id}` `<li>` target with `tabIndex={-1}` and `scroll-mt-36` before native hash navigation), completion text `Completed`/`Not completed` and `Latest quiz: c/t` / `Quiz attempts: N` / `Quiz not attempted`; the sticky section nav and IntersectionObserver analysis stay unchanged.
- Inline code never drops below 12px, including inside lesson tables (`text-[max(0.85em,12px)]`).
- AI-dependent generation actions use the shared AI-access notice in limited mode, with an outline key CTA so it never competes with a task primary, and stay disabled with visible reasons. Lessons card adds a `Lesson style` select (`Standard`, `Simpler explanation`, `Deeper dive`, `More examples`, `Shorter lesson`) and a `Focus on a sub-topic (optional)` input (`maxLength={200}`, helper copy that focus guides only this lesson and must be covered by saved resources); both controls and the generate button disable when AI is blocked, a visible reason applies or generation is busy, sharing the same `aria-describedby` reason, sending `{ style, focus }` JSON only when set (trimmed, `null` for unset) and resetting after success while keeping choices on failure.
- Top workspace header row includes `Rename workspace` (inline labelled `Workspace topic` form prefilled with the current topic, `maxLength={200}`, `Save topic`/`Cancel`, focus on input, Escape cancels when not saving, PUT preserving mission/notes, local state update, `router.refresh()`, focus restored to the trigger, `role="alert"` failure copy) and `Delete this workspace` (shared `DeleteDialog` trigger in `destructiveOutline`, dialog title `Delete "{workspace.topic}"?`, confirm `Delete workspace`, accessible focus trap/Escape/overlay cancel with focus restore, failure `role="alert"`, success `router.push("/study")` only). Existing mission/notes saves continue sending the current workspace topic; no archive action is added.

### Glossary
- `/glossary` is a server-rendered page under the authenticated layout with `PageHeader` title `Glossary` and description `Plain-language definitions for technical terms in lessons, Prep Bank answers and drills. No Gemini API key needed.` It server-loads `GET /api/v1/glossary` with the shared session-aware handling (`UnauthorizedError` redirects to sign-in with return URL, `NotReadyError` shows the connecting shell, other errors start in the failed state with `role="alert"` `Couldn't load the glossary. Try again.` and a `Retry` button that shows `role="status"` `Loading glossary…` while retrying and ignores stale/aborted responses after unmount), normalizes entries defensively, and accepts optional `?q=` (first value, trimmed, blank ignored, capped at 100 characters) plus optional `?profile=&competency=` raw keys that prefill the profile and competency filters when they validate against the loaded entries (profile required before competency applies; a valid pair maps to the composite competency select value `${profileKey}:${competencyKey}`; blank/unknown values fall back to `all`; initial load never writes history).
- Controls use persistent visible labels with `min-h-11` targets, focus-visible rings and semantic tokens: `Search glossary` (`type="search"`, `maxLength={100}`, placeholder `Search terms, aliases and definitions`), `Career Profile` select (`All profiles` plus profiles sorted by display name then key), and `Competency` select (`All competencies` plus pairs narrowed to the selected profile and sorted by profile display name, competency display name then keys, option label `{competencyDisplayName} — {profileDisplayName}`). Search is synchronous case-insensitive literal substring over `term`, aliases and `definition` (not example); profile and competency filters compose with AND and changing profile resets a no-longer-offered competency to `all`. Exactly one `Clear filters` button renders in the controls row only when a filter is active (the filtered-empty message has no duplicate button); typing, filtering and clearing never touch `window.location` or `history`. Status is `role="status"` `Showing {visible} of {total} terms.`; filtered empty copy is `No terms match your search and filters. Try another term or clear the filters.`; empty catalog copy is `No glossary terms are available yet.`.
- Entries group by uppercase first term letter in ordinal order with `<section>` + `<h2 id="glossary-letter-{letter}">`; each entry is a focusable `<article id="{entry.id}" aria-labelledby="glossary-term-{entry.id}" tabIndex={-1} className="scroll-mt-36 ... focus-visible:...">` with `<h3 id="glossary-term-{entry.id}">`, definition, optional `Also called: {aliases.join(", ")}`, optional example block labelled `Example`, and `h4` groups `Related terms`, `Related competencies`, `Related prep questions` only when non-empty with wrapping lists. Related term links use next `<Link href={`/glossary#${id}`}>` with canonical term text (unknown ids skipped); a plain unmodified primary click (no modifier/middle button) intercepts default navigation, resets query/profile/competency and calls `history.replaceState(null, "", "/glossary#id")` when the target is hidden under active filters, but keeps the current query, filters and URL unchanged when the target is already visible; in both cases the target is scrolled into view and focused after render. The same rule applies to `hashchange` and the initial-load hash (`?q=...#id` hidden resets and canonicalizes; `?q=...#id` visible keeps `?q`), unknown hashes are ignored, and modified/middle clicks keep browser defaults. Related competency links use the server `deepLink` and include competency and profile display names (`min-h-11`); related prep question `<li>` rows place a non-link level label (`Junior`, `Mid-level`, `Senior`) before the Next link whose accessible name is the plain question text with backtick delimiters stripped for display only. All server strings render as React text only (no raw HTML/Markdown); prose uses `max-w-[68ch]` and layouts wrap with no horizontal overflow across 320-1440.
- Inline term explainers: `MarkdownView` (client component) reads glossary entries from the layout-level `GlossaryProvider` (best-effort parallel `/api/v1/glossary` fetch; failure/non-array passes `[]` with no error UI) and adds `remarkGlossaryTerms(entries)` only when entries exist. Matching is literal case-insensitive whole-word, over terms and aliases, longest match first at each position with id tie-break, non-overlapping left-to-right, at most one explainer per entry per view (first emitted match; original casing kept), per mdast text node (terms split across inline nodes never match; adjacent node characters are not boundary-checked). The plugin skips `code`, `inlineCode`, `link`, `linkReference`, `definition`, `image`, `imageReference`, `html`, `heading`, `table`, `tableRow`, `tableCell`, `footnoteReference` and `footnoteDefinition` subtrees, recursing through emphasis/strong/delete/lists/blockquotes/paragraphs; matched text becomes an inline node retagged with `data.hName = "span"` and `data.hProperties = { "data-glossary-term": entry.id }`, rendered by a stable typed span renderer as `GlossaryTerm` (plain spans without the property fall back unchanged). Empty entries/no provider/unknown terms render byte-identical to existing Markdown output; GFM tables/task lists, `headingOffset`, Mermaid/code rendering, URL transform and raw-HTML suppression stay unchanged.
- The inline trigger is a dotted-underline `<button type="button" data-glossary-term>` that inherits typography/line-height, has no fixed height and uses the standard focus-visible ring, with `aria-expanded`, `aria-controls={open ? popoverId : undefined}` (overridden to omitted while closed even if Base UI would emit one) and `aria-describedby={open ? definitionId : undefined}`, and no `title`. A controlled non-modal Base UI popover (`modal={false}`, `triggerId`, `Popover.Portal`/`Positioner`/`Popup`, `initialFocus={false}`) renders at document end as `role="dialog"` with `aria-labelledby` naming the canonical term, `aria-describedby` naming the definition paragraph, `print:hidden`, wrapping from 320px, `bg-popover`/`border-border`/text tokens/`rounded-card`/shadow, plain React text only (canonical term, definition, optional `Example`, Next `Open in glossary` link `/glossary#{id}` with `min-h-11`), no related lists, no raw HTML, no `aria-modal="true"` and no focus trap. Closed content is not rendered, so definitions are absent from reading order and the accessibility tree until open.
- `MarkdownView` owns the single `openState: { id, pinned } | null` plus per-term local preview suppression: hover or keyboard focus opens an unpinned preview without moving focus; leaving starts a 150ms close timer that closes only while this id is unpinned and neither trigger nor popover holds focus (re-entry/focus/pin cancels); pointer/touch click or tap on a preview-open trigger pins it instead of closing and a further click/tap while pinned closes it (keeping focus on the trigger); keyboard `Enter`/`Space` from preview or closed pins and focuses the `Open in glossary` link (fallback popup `tabIndex={-1}`), and toggles a pinned term closed; `Escape` closes, clears pinned state, suppresses re-preview on the focused trigger and returns focus to the trigger; opening another term atomically replaces state, unmounts/clears the previous popup and its pinned state; outside `pointerdown`, window capture scroll, resize, hash navigation and unmount close/reset state, returning focus to the trigger when focus was inside the popup on Escape/scroll/resize. No new package, color or animation is added.

### Coding Lab
- Preselects the default Career Profile; all eight track tabs remain reachable (wrapping tabs on desktop, compact select on mobile); filters by language and difficulty; opens one challenge workspace at a time with challenge list/select.
- Engineering Manager shows an explicit "interview-only track" state with an interview CTA rather than silently falling back; in limited mode that CTA becomes "Add Gemini API key to practice" linking to Settings, with an outline Interview Drills link.
- Shows test results, attempt history, load/reload of attempts and consent-gated AI coaching.
- Active challenge card learning panels (key-free, always before the editor): `Examples` heading with ordered `Example 1`, `Example 2`... items showing `Input` and `Output` in read-only monospace `<pre><code>` blocks plus the example explanation. `Hints` heading with tier labels `Approach nudge`, `High-level outline`, `Edge cases and pitfalls`: initially only `Show hint 1` (outline button with `aria-controls`/`aria-expanded`, `min-h-11`), each click reveals exactly one next hint with its tier label and text, the next button reads `Show hint 2`/`Show hint 3`, and no button remains after the third hint; revealed counts are per challenge in component memory (kept across challenge switches, reset on remount, never persisted or sent, no fetch/AI) and collapsed hints are not rendered.
- Non-passed results render the static status guidance sentence as a plain paragraph near the result block (never a `role="status"`/`role="alert"` region, never replacing test results, errors or feedback): `failed` -> `Compare your output with the examples and check edge cases, then run the tests again.`; `compile_error` -> `Fix the compile or syntax error, then run the tests again.`; `runtime_error` -> `Check the inputs that raise errors and compare with the examples, then run the tests again.`; `timeout` -> `Check for loops that may not end, then run the tests again.`; passed/unknown -> none.
- `Reference solution` panel (key-free, h3 section, never in the initial page payload): no attempt (no current result, no loaded history rows and not in `historyLoadFailedKeys`) -> locked paragraph `Run tests at least once to unlock the reference solution.`, no fetch or button. Failed history load edge: the page still renders empty history for that challenge but passes the failed key via `historyLoadFailedKeys`; with no current result and no loaded rows the same `Reveal reference solution` -> inline confirm path is offered (server remains authority). At least one attempt (current result or loaded history rows) and no passed attempt -> outline `Reveal reference solution` (`aria-controls`/`aria-expanded`) opens inline confirmation warning `This shows one working answer. Try the hints first if you want to keep practicing.` with outline `Reveal solution` (fetches `/api/v1/coding-challenges/{key}/solution`) and ghost `Cancel` (closes without fetching); no fetch before confirmation. Any passed attempt (current result or loaded history row, including initial server history) auto-loads and shows the solution. Loading is a `role="status"` paragraph `Loading reference solution.`; error is a `role="alert"` paragraph `Couldn't load the reference solution. Try again.` plus outline `Retry` (`min-h-11`); a 403 `CODING_SOLUTION_LOCKED` response sets a per-challenge server-locked flag that overrides the failed-history reveal condition and any attempt-based reveal/auto-load path for that challenge until page reload (locked note only, no reveal, no further fetch; a later passed attempt does not re-enable reveal). Success shows `Time complexity` and `Space complexity` labels with values, the explanation paragraph, and read-only monospace code in a `<pre role="region" aria-label="Reference solution code" tabIndex={0}>` region (keyboard-scrollable, wraps/scrolls at 320px); solutions cache per challenge while mounted, duplicate in-flight requests are ignored, responses for an inactive challenge are ignored, and there is no apply-to-editor action. Button variants for hint/reveal/solution/cancel/retry stay outline/secondary/ghost so `Run tests` remains the only solid primary in limited mode; only the loading text uses `role="status"` and only the solution load error uses `role="alert"`.
- Learning panels work in limited mode and with outdated consent (no AI key/consent check, no AI call); they keep real buttons, `min-h-11` tap targets, focus-visible rings, semantic `h3` headings, light/dark tokens and 320px wrapping/scroll without page overflow.
- In limited mode the AI notice uses an outline key CTA and external help link, leaving "Run tests" as the single solid primary. The code editor uses Signal Studio Monaco themes (`studio-light`/`studio-dark`) with token-derived backgrounds, accessible syntax and comment colors (≥4.5:1 in both themes) instead of the default neutral-grey `vs-dark`.

### Interview Drills
- Authenticated route `/drills` (optional `?profile=` and `?drill=`), primary nav item "Interview Drills". Works with no Gemini key for every Career Profile, including interview-only Engineering Manager. `?drill=` focuses the matching drill in the starting profile's deck (first value when repeated, blank/unknown ignored, falls back to the first drill) without changing profile-switch or reset behavior.
- Per-profile pre-authored decks (at least 3 drills each) with title, competency, rubric focus, interview prompt, hidden key points, model answer outline and follow-up probe. `/drills` also accepts optional `competency` and `question` query values (first value when repeated, trimmed, blank/absent ignored) and applies a one-shot Prep Bank prefill once the starting profile's bank first becomes available (including a null initial bank that loads client-side); unknown keys fall back to all/first, switching away clears the pending prefill so switching back shows defaults, and the Prep Bank section carries `id="prep-bank"` with a scroll margin for `#prep-bank` deep links. Answers remain reveal-only.
- Prep Bank active practice (all key-free, `min-h-11`, focus-visible rings, real buttons/textarea with labels and `aria-pressed`): panel progress loads on mount/remount with pinned copy `Loading saved practice progress.` (`role="status"`, single visible panel status while loading), `Couldn't load saved practice progress. Try again.` (`role="alert"`) + `Retry prep practice progress`, and a ready-only sr-only announcement region `<p role="status" aria-live="polite" aria-label="Prep Bank practice updates" className="sr-only">`. Status filter group (`Filter prep questions by status`: `All statuses`, `Not practiced`, `Needs review`, `Strong` with counts) and `Saved only` toggle appear only when ready; list/card status (`Not practiced`/`Needs review`/`Strong`) and `Saved` markers appear only when ready (never derived from the empty entry while loading/error); practice controls render in place disabled while loading/error. Each question card always shows `Write your answer first (optional)` textarea (max 2000, helper `Saved to your account so you can compare it with the model answer.`), `Save draft` (`Saving…` while pending, disabled when unchanged trimmed or not ready) and saved toggle `Save question`/`Saved`; revealed content adds `Needs practice`/`Got it` buttons and `Clear rating` when rated. Draft/saved/rating PUTs are full replacements with per-question pending disable (draft/rating PUTs preserve server draft/saved; rating/saved PUTs never save unsaved textarea text), successes announce `Draft answer saved.` / `Question saved.` / `Question removed from saved.` / `Saved rating: Needs practice. Status: Needs review.` / `Saved rating: Got it. Status: Strong.` / `Rating cleared. Status: Not practiced.`; failures show scoped `role="alert"` `Couldn't save your draft. Try again.` / `Couldn't update saved questions. Try again.` / `Couldn't save your rating. Try again.` and keep prior state/text, clearing on next attempt, question selection or filter change. Saves never reset reveal; filter changes (level, competency, status, saved-only) reset selection/reveal; fallback selection after a status/saved change hides reveal. Local unsaved drafts stay per question for the mounted panel; profile switch remounts the panel, refetches progress and resets local drafts (no refetch within a profile). Empty-filter copy is `No prep questions match these filters. Choose another level, competency or status filter.` and summary is `Showing {n} of {total} questions for {profileName}.`
- One active drill workspace at a time: prompt → "Reveal key points" → required self-rating radio group ("Needs more practice" / "Solid" / "Strong" with definitions) → immediate coaching feedback and next step → optional Next drill / Replay. Progress (`N of M drilled`) and ratings load per user from the server on mount; while loading the summary line reads "Loading saved drill progress." and on failure "Saved drill progress unavailable." with list statuses omitted, rating radios disabled, reset hidden, a `role="alert"` "Couldn't load saved drill progress. Try again." and a 44px "Retry progress" button. Ratings save optimistically per drill (that drill's radios disabled with `aria-busy="true"` and Reset disabled while saving) and roll back on failure with `role="alert"` "Couldn't save your rating. Try again."; late responses after a profile switch merge or restore silently without announcing or showing errors on the new profile. Reset progress waits for the server DELETE: the count captured when the confirm opens feeds both the prompt and the success announcement, Escape/Keep progress are ignored while the request is pending, and a failure keeps rows and the confirm open, focuses the "Reset progress" confirm button and shows `role="alert"` "Couldn't reset progress. Try again.". The inline reset confirmation focuses "Keep progress", announces the prompt via `role="status"`, restores focus to the trigger on cancel and moves focus to the progress line on success. Legacy `interview-drills-v1*` localStorage keys are only purged on sign-out, Delete all data and Delete account; no localStorage progress cache is kept.
- 44px controls, H1 → H2 → H3 hierarchy, fieldset/legend for rating, profile switcher with icons/accents and all eight profiles reachable, single sensible primary (Reveal key points before reveal; Next drill after rating), zero overflow at 320–1440 light/dark.

### Limited mode and Gemini API key access
- AI features require the user's own verified, encrypted Gemini API key (the workspace owner may use the app-managed key). Users without a usable key or current AI consent are in limited mode: Career Profiles, Study workspaces with existing content (plus manual resources/notes/records), Coding Lab test execution, Interview Drills, Job Descriptions and Resume remain usable.
- Wherever AI is unavailable, show a canvas-token notice at the point of action (never a canvas-token notice inside a `.stage-panel`), with a 44px "Add Gemini API key" action linking to `/settings#gemini-key` (or `/settings#privacy` for consent issues) and a secondary route to Study, Interview Drills or Coding Lab (or Study, Interview Drills and the Career Profile learning map for interview-only tracks such as Engineering Manager). Limited-mode notice copy is accurate about what stays available: key-free Study tools, Career Profiles, available Coding Lab challenges and Interview Drills (never "everything else still works"). On Dashboard the stage owns the single primary unlock CTA and the notice renders as a compact status line plus external help link (`showAction={false}`); on surfaces where a task primary still works (Coding Lab, Study workspace) the notice uses `actionVariant="outline"` so there is only one solid primary per area; for the interview-only Engineering Manager Coding Lab card the card CTA is the single solid primary and the top notice hides its duplicate Add-key action. Below `sm` the notice stacks its badge above the text so 320px screens keep full-width copy. Disabled generation/feedback/submit buttons reference their visible explanation via `aria-describedby`.
- `/settings#gemini-key` places keyboard focus on the key input (or the key card) and the key card avoids repeating an inline "Add API key" link beside the input and button.
- Tier disclosure (free/paid/unknown) is shown in Settings and onboarding key entry; on other AI surfaces it is a compact expandable note rather than a repeated full-width banner.
- "Get a Gemini API key" links to Google AI Studio with `target="_blank"` and `rel="noreferrer noopener"`.

### New Interview
- Career profile selector, showing all active published Career Profiles with a profile-specific hint and competency coverage preview.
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
- Limited/consent-blocked users see a focused unlock gate card (no fillable blocked form) with a single solid key/consent CTA, outline Study/Interview Drills/Coding Lab or Career Profile routes, and no dead-end controls.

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
- Monaco Editor appears only when a coding exercise is active; use C#/Python syntax highlighting. Editor themes are defined from Signal Studio tokens (`studio-light`/`studio-dark`): light background `#FFFFFF`, dark background `#0B1310`, accessible comments (`#5C6E68` light 5.40:1; `#8FA59E` dark 7.21:1) and AA syntax colors. The loader stays self-hosted under `/monaco/vs` for the self-only CSP.

### Interview results
- Overall score and five dimensions.
- Evidence-backed strengths and priority improvements.
- Per-question review with original answer/transcript, evaluation, evidence, and improved answer.
- Hinted evaluations show a textual `Hinted` marker in the question header meta next to `Judged at ...` (never colour-only), a `Hinted answers: {n}` count line near the report summary when any evaluation is hinted, and a `Hints used` block inside the expanded evaluation rendering the Turn's stored hint exchange with tier labels via `HintExchange`. Existing score bars, print behavior and study prompt are unchanged; expand/collapse details and print still open/restore every evaluation.
- Separate technical feedback from grammar/communication feedback.
- Voice delivery observations only when measurable.
- Recommended learning actions. Completed reports show a per-question `Study this gap` link (accessible name `Study this gap: {competencyName}` with raw-key fallback) inside the completed-only action row beside `Re-answer this question`, only when the evaluation's competency exists in the current published profile; missed-coverage chips become hub links with the same accessible name when current, while covered chips, free-text weaknesses, recurring gaps and rubric dimensions keep their existing presentation.
- Rubric band guidance: every scored report dimension card, per-question dimension row and both responsive language-table evidence cells show the exact band anchor `Band {band}: {description}` and next-band anchor `To reach band {band}: {description}` in muted small text (`text-xs text-text-secondary`) inside a plain `<section aria-label="Rubric guidance for {dimension}">` with no links or buttons. It uses the rubric for the interview's exact profile version, is print-visible, shows nothing for unassessed dimensions, missing anchors or a failed/absent rubric fetch, and never replaces evidence, scores, score bands, disclosures or existing links.
- Stronger answer diff: when both the learner's answer and the stronger answer have substance, a plain-text `What the stronger answer adds` section (`h4`, muted `rounded-tile border border-border bg-background/60`) renders immediately after the existing `Stronger answer` block as a sibling in the per-question feedback column. It shows an `Added points` list (`aria-label`, decorative dot bullets, up to 4 part-ordered points clipped to 160 code points with `…`) only when additions exist and an `Answer changes` list (`aria-label`) with visible `Added`/`Removed`/`Changed`/`Before:`/`After:` text labels (never colour-only), `del`/`ins` for changed pairs and muted tints (`border-success/30 bg-success/5`, `border-danger/30 bg-danger/5`, `border-warning/30 bg-warning/5`). Rendering is plain React text only (no HTML injection, links, buttons or hooks) and print-visible; the diff is omitted when either answer is missing, blank, punctuation-only or identical, when nothing changed, or when inputs exceed 12,000 normalized characters or 160 sentence/line segments. Existing original and stronger answer blocks stay unchanged.

### Practice Drills
- Before-and-after comparison rows explain each assessed new dimension with the same rubric-band guidance beneath its new score, and standalone evaluated drills show it beneath each assessed row in the `Dimension scores` list; unassessed or original-only dimensions show none. The page best-effort loads the rubric for the drill's exact profile version; scores, deltas, answers and evaluation text stay unchanged when rubric data is missing or fails.
- Evaluated drills show the same shared plain-text answer diff: the before-and-after view compares the original answer with the new answer under `What the new answer adds` after the two-answer grid, while the standalone evaluated view compares the submitted answer with the stronger answer under the default `What the stronger answer adds` immediately after the existing `Stronger answer` block as a sibling. Both use the same `Added points`/`Answer changes` lists, visible labels, `del`/`ins` changed pairs, muted tints, print visibility and up to 4 clipped points, gated by substance on the compared texts so missing, blank, punctuation-only, identical or over-limit answers show no diff while answers, scores, evidence, buttons and navigation remain unchanged.

### Interview history
- Chronological list; no chart-heavy timeline.
- Show date, target role/JD, target level, mode, duration, score, and status.
- Allow opening complete saved transcript and feedback.
- Interrupted sessions show resume availability and expiry.

### Job descriptions and resume
- Reusable records and immutable versions.
- Show extracted text and allow corrections.
- Keep original files private.
- Clearly show which version was used by each interview.

### Progress & Insights
- Career profile context selector or profile tabs; show one profile at a time by default.
- Skill catalogue and proficiency labels for the selected profile.
- Do not combine scores or proficiency levels across different career profiles.
- Confidence and evidence are separate from proficiency label.
- Show recurring strengths/gaps and recommendations. Active learning recommendations show a `Study this gap` link (accessible name `Study this gap: {title}`) beside `Mark complete` and learning-plan items show one (accessible name `Study this gap: {competencyDisplayName}`), only when the competency exists in the current published profile; the Progress page loads current competencies best-effort and omits links when the fetch fails without failing the page (auth/not-ready still redirect or show Connecting). Free-text recurring gaps keep `See evidence`.
- Dimension breakdown rows show the same rubric-band guidance inside a plain `<section aria-label="Rubric guidance for {dimension}">` beneath each score bar only when the best-effort versioned rubric fetch succeeds and its rubric version matches the latest comparable report's rubric version; failures, missing latest data or a version mismatch hide guidance without affecting scores, gaps or links.
- Avoid implying that a score predicts hiring outcomes.

### Review
- `/review` renders `PageHeader` title `Today's review` (no pinned description copy) over a client board backed by server-fetched `/api/v1/review`, developer-profile level and bootstrap access, with each fetch independently guarding `UnauthorizedError` (redirect to sign-in) and `NotReadyError` (connecting shell) and downgrading other failures; a review fetch failure passes the load-failed state, a developer-profile failure falls back to the Mid-level practice level and a bootstrap failure treats Practice as available.
- Due state: summary line `{items.length} of {totalCount} due items shown` when capped else `{totalCount} due today`, then the same fixed-order four-source breakdown copy and source labels as the Dashboard card (`Prep Bank` added after drill). `<ul aria-label="Due review items">` holds each item with a textual source label, `h2` title, description, and a meta line joining non-empty `profileDisplayName`, `competencyDisplayName` when different from the title, and the per-source due label `Due {formatManilaDate(dueAt)}` (learning plan) / `Missed {formatManilaDate(dueAt)}` (quiz) / `Rated {formatManilaDate(dueAt)}` (drill and Prep Bank) with ` · `.
- Item actions: learning plan `Practice` link -> `/interviews/new?profile=&level=&mode=learning&competency=` when practice is available, otherwise the settings link `Add Gemini API key` -> `/settings#gemini-key` or `Review AI consent` -> `/settings#privacy`, plus `Study` -> `/study?profile=&competency=`; quiz `Open lesson` -> `/study/{studyWorkspaceId}#study-lesson-{studyLessonId}`; drill `Open drill` -> `/drills?profile=&drill=`; Prep Bank `Open question` outline link -> `/drills?profile=&competency=&question=#prep-bank` with `aria-label="Open question {title}"` (never AI-gated); every item has `Mark reviewed`.
- Completion: `Mark reviewed` POSTs `/api/v1/review/complete` with JSON `{ source, itemKey }`; all completion buttons disable while in flight (`Saving…` on the active one). On POST success immediately announce sr-only `role="status"` `Marked reviewed. Next review on {formatManilaDate(completion.nextReviewAt)}.` from the POST completion view's non-null `nextReviewAt` (never the refetched GET's nullable top-level value) before/regardless of refetch outcome, then refetch `GET /api/v1/review` and replace the queue (items disappear, refill up to 5, or empty state); a refetch failure shows the load error and `Retry` while the announcement persists. A POST failure keeps the item, re-enables buttons and shows `role="alert"` `Couldn't update this review item. Try again.`, cleared on the next attempt. The load error uses `role="alert"` `Couldn't load today's review. Try again.` + `Retry`; loading uses `role="status"` `Loading today's review…`; cancellation/request tokens ignore stale or unmounted responses.
- Accessibility: item headings are `h2`, controls are real links/buttons with min-h-11 targets and focus-visible rings, source/count cues are textual (not color-only), accessible names include the item title (and quiz question id when present) so repeated labels/buttons are distinguishable, and actions wrap/stack full-width on mobile with no horizontal overflow at 320px.
- In-place recall: eligible quiz, Prep Bank and Interview Drill items render a shared `Practice question`/`Hide practice` toggle (`aria-expanded`, `aria-controls`, `aria-label` including the item suffix; the controlled wrapper stays mounted, closed content is absent from the DOM, and `Mark reviewed` plus Dashboard's compact `ReviewQueueCard` are unchanged). Quiz recall shows the prompt as a fieldset legend with radio options and a `Check answer` button disabled until a choice is selected (`Checking…` and `aria-busy` while pending, radios/check disabled), posts the existing `quiz-checks` endpoint, renders a `role="status"` `Correct`/`Incorrect` result with `Correct answer: {option}` and an explanation paragraph only when non-empty, offers `Try again` to reset local state, keeps the selection on failure with `role="alert"` `Couldn't check the answer. Try again.`, ignores stale/unmounted responses, and never creates a quiz attempt or completion. Prep Bank recall lazily loads `GET /prep-bank-progress` once on first expansion (`role="status"` `Loading saved practice progress.`, error `role="alert"` `Couldn't load saved practice progress. Try again.` + `Retry saved practice progress {suffix}`), shows `Saved state: {label}` when ready, reveals `Model answer` (Markdown), `Rubric signal` and `Source` (external link with sr-only `(opens in a new tab)` and publisher) via `Reveal model answer`/`Hide model answer`, keeps rating (`Needs practice`/`Got it`, active re-click clears to null) and bookmark (`Save question`/`Saved`) controls rendered disabled until ready with `aria-pressed`, PUTs preserve the loaded `answerDraft`/`saved`, scoped alerts read `Couldn't save your rating. Try again.` / `Couldn't update saved questions. Try again.`, and a successful rating change to a non-`needs-practice` state triggers a request-guarded board refetch of `GET /api/v1/review` (bookmark and quiz checks never do). Drill recall shows the catalog prompt, lazily loads `GET /interview-drill-progress` once on expansion (`Loading saved drill progress.`, error `Couldn't load saved drill progress. Try again.` + `Retry saved drill progress {suffix}`, `Saved rating: {label}` or `Not rated yet.`), reveals `Key points` then `Model outline` + follow-up progressively (hiding key points removes and resets the outline), renders `Needs more practice`/`Solid`/`Strong` rating buttons with `aria-pressed` and `Couldn't save your rating. Try again.` on failure, refetches the queue only for non-`needs-practice` ratings, and unknown catalog drills render no toggle.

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
- Primary reserved for the key action; one solid primary per logical area/viewport (including limited-mode notices paired with an existing task primary, which use the outline variant).
- Use verb-led labels.
- Disabled state explains why when not obvious.
- Loading state prevents duplicate submission.
- Confirm irreversible delete actions.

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

## 8. Responsive behavior

- Mobile: single column, 16px horizontal content padding, touch-first controls; the sign-in stage headline and session pass fold into compact dark stage cards instead of disappearing.
- Tablet: compact ink icon rail, flexible columns, one-column setup and insight stacks.
- Desktop: full workspace and persistent rail at 1024px+, with the two-column bento and sticky session pass activating at 1280px+.
- Voice controls remain reachable with the mobile keyboard open.
- No horizontal overflow at 320, 390, 768, 1024, 1280 or 1440px in light or dark.
- Minimum target size 44×44 CSS px where practical.

## 9. Accessibility

Target WCAG 2.2 AA:
- Normal text contrast 4.5:1; large text 3:1; essential UI graphics 3:1.
- Full keyboard operation and visible focus.
- Logical focus order and focus restoration after dialogs.
- Semantic landmarks and heading hierarchy.
- Accessible names for icon-only controls.
- Announce important state changes, not every timer tick.
- Respect reduced motion: the breathing signal motif stops, nothing else depends on it.
- Provide text transcripts for spoken questions and answers where available.
- Never make voice the only interaction path.
- Decorative gradients and glows must never be the only way a status is shown.

## 10. Privacy cues

- Before first AI use, explain what data is sent to Google Gemini (onboarding consent step and Settings Privacy).
- `/privacy` and onboarding show human-readable notice dates ("Updated December 19, 2026") instead of raw version ids, and use plain "workspace owner" wording rather than internal "legacy owner" jargon.
- Each account is isolated; user Gemini API keys are verified, encrypted at rest and never shown back. Show masked key metadata and free/paid/unknown tier disclosure where relevant.
- Show microphone permission and active voice state clearly.
- State that the application stores text transcripts but does not retain audio recordings.
- Also disclose transient provider-side Live session state when session resumption is enabled.
- Keep data deletion and account deletion actions clear and explicit, with typed confirmations and consequence descriptions tied to the input.

## 11. Design acceptance checklist

- [ ] UI reads tokens from `design-tokens.json`.
- [ ] Signal Mint is used consistently in light and dark themes.
- [ ] No Fluent Blue (`#0F6CBD`) remains in tokens or components.
- [ ] Signal motif is decorative only, `aria-hidden`, and static under reduced motion.
- [ ] All twelve navigation destinations are represented.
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

