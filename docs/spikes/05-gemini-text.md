# Spike 05 — Gemini text

**Requirement:** R7

## Pass criteria

> Spike: Gemini text. Using the paid key, a test runs one structured-output call per text
> alias, `gemini.text.economy` and `gemini.text.reasoning`. Each returns schema-valid JSON
> along with usage metadata. The chosen model IDs are recorded, and the ledger rate card is
> checked against current Gemini pricing.

## Result: PASS (2026-12-12)

## Measured

- `gemini.text.economy`: schema-valid JSON with usage metadata (`gemini-3.5-flash-lite`, promptTokenCount 6, candidatesTokenCount 9, about 1 s)
- `gemini.text.reasoning`: schema-valid JSON with usage metadata (`gemini-4-hydrogen`, promptTokenCount 189, candidatesTokenCount 22, about 4 s)
- Rate card checked against current Gemini pricing: yes, paid Standard tier on 2026-12-12

## Choices

- `Gemini__EconomyModelId`: `gemini-3.5-flash-lite` (stable; $0.30 in / $2.50 out per 1M tokens)
- `Gemini__ReasoningModelId`: `gemini-4-hydrogen` (no stability label on the models page; $1.50 in / $7.50 out per 1M tokens)
- `Gemini__ApiVersion`: `v1beta`
- `Gemini__RateCard__Version`: `2026-12-12`, with the rates above
- Rejected: `gemini-3.8-flash`. It failed 2 of 3 calls (and one full spike run) with 503 "This model is currently experiencing high demand", took 27–41 s for a one-line reply, and its price doubles on 2027-01-01.

## Notes

Prerequisites: `docs/setup/foundation-setup.md` items 6 and 9. The chosen model IDs and rate
card become Worker vars after this spike (R1 item 9) and, when they fix a choice, a new row in
`docs/DECISION_LOG.md` (R2).
