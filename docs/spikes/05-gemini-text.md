# Spike 05 — Gemini text

**Requirement:** R7

## Pass criteria

> Spike: Gemini text. Using the paid key, a test runs one structured-output call per text
> alias, `gemini.text.economy` and `gemini.text.reasoning`. Each returns schema-valid JSON
> along with usage metadata. The chosen model IDs are recorded, and the ledger rate card is
> checked against current Gemini pricing.

## Result: PENDING

## Measured

- `gemini.text.economy`: schema-valid JSON with usage metadata — pending
- `gemini.text.reasoning`: schema-valid JSON with usage metadata — pending
- Rate card checked against current Gemini pricing — pending

## Choices

- `Gemini__EconomyModelId`: pending
- `Gemini__ReasoningModelId`: pending
- `Gemini__ApiVersion`: `v1beta` (planned)
- `Gemini__RateCard__Version` and per-model input/output rates: pending

## Notes

Prerequisites: `docs/setup/foundation-setup.md` items 6 and 9. The chosen model IDs and rate
card become Worker vars after this spike (R1 item 9) and, when they fix a choice, a new row in
`docs/DECISION_LOG.md` (R2).
