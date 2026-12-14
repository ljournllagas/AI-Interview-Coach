# Design System — .NET AI Interview Coach

**Version:** 3.0.0 | **Status:** Approved for MVP implementation  
**Visual direction:** Signal Studio — a rehearsal-room console | **Accent:** Signal Mint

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
- Waveform gradients: `--wave-from`/`--wave-to` — `mint-600 → cyan-600` in light, `mint-500 → cyan-300` in dark.
- Success is a forest green (`#276B2B` / `#5BE58C`), deliberately a full step away from the teal primary so a status pill never reads as a button.
- Palette: warm-green-tinted neutrals — paper `#F1F5F1` in light, near-black `#060A09` in dark.
- Light and dark themes; System is default.
- Inter for UI; Space Grotesk for headings, metric numerals, and the brand mark; Cascadia Code / Consolas for code.
- Gradient and glow are allowed only through the named surfaces: `.studio-panel`, `.studio-rule`, `.signal-text`, `.halo`, `.wave-bar`, `.brand-mark`, `.studio-hero-grid`, `.hero-aura`, `.studio-page-glow`, and the `signal` tokens. Do not hand-roll new gradients in components.
- Primary buttons use the solid accent in light and the mint→cyan gradient with near-black text in dark.
- Radius: controls 10px, cards 14px, dialogs 18px, pills fully round.
- Solid accent fills are reserved for primary CTAs — one per screen. Status is text + dot + a 10% tint, never a solid fill.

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

- Collapsible sidebar: 256px expanded / 64px collapsed.
- Header: 56px.
- Main content max width: 1200px; interview workspace may use wider layout.
- Desktop: persistent sidebar.
- Tablet: sidebar may default collapsed.
- Mobile: dismissible drawer, compact header, single-column flows.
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
- Career profile selector, showing the two active MVP profiles: .NET Backend Engineer and AI Engineer.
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
- Standard field height 40px minimum; text areas at least 96px.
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

- Mobile: single column, 16px horizontal content padding, touch-first controls.
- Tablet: compact navigation, flexible columns.
- Desktop: full workspace and persistent navigation.
- Voice controls remain reachable with the mobile keyboard open.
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

The visual language was extracted (not copied) from two Dribbble shots:

- **Vox Mode — AI Interview Coach LMS Dashboard** by Rakibul Ism
  <https://dribbble.com/shots/27517386-AI-Voice-SaaS-App-AI-Interview-Coach-LMS-Dashboard-UI-UX>
  Extracted: near-black console surface, one mint accent with a cyan partner, the lit
  waveform orb behind the live question, oversized metric numerals with a signal strip,
  a persistent right-hand performance rail, and pill chips for rubric facets.
- **AI Interview Coach — Mock Interview & Speech Analytics** by NICKELFOX
  <https://dribbble.com/shots/27865301-AI-Interview-Coach-Mock-Interview-Speech-Analytics-App>
  Extracted: bold display type against the dark canvas, the waveform as a brand motif
  (including the logo mark), neon-outlined selectable tiles, and a single bright CTA per view.

What was deliberately **not** taken: the always-dark-only canvas (this product still
supports light and dark), the voice-recording controls, and the facial-expression panel —
none of those exist in this MVP.

