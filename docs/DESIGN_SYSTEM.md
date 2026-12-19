# Design System — .NET AI Interview Coach

**Version:** 4.0.0 | **Status:** Approved for MVP implementation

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

Primary navigation:

1. **Dashboard** — quick start, recent interviews, current progress, recommendations.
2. **New Interview** — configure and launch a session.
3. **Interview History** — chronological completed/interrupted sessions and reports.
4. **Job Descriptions** — create, edit, archive, reuse.
5. **Resume** — upload, version, inspect extracted text.
6. **Progress & Insights** — skill proficiency, trends, recurring gaps, learning recommendations.
7. **Settings** — profile, appearance, voice, privacy/consent, AI budget, account access information.

No user management, invitations, role management, team settings, or admin dashboard.

## 5. App shell

- Ink studio rail: 256px expanded / 64px collapsed, with a rounded pill active state and the `Signal` brand tile. Icon-only links (tablet rail, collapsed sidebar, collapsed brand) show a CSS tooltip on hover and `:focus-visible` built from `data-tooltip`, while keeping `aria-label` as the accessible name. In dark mode the rail is the same ink room as the canvas, separated by a hairline.
- Header: 64px, translucent, with the "Studio / page" breadcrumb on desktop and compact page title on mobile.
- Main content max width: 1280px with 16px mobile, 24px tablet and 40px desktop horizontal padding; interview workspace may use wider layout.
- Desktop (1024-1279px): persistent rail, single-column task and insight grids where two columns would crowd; two-column grids only from 1280px.
- Tablet (640-1023px): 64px icon rail, flexible one-column flows, bottom action bars for long forms.
- Mobile (<640px): dismissible ink drawer, compact header, single-column flows, safe-area bottom action bars.
- Preserve page context and ensure the active task remains obvious.

## 6. Core screens

### Dashboard
- Primary Start Interview action.
- Continue/reuse recent JD.
- Recent interview sessions.
- Latest comparable performance summary.
- A short list of priority skill gaps/recommendations.
- Avoid dense charts in MVP.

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

### Interview workspace
- Keep active question, answer area, timer, and controls visually distinct.
- Show one active question at a time.
- Adaptive interviews should not imply a fixed question count.
- Text mode: answer composer, submit, draft preservation.
- Voice mode: microphone permission, visible live state, mute/pause/end, live transcript, AI speaking state, reconnect state.
- Show 90-minute warning and 120-minute maximum.
- Interview Mode must not display scores or evaluation coaching.
- Voice must never be the only path; allow text fallback.
- Monaco Editor appears only when a coding exercise is active; use C# syntax highlighting.

### Interview results
- Overall score and five dimensions.
- Evidence-backed strengths and priority improvements.
- Per-question review with original answer/transcript, evaluation, evidence, and improved answer.
- Separate technical feedback from grammar/communication feedback.
- Voice delivery observations only when measurable.
- Recommended learning actions.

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
- Show recurring strengths/gaps and recommendations.
- Avoid implying that a score predicts hiring outcomes.

### Settings
- Theme: Light / Dark / System.
- Profile and interview preferences.
- Voice preferences.
- Privacy notice and AI consent state.
- AI monthly budget and usage.
- Data deletion controls.

## 7. Component rules

### Buttons
- Primary, Secondary, Subtle, Destructive variants.
- Primary reserved for the key action.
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

- Before first AI use, explain what data is sent to Google Gemini.
- Show microphone permission and active voice state clearly.
- State that the application stores text transcripts but does not retain audio recordings.
- Also disclose transient provider-side Live session state when session resumption is enabled.
- Keep data deletion actions clear and explicit.

## 11. Design acceptance checklist

- [ ] UI reads tokens from `design-tokens.json`.
- [ ] Signal Mint is used consistently in light and dark themes.
- [ ] No Fluent Blue (`#0F6CBD`) remains in tokens or components.
- [ ] Signal motif is decorative only, `aria-hidden`, and static under reduced motion.
- [ ] All seven navigation destinations are represented.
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

