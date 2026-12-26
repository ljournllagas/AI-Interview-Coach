# Cost Model and Budget Controls

**Currency:** PHP planning estimates | **Reference date:** 10 December 2026

## 1. Separate infrastructure and AI budgets

The chosen ₱500–₱1,000 monthly ceiling applies to Gemini API usage. It does not cap Cloudflare, Neon, R2, domain, or GitHub costs. Show AI spend and infrastructure estimates separately in documentation/settings.

## 2. Infrastructure baseline

| Service | Current published pricing reference | Planning guidance |
|---|---|---|
| Cloudflare Workers Free | $0; 100,000 requests/day, 10 ms CPU per request, 3 MB gzipped Worker | Hosts Next.js and proxies the API (D-050); move to Workers Paid ($5/month) only if the CPU limit bites |
| Google Cloud Run | Monthly free allowance (published: 180,000 vCPU-seconds, 360,000 GiB-seconds, 2 million requests); Cloud Build and Artifact Registry (0.5 GB) free allowances | Scale to zero, max 1 instance; likely $0 for one user. Verify the allowance applies in `asia-southeast1` at setup; a US$1 budget alert catches overages |
| Cloudflare R2 Standard | 10 GB-month and request allowances included; egress free | Likely $0 at MVP scale; standard storage rate for new subscriptions changes to $0.0185/GB-month on Jan 1, 2027 |
| Neon Free | 100 CU-hours/project/month, 1 GB storage, 5 GB egress | Start Free if usage fits; scale to Launch only when necessary |
| Neon Launch | $0.106/CU-hour and $0.35/GB-month | Usage-based; published typical spend is about $15/month for an intermittent 1 GB workload, not a guaranteed bill |
| GitHub Actions | Depends on repository plan/minutes | Weekly backup and CI may fit included minutes; check account allowance |

Hosting is planned at $0: Workers Free plus Cloud Run's free allowance. If Workers Paid becomes necessary, its $5 base is approximately ₱293/month at a planning exchange assumption of ₱58.50 per USD. Neon may be $0 at Free-plan usage or usage-based on Launch. Domain cost is separate and depends on registrar/TLD. These are estimates, not quotes.

## 3. Gemini Live published rate example

The current Gemini pricing page lists the Gemini 3.8 Live Standard paid rates as:
- Audio input: $0.005 per minute (or token-based rate).
- Audio output: $0.018 per minute (or token-based rate).
- Text input: $0.75 per million tokens.
- Text output: $4.50 per million tokens.

Exact model ID, pricing tier, and availability must be confirmed in the actual Google AI Studio project before production. Provider pricing changes; update the rate card in configuration.

### Illustrative audio-only estimate

Assume an interview has 70% candidate speaking time, 25% interviewer speaking time, and 5% silence. Audio estimate:

`input_minutes × $0.005 + output_minutes × $0.018`

| Wall-clock interview duration | Input audio | Output audio | Estimated audio cost/session | PHP at ₱58.50/USD |
|---:|---:|---:|---:|---:|
| 30 min | 21 min | 7.5 min | $0.24 | ₱14 |
| 60 min | 42 min | 15 min | $0.48 | ₱28 |
| 120 min | 84 min | 30 min | $0.96 | ₱56 |

For ten sessions/month, the simplified audio-only estimate is roughly ₱140 / ₱281 / ₱562 respectively, before text tokens, context accumulation, evaluation, document analysis, and any model-specific thinking tokens.

**Important:** This is not a complete invoice estimate. Live API billing also accounts for context and token usage; context may accumulate across turns. Use returned usage metadata to reconcile actual costs. The 120-minute estimate is not a promise that ten maximum-length sessions fit the cap.

## 4. Text model costs

The current Gemini 3.8 Flash Standard price is listed as $0.75/M input and $4.50/M output tokens. The lower-cost Flash-Lite family is substantially cheaper for routine tasks. Use economy models for document semantics and routine normalization; reserve stronger models for interview plan, answer evaluation, code review, and final report. Do not run a second model pass on every answer unless confidence/quality tests justify it.

A design round (D-163) makes at most 20 turn calls, their evaluations, one report call and one design check call. The design check counts in the monthly budget but not in the reconciled cost of the Interview, so the cost shown for an Interview is low by that one call. The grading check of the design check adds 72 calls for each run. These costs are not measured: both runs were waived.

## 5. Budget enforcement algorithm

- Budget period begins at 00:00 Asia/Manila on the first calendar day of the month.
- User can configure ceiling from ₱500 to ₱1,000.
- Warn at 80% of `(used + reserved)`.
- Before starting an interview, reserve a conservative amount based on maximum configured duration and current model rate card.
- If reserve cannot be made, block session start and explain remaining budget.
- Keep active-session reservation protected; do not let unrelated calls consume it.
- After each provider response, record usage metadata and reconcile estimate vs actual.
- Release unused reservation at session completion or expiry.
- At 100%, block new AI operations. For an active session, finish current turn if covered by reservation; otherwise persist state and pause gracefully.
- Apply idempotency keys to avoid duplicate reservations and duplicate ledger rows.
- Add provider-side quotas and billing alerts as a second line of defense.

The application cap is an estimate-based guard. Provider billing can lag, rates can change, and usage metadata may not map perfectly to invoice rounding. Do not represent it as a guaranteed provider-level hard bill cap.

## 6. Cost optimization priorities

1. Keep Live voice sessions at the duration actually needed; avoid leaving microphone/session open during long breaks.
2. Use concise rolling summaries and context compression, but preserve key technical evidence.
3. Use cheaper model for document extraction and simple formatting.
4. Use stronger model for evaluations and technical reasoning only.
5. Cache document semantic analysis by file hash and prompt/model version.
6. Avoid repeated full transcript evaluation; evaluate per answer with compact context, then create one final synthesis.
7. Do not add Redis, queues, a separate worker, or a vector database in MVP.
8. Use text mode when the user wants to conserve the AI budget.
9. Text turn prompts cap historical questions at 500 characters and answers at 800 characters, share a 2,500-character document-analysis budget, and keep the newest answer in full; the report prompt stays untrimmed.
10. The voice client sends microphone frames only while RMS is above 0.012 or within a 2000 ms hold after speech, and stops sending while the browser tab is hidden, reducing Live audio input tokens.
11. Prompt versions bump with the wording changes (`voice-live-2`, `interview-turn-3`, `answer-eval-2`, `report-2`) so stored traces stay accurate.

## 7. Monthly review

Review actual Gemini usage per operation, cost per interview, average audio input/output minutes, Neon CU-hours, Cloud Run vCPU-seconds/GiB-seconds, R2 storage, and backup success. Adjust budget reservations based on measured P50/P90 costs after the first 10–20 interviews.
