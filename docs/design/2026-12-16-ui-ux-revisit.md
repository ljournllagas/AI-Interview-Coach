# UI/UX Revisit - Stagecraft v4.0.0

**Date:** 16 December 2026 | **Status:** Implemented in the web app | **Design system:** `docs/DESIGN_SYSTEM.md` v4.0.0

## 1. Research: what was reviewed and what was kept

Only free patterns, typography and open-source primitives were used. Paid catalogues, premium
templates, stock assets and new runtime packages were deliberately skipped.

| Reference | Pattern worth borrowing | How it was integrated |
|---|---|---|
| [One Design](https://one.design/) | A dark, product-led first impression with warm/cool light and one framed tool moment | Ink studio rail; dark dashboard hero; larger editorial display scale |
| [Libraries.dev](https://libraries.dev/) | Floating tiles around a focused centre and a waveform/voice motif | Sign-in "stage still-life" of tilted mock cards; Progress signal strip |
| [BoardUI](https://www.boardui.com/) | Editorial sans headline on an airy light canvas, soft edge colour, bento cards | Paper `#F3F4EE` light canvas; 20px card radius; bento dashboard and insight grids |
| [affectUI](https://www.affectui.com/) | White space, restrained pill controls, crisp centred forms | Sign-in card, pill filters, calm form hierarchy |
| [HorizonX](https://horizonx.so/explore) | Rounded discovery cards and clear filter rails | Profile/status pills and rounded list rows in History and Progress |
| [Inspora](https://www.inspora.design/) | An editorial gallery rhythm with varied density | Mixed bento spans (stage, metrics, lists) instead of equal cards on every row |
| [Appllama](https://appllama.io/) | Cinematic dark first viewport with floating cards and one bright CTA | Dark stage hero, floating sign-in preview cards, single mint stage CTA per view |

### MCP connectivity check

- **Connected in this session:** the Dribbble MCP server exposes `search_shots`, `search_by_tag`
  and `get_shot`, returning shot metadata and inline preview images. It was used to revisit the
  two original interview-coach shots ([AI Voice SaaS App](https://dribbble.com/shots/27517386-AI-Voice-SaaS-App-AI-Interview-Coach-LMS-Dashboard-UI-UX),
  [IntervAI](https://dribbble.com/shots/27823907-IntervAI-AI-Powered-Interview-Dashboard-UI)) and search
  for voice/recording and bento references.
- **Hosted but not configured in this client:** BoardUI offers a public read-only Streamable HTTP
  endpoint at `https://www.boardui.com/mcp` (components, usage examples, theme); affectUI and
  Appllama document MCP/skill flows but require their accounts/plans for the paid tiers; One Design
  has an npm MCP add-on for its browser tools. None of these were installed because the app
  already owns its component layer (shadcn/Base UI + Tailwind), and ad-hoc component generation
  would add paid/registry coupling without improving the product.
- **Disposition:** use the connected Dribbble MCP for continued visual discovery; revisit
  BoardUI's read-only MCP if a future dashboard component audit needs a second catalogue. No new
  MCP server or dependency is required for this redesign.

## 2. Problem with the previous surface

The v3 Signal Studio look was coherent and accessible, but most screens read as a generic
shadcn-style dashboard: light sidebar + breadcrumb header, equal white cards on every row, a
static hero, four stacked setup cards, and dashed empty-state boxes. The product's strongest
idea - a rehearsal room for technical interviews - lived mostly in the logo and orb rather than
in the composition.

## 3. Stagecraft direction

- **Studio rail:** the navigation is an ink-dark room in both themes (expanded 256px, collapsed
  64px, tablet 64px, mobile drawer). The active destination is a rounded mint-lit pill with no
  one-sided border bars.
- **Lit stage:** `.stage-panel` is the one dark, dot-grid room in both themes. It hosts the
  dashboard welcome, the sign-in still-life, the New Interview session pass and the Progress
  latest-score card. Because the stage is always dark, its text, CTAs and signal overrides are
  explicit and accessible in both themes.
- **Editorial voice:** Bricolage Grotesque (free, SIL OFL, bundled through `next/font/google`)
  carries page titles, hero copy and numerals; Inter remains the UI/body face. No paid or
  externally hosted fonts were added.
- **Paper and ink:** light canvas `#F3F4EE`, white surfaces, ink `#0A1512`; dark canvas `#060B09`,
  surfaces `#0B1310`/`#101B17`. Controls use 12px radius, cards 20px, dialogs 24px. Signal Mint
  remains the single saturated accent. `docs/design-tokens.json` is the source of truth and
  `web/src/app/tokens.css` is regenerated from it.
- **Bento over card stacks:**
  - **Sign-in:** dark stage with a large "Rehearse the interview before it counts." statement,
    floating interview/report/focus cards, and compact stage card on mobile; the form lives in a
    crisp lit card with Google sign-in and privacy note.
  - **Dashboard:** dark stage hero, compact setup checklist, three stat tiles, recent interviews
    and a side column for focus and budget. Two-column bento activates at 1280px so 1024px does
    not squeeze.
  - **New Interview:** one booking sheet with meaningful 01-04 steps and Required/Optional tags,
    plus an ink "Your session" pass showing the live summary, coverage chips, budget note and
    the Review & start action. Below 1280px the pass moves under the sheet and the existing sticky
    mobile action bar stays available.
  - **Progress & Insights:** dark latest-score stage with metric, band, delta, signal strip and
    provenance; dimension breakdown, gaps, recent reports, recommendations and the collapsed
    skill catalogue follow in a clear weakest-first order with a Practice next action.
  - **Shared surfaces:** rounded paper cards, pill filters, larger editorial page headers,
    dotted empty-state canvases with one clear action, and a branded 404.
- **Motion:** the existing breathing signal motif remains the only ambient motion; the sign-in
  still-life adds one slow float that is disabled under `prefers-reduced-motion`. Page content
  remains visible by default.

## 4. Responsive and accessibility contract

- Breakpoints checked: 320, 390, 768, 1024, 1280 and 1440px width; light and dark.
- 1024px keeps the full studio rail but stacks bento/booking columns; 1280px enables the sticky
  session pass and two-column dashboard/progress layouts; below 1280px the bottom action bar keeps
  the primary form action reachable.
- All seven destinations remain in the same order with `aria-current="page"`; skip link, focus
  rings, drawer focus trap, reduced motion, explicit status text, form labels and budget/consent
  honesty are preserved.
- Focused inputs, disabled states, hover, loading, empty and error states remain styled through
  semantic tokens; no new dependency or paid resource was introduced.

## 5. Refinement after independent review

A first independent UI/UX pass scored the build 8.6/10 and named nine material gaps. Every one
was addressed before the final pass:

- **Token closure:** stage card/danger/warning colours moved into `design-tokens.json`
  (`color.palette.stage`) and are mapped to `stage-*` utilities; the stage error banner uses
  `.stage-alert`; TSX has zero raw stage hex values. Numeric radius literals were removed across
  the web source in favour of `rounded-field`, `rounded-tile`, `rounded-panel`, `rounded-modal`
  (12/16/20/24px from tokens). UI micro-labels are at least 12px; no sub-12px text or numeric
  arbitrary font sizes remain in TSX.
- **`ScoreRing` stage tone:** the ring now accepts `tone="stage"` and uses the ink-stage surface,
  white number and neutral caption; on `/signin` its computed inner disc is `rgb(13, 29, 24)` in
  both themes, while the studio rail overrides the signal variables to bright mint/cyan.
- **Report section bar:** the tablet bar is a single non-wrapping, horizontally scrollable row
  with no extra label; at 1024px its rendered height is 56px, it does not scroll horizontally, and
  jumping to Dimensions leaves the section heading at y=128 against a nav bottom of y=121.
- **320px header:** `/interviews/new` uses the short title "New"; the header title no longer
  overflows its 96px slot.
- **Dashboard composition:** the stat tiles are 1 column below `sm`, 2 columns from `sm` to `xl`
  (with the third tile spanning both columns) and 3 columns at `xl`+; recent rows keep the score
  beside the title on phones and put status/date on a second compact row.
- **Consent pending state:** the submit buttons only show the spinner / "Preparing..." after the
  consent dialog resolves; while the dialog waits, nothing pretends to be submitting.
- **Sign-in clearance:** the stage still-life is `max-w-[42rem]`; side tiles appear only at
  `min-[1400px]` and clear the central card at 1440px (about 8px between rotated bounds in the
  narrowest direction, with no text overflow or out-of-card text). Below 1400px only the central
  interview card is shown.
- **Touch targets:** inputs, selects and the smallest button size are 44px high (measured at
  390px Settings: input 44px, buttons 44px); mobile submit-bar `aria-describedby` points to an
  adjacent screen-reader-only description inside the bar.

A second independent pass scored 8.7/10 and named eight further gaps, all fixed:

- **Sign-in still-life:** the report-preview tile is `w-40` with a 48px ring and a 78px text column;
  the stage still-life is `max-w-[42rem]`, side tiles show at `min-[1400px]`, and live measurement
  confirms no text overflow or out-of-card text in any tile, with positive clearance to the
  central card. Below 1400px only the central card renders.
- **Progress density:** the top grid is `items-start`, so "Recent reports" hugs its two rows
  instead of stretching to gap-card height; the score stage now shows a real previous-vs-latest
  comparison bar block instead of a tall decorative waveform placeholder; the orb hides below
  `sm` so the score label stays on one line at 320px, and the parenthetical delta stays together
  with non-breaking spaces.
- **State-aware copy:** Dashboard's AI Consent prompt asks to "confirm your consent" once
  interviews exist; Progress learning recommendations say "No activities generated from your
  reports yet" when completed reports exist; Settings Privacy explains the consent state and no
  longer repeats the notice's provider/audio sentence.
- **Wraps and focus:** the Latest Score date keeps its separator with non-breaking spaces,
  interview titles use `text-pretty`, sign-in highlight labels are shorter so they fit at 1024px,
  and buttons no longer transition `box-shadow`, so the focus ring is fully painted on the first
  Tab frame (verified immediate vs after 260ms computed styles are identical).
- **Elevation tokens:** card/action/stage shadows moved into `design-tokens.json` (`floating`,
  `action`, `stageAction`, `dangerAction`, `stageCard`, `stagePanel`); raw-rgba inline shadows
  were removed from TSX, and stage text uses mapped `text-stage-*` colours instead of raw palette
  references.

A third independent pass scored 9.2/10 and named three remaining defects plus one polish note; all four
were fixed:

- **Dashboard stat span:** `StatCard` now applies layout classes to the grid item (an outer wrapper)
  instead of the inner card, so the third tile spans both columns at 768 and 1024px (measured 640px
  and 688px wide respectively, no empty grid cell).
- **Consent focus restoration:** the form remembers the invoking submit button and returns focus
  to it after the submission settles without navigation; Cancel and Escape both restore focus to
  the enabled "Review & start" button in the sticky bar, verified live.
- **Rail tooltips:** icon-only links in the tablet rail, collapsed sidebar, collapsed brand mark and
  the collapse/expand control expose CSS `::after` tooltips from `data-tooltip` on hover and
  keyboard `:focus-visible` (no extra DOM text, accessible name remains `aria-label`). Verified at
  768px and collapsed 1440px; the tooltip is 12px text on the ink stage card.
- **Settings at 1024px:** the theme card grid stacks to one full-width card per option at `lg`
  (430px wide inside the content card, hint text single-line) and returns to three columns at `xl`.

A fourth independent pass scored 9.1/10 and found five final gaps, all addressed:

- **Compact score ring:** `ScoreRing` omits the caption below 90px, so the 48px sign-in ring shows
  only "7.5" inside its inner disc with no arc collision; the ring's inner surface is stage ink in
  both themes.
- **Progress stage balance:** the score stage is `self-start` and its comparison box no longer
  stretches, so at 1440 it hugs its real content (521px vs the 650px dimension card) instead of
  holding ~90px of blank space inside the card.
- **Collapsed rail without hydration flash:** the sidebar preference is now written to a
  `sidebar-collapsed` cookie and read by the server `(app)/layout.tsx`, passed to `Sidebar` as
  `initialCollapsed`. Verified SSR HTML already contains `data-collapsed="true"` on reload while
  the cookie is set, and the existing localStorage preference migrates to the cookie.
- **Copy and privacy scope:** New Interview now correctly says .NET text interviews can include a
  C# coding exercise with static review (consistent with "submitted code" in the AI notice and
  Phase 3); `/privacy` is titled "Privacy & data use" with "AI Consent" as its section heading;
  the Voice consent Accept action is an outline button so the Privacy card has one solid primary
  per logical area.

A fifth independent pass scored 9.2/10 with three low-severity notes (no high/medium defects):

- **Collapsed rail target size:** collapsed sidebar nav now uses `p-2` with `min-w-11` links, so
  every icon link is at least 44×44px (measured 48×44 at 1440).
- **New Interview target grid:** a dedicated `.target-level-grid` rule keeps one column below
  640px, two columns from 640-1399px and three columns at 1400px+, so 1280px cards stay wide
  enough for single-line hints while 1400/1440px use the full sheet width without an orphaned
  third row.
- **Brand tooltip collision:** removed the tooltip from the collapsed brand tile (it keeps its
  accessible `aria-label`); nav links and the expand control keep their focus-visible tooltips.

A sixth independent pass scored 9.3/10 with one responsive defect remaining: the arbitrary
`min-[1400px]:grid-cols-3` utility lost the cascade to `sm:grid-cols-2`, leaving Target level at
two columns on 1440px. The dedicated `.target-level-grid` CSS rule now controls that grid
explicitly (1 column <640, 2 columns 640-1399, 3 columns ≥1400); verified at 1280, 1399, 1400 and
1440.

## 6. Verification

- `artifacts/ui-v4/final/`: refreshed captures at 1440, 1280, 1024, 768, 390 and 320 in light/dark
  (plus full-page 320/390/1440 views).
- `artifacts/ui-v4/overflow.json` and `overflow-extra.json`: zero horizontal overflow across
  routes, themes and widths from 320 to 1440.
- `artifacts/ui-v4/axe.json`: zero WCAG A/AA/22AA/best-practice violations across 48 runs
  (sign-in + 11 routes × 1440/390 × light/dark).
- `artifacts/ui-v4/independent-review.md`: independent reviewer reports.
- `web/`: `npm test` (62 files, 479 tests), `npx tsc --noEmit`, `npm run lint`, and
  `npm run build` all pass.
- Latest live checks: sign-in ring shows "7.5" with no caption overlap; Progress stage 521px
  against 650px dimension card (hugs content); collapsed cookie in SSR HTML; consent Cancel/Escape
  returns focus to the invoking 48px submit; Target-level cards are 2 columns at 1280/1399 and
  3 columns at 1400/1440 (222px, 3+2 rows, no orphan); collapsed nav target 48×44.
- **Independent verdict:** after M1 was fixed and re-verified, the final specialist UI/UX pass
  scored **9.50/10 — bar met**, with no material findings remaining. Full history and evidence:
  `artifacts/ui-v4/independent-review.md`.
