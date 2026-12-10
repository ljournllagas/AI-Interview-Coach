# Phase 1 — Decomposition

**Tier:** Decompose · **Branch:** phase-1-decomposition (from main)

Phase 1 of `docs/ROADMAP.md`, delivered as an end-to-end text Interview, split into six pieces. Each piece re-enters `/speccing` on its own, gets its own triage, and branches from `main` once this doc has merged there. Product and domain context: `docs/` (spec pack v2.2.0), `GLOSSARY.md`, `docs/DECISION_LOG.md` (D-001 to D-049) and `docs/adr/`.

## Pieces

| # | Piece | Contains | Depends on |
|---|---|---|---|
| 1 | **Foundation** | Phase 0 spikes for hosting, auth, DB, R2 and Gemini text (.NET 10 on Cloudflare Containers, Next.js adapter, Worker routing, Neon pooled connection, R2 presigned upload, Gemini structured output, OIDC cookie surviving a restart). Solution and Next.js skeleton, design tokens, app shell, Google OIDC allowlist, Settings, AI consent, Developer Profile, baseline EF schema and migrations, Gemini provider adapter that records every call in the AI usage ledger, CI and the production deploy workflow. | — |
| 2 | **Career Profiles + seed content** | Versioned Career Profile, competency, Rubric and blueprint model with publication-time validation. Seed content for `dotnet-backend-engineer` and `ai-engineer`: competency keys, skills, mappings, scoring anchors, level expectations, question blueprints. Read-only Career Profile API. | 1 |
| 3 | **Documents** | JD paste, versioning and archiving. Resume upload to R2, local PDF/DOCX extraction, Gemini semantic analysis, editable analysis, copy-on-write corrections, cached by hash. | 1 |
| 4 | **Interview setup + text turn loop** | New Interview screen, plan generation from the Career Profile snapshot, budget reservation and monthly cap, the Interview lifecycle (Paused, Interrupted, Expired, Ended, Abandoned), Duration handling, and the text turn loop with no Directives yet. | 1, 2; 3 optional |
| 5 | **Evaluation + report + Directives** | Hidden per-answer evaluation running in parallel, Directives with a one-turn lag, the Rubric-scored report including partial coverage, report retry. | 4 |
| 6 | **History + deletion** | Interview history, transcript and report viewing, Comparable Interviews trend in the report, deleting an Interview, JD, resume or all data, with R2 deletion-ledger tombstones. | 5 |

Build order: 1 → 2 → 3 → 4 → 5 → 6. Piece 3 doesn't depend on piece 2, so the two can swap if piece 2's seed review stalls.

## Decisions

- Phase 1 is split into the six pieces above, in that order. (user)
- Phase 0 spikes, except Gemini Live, are piece 1's first requirements. Live spikes wait for Phase 2 (voice). (user)
- If a spike fails, piece 1 stops, records the evidence, and the alternative is decided with the user as a new DECISION_LOG row. There is no pre-agreed fallback. (user)
- The AI usage ledger lands in piece 1, so every Gemini call is recorded from day one. Reservations and the monthly cap land in piece 4. (user)
- Piece 4 ships the turn loop without Directives; piece 5 adds evaluation and Directives. (user)
- Proficiency, the skill catalogue, Discovered Skills, learning recommendations and Progress & Insights stay in Phase 3. (user)
- Seed content is drafted by Claude during piece 2's spec and reviewed by the user before that spec is approved (D-036). (user)
- This doc and the grilling outputs merge to `main` straight away. Each piece branches from `main` and targets `main`. (user)

## Out of scope for Phase 1

Voice, Gemini Live and Live spikes (Phase 2). Monaco and code review (Phase 3). Proficiency and Progress & Insights (Phase 3). Backup workflow and restore drill (Phase 4).
