# Design System — .NET AI Interview Coach

**Version:** 2.1.0 | **Status:** Approved for MVP implementation  
**Visual direction:** Fluent-inspired workspace | **Accent:** Microsoft Fluent 2 Blue

## 1. Product feel

A focused professional workspace for serious interview preparation. The UI should feel calm, direct, trustworthy, and technically capable. It is not a gamified quiz, social network, or generic chatbot.

## 2. Design principles

1. Clarity over decoration.
2. One primary action per logical area.
3. Calm, professional feedback; no exaggerated praise or shame.
4. Every score must be supported by evidence and an actionable next step.
5. Interview history is a first-class product feature.
6. Accessibility and responsive behavior are release requirements.
7. Keep the interface focused on a single user's workflow; do not design admin, team, or multi-tenant surfaces.

## 3. Source of truth

`design-tokens.json` is the source of truth for colors, typography, spacing, radius, layout, motion, and accessibility. Do not scatter arbitrary values in components. Use semantic tokens rather than raw palette values.

### Visual foundation
- Primary accent: `#0F6CBD`.
- Hover: `#115EA3`.
- Pressed: `#0C3B5E`.
- Selected background: `#EBF3FC`.
- Neutral grayscale surfaces; semantic success/warning/danger/info colors.
- Light and dark themes; System is default.
- Segoe UI / Segoe UI Variable / Arial for UI; Cascadia Code / Consolas for code.
- Avoid gradients, glassmorphism, heavy shadows, excessive card nesting, and decorative animation.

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
- Respect reduced motion and browser zoom.
- Provide text transcripts for spoken questions and answers where available.
- Never make voice the only interaction path.

## 10. Privacy cues

- Before first AI use, explain what data is sent to Google Gemini.
- Show microphone permission and active voice state clearly.
- State that the application stores text transcripts but does not retain audio recordings.
- Also disclose transient provider-side Live session state when session resumption is enabled.
- Keep data deletion actions clear and explicit.

## 11. Design acceptance checklist

- [ ] UI reads tokens from `design-tokens.json`.
- [ ] Fluent Blue is used consistently in light and dark themes.
- [ ] No unintended indigo primary remains in semantic tokens.
- [ ] All seven navigation destinations are represented.
- [ ] Interview workspace prioritizes the question and answer.
- [ ] Interview Mode hides scores and coaching until completion.
- [ ] Voice and text fallback states are clear.
- [ ] C# Monaco editor fits the workspace without overwhelming it.
- [ ] Mobile/tablet/desktop behavior is tested.
- [ ] WCAG 2.2 AA checks pass for primary flows.
