# UI/UX audit and continuous improvement — 2026-12-19

**Status:** Complete. Independent evaluator's final scores: **Overall UI/UX 9.5 / 10** and **Learning Effectiveness 9.5 / 10** (both targets met).
**Baseline:** `main` at `2d71049` (multi-user accounts, mandatory onboarding, per-user Gemini API keys and AI access gating included).
**Design system:** Signal Studio / Stagecraft (`docs/DESIGN_SYSTEM.md` v4.1.0), light and dark themes.

## Method

- Synchronized `main` with `origin/main` (matched `2d71049248a68fdde3ad7420fe7f7369da728ce0`, clean tree).
- Ran the app locally against the Testing API and seeded representative learner data (owner with study workspace, lessons, quiz attempt, learning plan, recommendations, skill assessments, job description and two completed interview reports; fresh limited-mode accounts for onboarding and gating).
- Spawned an independent, read-only UI/UX evaluator combining three lenses:
  - **Product UI/UX engineering** — Impeccable critique rubric, Nielsen heuristics, cognitive-load checklist, accessibility and responsive measurement.
  - **Instructional design / technical education** — learning loop, retrieval practice, scaffolding, feedback and progression.
  - **HR / technical recruiting / competency assessment** — career-profile-specific experience, onboarding, growth-path clarity and assessment evidence.
