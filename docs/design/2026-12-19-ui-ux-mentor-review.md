# UI/UX mentor review loop — 2026-12-19

**Status:** Passed. Independent reviewer score **9.5 / 10** (target ≥ 9.5).
**System:** Signal Studio / Stagecraft (`docs/DESIGN_SYSTEM.md` v4.0.0), dark and light themes.

## Reviewer persona

The review loop used an independent specialist subagent acting as a **UI/UX Review Mentor** combining three perspectives:

- **Senior product UI/UX designer** — applied the Impeccable critique rubric (design specificity, Nielsen heuristics, cognitive load, hierarchy, accessibility, copy and states; Operate/Read modes for a learning workspace).
- **Technical educator / curriculum designer** — judged readability, chunking, retrieval practice, scaffolding and feedback for software-engineering learners across .NET, AI, cloud, data, engineering management, ML platform, SRE and security.
- **HR / corporate trainer** — judged career-profile differentiation, growth-path clarity, default personalization and onboarding across all eight Career Profiles.

The reviewer was read-only and scored independently after each implementation round against fresh screenshots.

## Evidence

- Screenshots: Playwright captures (local Testing API + Next.js) of 16 routes at 1440×900 and 390×844 in light and dark, with seeded learner data (profile, plan, study workspace, lesson, reference, records). Extra captures for the Engineering Manager interview-only Coding Lab state and Security deep-link Progress view. Dev-only Next.js indicator ignored.
- Sources: `web/src/app/`, `web/src/components/`, `web/src/lib/career-profiles/`, `web/src/app/globals.css`, `web/src/app/tokens.css`.
- Dribbble MCP inspiration (patterns only, no assets or components copied):
  - [LMS Dashboard – Growly](https://dribbble.com/shots/26996873-LMS-Dashboard-Web-App-Design-Growly) — continue-where-you-left-off hero, compact progress.
  - [AI Skill Assessment & Gap Analysis App](https://dribbble.com/shots/27877228-AI-Skill-Assessment-Gap-Analysis-App) — gap-first summary with one next step and progressive detail.
  - [AI Study Notes App Redesign](https://dribbble.com/shots/27352488-AI-Study-Notes-App-Redesign-Smart-Revision-Learning-UI) — sectioned study workspace and rendered-first notes.
  - [Skillpath – E-Learning Mobile App](https://dribbble.com/shots/27703168-Skillpath-E-Learning-Mobile-App-UI-Design) — stepped learning path and per-track identity.
  - [AI Interview Coach – LMS Dashboard](https://dribbble.com/shots/27517386-AI-Voice-SaaS-App-AI-Interview-Coach-LMS-Dashboard-UI-UX) — focused session summary card.

## Score progression

| Round | Score | Outcome |
|---|---|---|
| Round 1 | 6.9 / 10 | 18 findings (5 P0): walls of content, ignored default profile/plan on Dashboard, Study workspace single-column dump, misaligned/overlapping action rows, internal jargon. |
| Round 2 | 8.3 / 10 | Core restructure landed; mobile PageHeader order regression, mobile table word-splitting, EM Coding Lab silent fallback, hidden scroll navigation, Study still one long column. |
| Round 3 | 8.9 / 10 | Layout/copy/action fixes; light-mode profile accent regression (`light-dark()`), Study right-rail dead space, mobile anchor offset and tab stack. |
| **Round 4** | **9.5 / 10 (PASS)** | Explicit light/dark accent tokens, sticky Study rail, single-row mobile Study nav with scroll-into-view, compact mobile Coding Lab selector, copy consistency. No P0/P1 findings. |

Cognitive load moved from 3 pass / 5 fail (round 1) to 7 pass / 1 soft fail. Nielsen heuristics moved from 25/40 to 37/40.

## Enhancements shipped

### Learner home and per-Career-Profile differentiation
- Added shared profile presentation metadata (`web/src/lib/career-profiles/presentation.ts`): icon, short orientation hook and dedicated accent tint per profile. Accents use non-semantic palette tokens (mint, sky, indigo, lime) with explicit light/dark values so danger/warning/success/info stay reserved for status. Measured icon contrast: 3.22–11.64:1.
- Added shared default resolvers (`web/src/lib/career-profiles/defaults.ts`) used by Career Profiles, Progress, Study, Coding Lab and Dashboard; the saved default profile/level is honoured and pinned first.
- Dashboard now shows a "Your learning track" next-step card (next plan item, continue studying, explore profile, switch track), hides the zero-stat wall until a report exists, and keeps one primary Start action.
- Coding Lab preselects the default Career Profile, keeps all eight track tabs reachable (wrapping tabs on desktop, compact select on mobile), filters by language and difficulty, opens one challenge workspace at a time with a challenge list/select, and shows an explicit "interview-only track" state with an interview CTA for Engineering Manager instead of silently falling back to .NET.
- New Interview got a stepper with chosen values (no premature checkmarks, 44px targets), compact profile cards (icon + hook; full description on selected), and one consistent stage CTA variant across breakpoints.
- Progress shows a wrapping/full-reach profile selector with icons, "Viewing a track / Back to your default profile" affordance, suggestions labelled "Suggested priorities", plain-language evidence, and a single empty-report statement.

### Readability and digestibility
- Career Profiles: picker cards reduced to icon + name + hook + state; metadata inside "Profile details"; category table of contents wraps with full labels; competencies are exclusive `<details>` accordions; per-skill evidence sits behind "Evidence details"; Hands-on practice collapses behind a summary.
- Study index: existing workspaces first with resume-first primary emphasis; create form collapsed unless prefilled; default profile preselected; mission/notes under "More options".
- Study workspace rebuilt as a two-column workspace at XL (left: Mission, Lessons, Resources; sticky right rail: Reference, Learning records, Notes). Mission rendered-first with Edit toggle; secondary sections collapsed disclosures with header actions; lesson prose is 15–16px capped at 68ch; one-win callout, source chips, follow-up and retrieval quiz grouped; sticky section nav with counts, active-section tracking (`aria-current="location"`) and auto-scroll into view on mobile.
- MarkdownView caps lesson prose, wraps tables in horizontal scroll containers, prevents mid-word table breaks, and keeps headers on one line.
- Settings privacy notice rendered as bullets; Monthly AI budget input shows a ₱ prefix; descriptions on Job Descriptions, Resume, Progress, Study and Settings rewritten as learner benefits.

### Button and action alignment
- PageHeader aligns actions to the title row on desktop and keeps H1 → description → actions order on mobile.
- Removed `tap-link` hitbox expansion from links that already have `min-h-11`, eliminating overlapping hit areas.
- Standardized action rows: Practice/Study are aligned outline buttons in one horizontal row in Suggested learning order and competency cards; Learning plan uses primary Practice for the next best action, outline Study, ghost Mark complete, full-width stack on mobile; Prep Brief question actions and Coding Lab feedback/attempt actions demoted to outline; role-level interview action promoted.
- Study resource/record deletes require inline two-step confirmation; lesson header stacks cleanly on mobile; pill targets are 44px.

### Copy and terminology
- Coding capability displays C# / Python plus a single status pill (no raw slugs or duplicate labels).
- Plain language: "Repeated N times", "What to do", "Why it helps", "Mastery 80/100", "No evidence yet", "manual updates".
- Standardized American "practice"; removed "Markdown" labels, "immutable versions" wording, duplicated empty-report copy and exposed version/rubric metadata from main page headers.
- Dashboard "Study" renamed "Study next topic" to distinguish from "Continue studying".

### Empty states and flow
- Interview History hides filter/search/sort when no interviews exist and stops duplicating the Start CTA.
- Job Descriptions and Resume hide "Show archived" when there is nothing active to archive.
- Coding Lab has explicit no-match and interview-only empty states with recovery actions; Study workspace sticky nav counts and quiz status; budget draft clears deterministically on save.

## Verification

- `npm test` — 82 files, 673 tests passed.
- `npx tsc --noEmit` — clean.
- `npm run lint` — clean.
- Playwright capture harness across all routes and themes.
- Production build — verified locally before deployment.
- Final independent reviewer verdict: **9.5 / 10, meets target**, no P0/P1 findings.

## Optional follow-up polish (non-blocking)

- Add a subtle right-edge fade/hint to horizontally scrollable Markdown code blocks and tables on mobile.
- Add a right-edge fade to the mobile Study section nav.
- Capture Prep Brief and Practice Drill article routes in future audit screenshot passes.
- Consider a fifth non-semantic accent tint if Security needs visual separation from .NET (currently distinct icon/hook suffice).