- Captured 70+ route screenshots per round at desktop/tablet/mobile widths in light and dark, plus live Playwright measurements of contrast, target sizes, heading outlines, focus, overflow and accessible names.
- Dribbble research (patterns only; existing design system preserved):
  - [EPIC — AI-Powered Career Preparation](https://dribbble.com/shots/27713961-EPIC-AI-Powered-Career-Preparation) — compact metric context and "what to expect" session framing.
  - [AI Mobile App Onboarding Screens](https://dribbble.com/shots/26172693-AI-Mobile-App-Onboarding-Screens) — stepped onboarding with segmented progress and concise copy.
  - [Edtech SaaS LMS Dashboard](https://dribbble.com/shots/27638179-Edtech-SaaS-LMS-Dashboard) — per-track progress and clear continue actions.
  - [Online Learning & Coding Bootcamp Platform](https://dribbble.com/shots/27840752-Online-Learning-Coding-Bootcamp-Platform-Modern-Web-UI-UX) — track cards and next-action focus.
  - [AI Learning Platform](https://dribbble.com/shots/27786356-AI-Learning-Platform-Creative-Education-Web-UI-UX) — focused learning workspace.
- Iterative loop: independent audit → prioritized fixes by a separate implementation subagent → tests and visual verification → independent reassessment. Three scoring rounds were run; the final round has no P0/P1/P2 findings.

## Scores

| Criterion | Round 0 | Round 1 | **Final (Round 2)** |
|---|---:|---:|---:|
| Learning Effectiveness | 9.0 | 9.5 | **9.5** |
| Career-Specific UX | 9.0 | 9.5 | **9.5** |
| Readability | 8.5 | 9.0 | **9.5** |
| Visual Hierarchy | 8.5 | 9.0 | **9.5** |
| Consistency | 8.0 | 9.0 | **9.5** |
| Alignment | 8.5 | 9.0 | **9.5** |
| Responsiveness | 7.5 | 9.0 | **9.5** |
| Accessibility | 8.0 | 9.0 | **9.5** |
| Usability | 8.5 | 9.0 | **9.5** |
| **Overall UI/UX** | **8.5** | **9.0** | **9.5** |

Nielsen heuristics: 29/40 → 37/40 → **39/40 (Excellent)**. Main-app cognitive load stayed low; onboarding moved from 4–5 high-load failures to low load with one soft caution (8 profiles at once, mitigated by current-role ranking, suggestions, icons/hooks and expandable descriptions).

## Identified issues and implemented improvements

### Round 1 — restore entry, access and onboarding quality

- **Mobile sign-in clipped** (`/signin`): the single mobile grid column resolved to the long Google CTA's min-content width and `overflow-hidden` masked 441px content at 320–414px. Fixed with a shrinkable `minmax(0,1fr)` mobile grid, `min-w-0` sections and a 44px full-width "Continue with Google" CTA that fits at all phone widths in light and dark. E2E now asserts every text/interactive element stays inside the viewport at 320/360/390/414.
- **Limited mode was a dead end**: Dashboard/Progress promoted "Start interview"/"Practice next" and New Interview let users fill a 3,600px mobile form before a disabled submit; the only notice sat in the dark session pass at 2.11:1 contrast in light mode.
  - New Interview now renders a focused gate card ("Unlock AI interviews with a Gemini API key") with a 44px primary key CTA, external "Get a Gemini API key" help link, and Study/Career Profile (or Coding Lab where the track has challenges) alternatives instead of a fillable blocked form.
  - Dashboard, Progress and Settings are limited-aware: stage primary becomes the key unlock CTA, a limited status notice is visible in main content, the AI budget is annotated as inactive without a spendable promise, and Progress/learning-plan actions do not lead to a blocked form.
  - AI access notices stay on canvas tokens; contrast was measured compliant in light and dark (e.g. limited notice body 7.09:1 light / 9.88:1 dark). Tier disclosure on AI pages became a compact 44px `<details>` summary while full disclosure stays in Settings and onboarding.
  - Guidance is Career-Profile-aware: Engineering Manager (interview-only track) points to Study and its learning map instead of Coding Lab, and the limited Coding Lab CTA becomes "Add Gemini API key to practice".
- **Onboarding rebuilt on Stagecraft** (`/onboarding`):
  - Brand lockup, lit ink stage panel with "Set up your rehearsal room", numbered expectations and signal wave; compact stage header on mobile; ThemeToggle; paper setup card using `Button`/`LinkButton` 44px targets.
  - Semantic progress with "Step N of 4", `aria-current="step"`, decorative check icons and 44px stepper targets; honest edit mode with sticky "Back to Settings", reachable from Settings → Developer Profile via "Re-run guided setup".
  - Profile basics with explicit required hint and `aria-describedby` only while blocked, autocomplete/input mode attributes, and neutral hint when valid.
  - Career Profiles as selectable tiles using existing profile presentation (icon, accent, hook), 2-column layout, whole-tile hit areas, full description revealed on selection, current-role suggestions ("Suggested for you"), explained primary profile, selection count, and concise accessible names: short profile-name checkboxes with hook/description/suggested as descriptions; primary radios named "Primary profile: <Profile>".
  - Gemini API key as a two-option choice ("Use my Gemini API key" vs "Continue in limited mode") with one primary action at a time and no duplicate checkbox + button; external key help link; owner app-managed state and tier disclosure preserved.
  - Consent reframed as scannable bold-lead highlights with a human date ("Updated December 19, 2026"), "Show full notice text" expansion containing the exact notice, and a distinct "Open the privacy page (new tab)" external link.
- **Study heading hierarchy**: lesson markdown headings offset to H4 under lesson H3; "One win" and "Retrieval quiz" are labels, eliminating H2→H4 skips across Study.
- **Settings & account**: 320px overflow fixed (`minmax(0,1fr)` grid, `min-w-0` children/select); `/settings#gemini-key` focuses `#gemini-key-input`; duplicate in-card "Add API key" link removed; external key help link added; delete dialogs use one vocabulary ("Delete all data"), consequence text linked via `aria-describedby`, calm outline-danger triggers and solid destructive confirmation; standalone links meet 44px.
- **Learning effectiveness on day one**: new learners get a "Your first step" card and "Your first week" checklist teaching the study → code/map → interview model, with profile-aware and limited-aware actions; "Next up" continues to honour the saved plan. Learning Effectiveness reached 9.5.
- **Design system documentation**: `docs/DESIGN_SYSTEM.md` updated to v4.1.0 with onboarding, Career Profiles, Study, Coding Lab, limited mode, per-user keys, account access, deletion and navigation.

### Round 2 — accessibility and polish pass

- Onboarding tile controls: concise checkbox names, profile-specific primary radio names, descriptions separated via `aria-describedby`, decorative "Selected" hidden from accessible names.
- Step-2 profile grid uses `items-start` so unselected tiles no longer stretch to an expanded neighbour's height.
- Visible micro-text raised to the 12px floor (Suggested badge, New Interview stepper summary values, Study count pill); remaining 11px instances are `aria-hidden` decorative numerals.
- Limited Dashboard de-duplicated: single solid primary unlock CTA in the stage, compact status notice with external help link only, duplicate new-learner footer link removed, "Your first week" action-button row removed, unlock link removed from the informational AI budget card (page height reduced from 2209px to 1999px at 390px).
- Career Profiles: all 68 "Evidence details" summaries raised to 44px height.
- 320px polish: Settings limited banner stacks badge above text; onboarding stepper labels wrap without truncation; sign-in hero meta phrases stay intact.
- Copy nits: step-2 initial status "Select at least one profile"; disambiguated consent links; neutral valid-step profile hint; limited copy mentions available Coding Lab challenges; EM Coding Lab key-aware CTA.
- Settings → Developer Profile links "Re-run guided setup" to `/onboarding?mode=edit`.

## Verification

- Web unit/component tests: `npm test` — **93 files, 743 tests passed**.
- Type check: `npx tsc --noEmit` — clean.
- Lint: `npm run lint` — clean.
- Production build: `npm run build` — succeeded.
- Backend solution tests: `dotnet test` — **1308 total, 1304 passed, 4 skipped** (live external Gemini spikes and fixture regeneration), **0 failed**.
- Playwright E2E: **10 tests passed**, covering sign-in mobile clipping and accessibility, onboarding UI flow, limited-mode onboarding and gated New Interview/Settings focus, onboarding responsive viewports, critical JD/Coding Lab/interview flows, accessibility/responsive owner routes and screenshot harness. E2E harness configs (`scripts/e2e-up.*`) now include the required `UserKeyEncryption__Keys__1` test key.
- Visual verification: round-2 capture corpus 70 screens + 19 limited/EM captures — **0 horizontal overflow, 0 console errors**; live checks confirm 0 heading skips on owner routes, 44px controls and 12px floor; independent evaluator verified all remaining findings fixed.

## Remaining limitations (P3 / not blocking)

- Inline `<code>` inside 12px Study lesson captions computes to ~10.2px (pre-existing content style; body code is 12–13.6px).
- Consent legal copy still includes the accurate phrase "(the legacy owner may use the app-managed key)", which reads internal to some readers; legal wording was intentionally left unchanged.
- Primary-profile radios have distinct accessible names but share the page-level radio group rather than a dedicated `<fieldset>/<legend>`; optional semantic hardening.
- Independent evaluator did not execute live Gemini/Gemini Live AI generation flows (no external key/spend), voice sessions, resume upload/JD save mutations, real screen-reader runtime (NVDA/VoiceOver), or the deterministic Impeccable detector/overlay; these rely on source review, existing tests and Chromium accessibility-tree evidence.
- No merge or production deployment was performed; deployment requires explicit owner approval.
