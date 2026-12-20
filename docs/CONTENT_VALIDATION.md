# Curated Study Resources and Interview Prep Bank Validation

**Date:** 2026-12-20

This report records the coverage and source validation for the two curated content catalogs that ship with AI Interview Coach. Both catalogs target the latest published version of every Career Profile (8 profiles, 174 competencies).

## Curated study resources

**Location:** `src/InterviewCoach.Infrastructure/Study/study-resources/<profileKey>.json` (embedded into the API assembly for workspace seeding).

Each file has shape:

```json
{
  "profileKey": "dotnet-backend-engineer",
  "profileVersion": 3,
  "competencies": {
    "<competency key>": [
      {
        "kind": "knowledge",
        "title": "Resource title",
        "url": "https://...",
        "notes": "Short accurate description used as the workspace resource notes."
      }
    ]
  }
}
```

Curated by separate per-profile resource-curation subagents. Every URL was checked with a live HTTP GET (redirects followed, browser User-Agent); all resources use authoritative official/standards and primary community sources. The catalog contains 516 `knowledge` and 9 `community` resources (1 in Platform & Site Reliability Engineer, 8 in Security Engineer — authoritative OWASP, OpenSSF, Sigma, Cloud Custodian and Principles of Chaos sources).

| Profile | Version | Competencies | Resources | Unique URLs | Minimum per competency |
|---|---:|---:|---:|---:|---:|
| .NET Backend Engineer | 3 | 19 | 59 | 58 | 3 |
| AI Engineer | 2 | 22 | 66 | 66 | 3 |
| Cloud & Solutions Architect | 6 | 22 | 66 | 66 | 3 |
| Data Engineer | 6 | 22 | 66 | 66 | 3 |
| Engineering Manager | 6 | 23 | 70 | 70 | 3 |
| ML & AI Platform Engineer | 6 | 22 | 66 | 66 | 3 |
| Platform & Site Reliability Engineer | 6 | 22 | 66 | 66 | 3 |
| Security Engineer | 6 | 22 | 66 | 66 | 3 |
| **Total** | | **174** | **525** | **489** | **>=2 required** |

- Coverage gate: **passed** — every latest-published competency has 3+ resources (hard gate was >=1, preferred >=2); no profile/competency gap.
- Link liveness: final independent sweep of all **489 unique URLs** returned HTTP **200** (0 failures) with real page content confirmed on the two remediated entries: the login-walled IIBA elicitation URL in `data.stakeholder-delivery` was replaced with Atlassian's publicly reachable "What is Requirements Gathering?" page, and the soft-404 Hugging Face PEFT `conceptual_guides/lora` URL in `ml.deep-learning` was replaced with the working `/main/en/conceptual_guides/lora` LoRA guide.
- The one intentionally shared URL is Microsoft Learn's "Choose an Azure compute service" for `.NET Backend Engineer` `dotnet.cloud-deployment` and `dotnet.azure-services`; every other URL is unique within a profile.
- Automated gate: `tests/InterviewCoach.UnitTests/Study/StudyResourceCatalogTests.cs` checks latest-version profile/key coverage, >=2 resources per competency, allowed kind, bounded non-empty title/notes, valid absolute http/https URL and no duplicate URL within a competency.

## Interview prep bank

**Location:** `content/interview-prep/<profileKey>.json`.

Each file has shape:

```json
{
  "profileKey": "dotnet-backend-engineer",
  "profileVersion": 3,
  "items": [
    {
      "id": "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
      "competencyKey": "dotnet.csharp-type-system",
      "level": "junior",
      "question": "Interview question.",
      "modelAnswer": "Accurate model answer.",
      "rubricSignal": "Rubric dimension(s) and observable evidence.",
      "source": {
        "title": "Authoritative page title",
        "publisher": "Publisher",
        "url": "https://..."
      }
    }
  ]
}
```

Separate per-profile author subagents produced one question for every competency at each of `junior`, `mid` and `senior`, using the profile's descriptions, level expectations, scenario seeds and rubric dimension names. Then separate per-profile validation subagents independently checked **every** item against its cited source page (grouped by URL), verified live HTTP 200 with redirects followed, checked level fit and rubric signal, and fixed or replaced unsupported content in place.

| Profile | Version | Competencies | Items | Items per level | Unique source URLs | Validation fixes |
|---|---:|---:|---:|---:|---:|---:|
| .NET Backend Engineer | 3 | 19 | 57 | 19 / 19 / 19 | 57 | 7 |
| AI Engineer | 2 | 22 | 66 | 22 / 22 / 22 | 61 | 3 |
| Cloud & Solutions Architect | 6 | 22 | 66 | 22 / 22 / 22 | 66 | 1 |
| Data Engineer | 6 | 22 | 66 | 22 / 22 / 22 | 63 | 10 |
| Engineering Manager | 6 | 23 | 69 | 23 / 23 / 23 | 66 | 17 |
| ML & AI Platform Engineer | 6 | 22 | 66 | 22 / 22 / 22 | 63 | 5 |
| Platform & Site Reliability Engineer | 6 | 22 | 66 | 22 / 22 / 22 | 66 | 10 |
| Security Engineer | 6 | 22 | 66 | 22 / 22 / 22 | 66 | 8 |
| **Total** | | **174** | **522** | **174 / 174 / 174** | **455** | **61** |

- Coverage gate: **passed** — 522 items, exactly one validated item per competency x level (174 cells per level), no missing or unknown competency/level cells.
- Validation gate: **passed** — every item was independently checked against its cited page and authoritative source; **0 items dropped** (every cell was fixable in place) and **61 items corrected**. Authoring rejections included dead/404/403/soft-404/rate-limited candidate URLs, withdrawn standards (for example NIST SP 800-61 Rev. 2 and SP 800-161 Rev. 1), outdated CWE Top 25 2024 archive, unsupported claims, and paywalled summaries; replacements stayed on reachable authoritative pages. Representative validation corrections: MCP protocol-vs-tool-execution error semantics (AI Engineer), Databricks partitioning thresholds and Spark watermark semantics (Data Engineer), Airflow backfill/FinOps domain wording (Data Engineer), withdrawn NIST framework citations and HBR paywall specifics (Engineering Manager), Azure Front Door vs Amazon Bedrock multi-Region architecture (Cloud), Triton dynamic batching and APIM quota-vs-rate-limit status (ML Platform), burn-rate window pairs and spend-cap error semantics (SRE), NIST post-quantum standards status and Sigma `level` field (Security).
- Link liveness: final independent sweep of all **455 unique source URLs** returned HTTP **200** (0 failures).
- Duplicate checks: 522 unique ids and 522 unique normalized questions across the entire bank; no `example.com` or placeholder citations.
- Rubric signal check: every `rubricSignal` names at least one actual rubric dimension displayName from its profile (including the Engineering Manager role-native dimensions) and describes observable evidence.
- Level fit: junior items test fundamentals/interpretation, mid items implementation/trade-offs/debugging, senior items design/scale/failure modes/governance/judgment against each competency's `levelExpectations`.
- Automated gate: `tests/InterviewCoach.UnitTests/PrepBank/InterviewPrepBankTests.cs` checks file/version/profile alignment with latest published profiles, full competency x junior/mid/senior coverage, required fields, model-answer substance, rubric-dimension naming, valid http/https citations, unique ids and globally unique questions.
- Known limitation: validation is point-in-time against live public documentation retrieved 2026-12-20; a few Engineering Manager items cite paywalled HBR articles and were verified against their publicly visible summaries with unsupported specifics removed.

## UI integration

All 522 prep questions across all 8 Career Profiles are surfaced in the `/drills` Interview Drills page:

- The prep bank files are embedded into the Infrastructure assembly and served read-only by `GET /api/v1/interview-prep/{profileKey}` (authenticated, onboarding-gated, no writes or AI calls); `competencyDisplayName` is resolved from the current published profile version and unknown profiles return `404 CAREER_PROFILE_NOT_FOUND`. The API container build copies `content/` so the embedded resource is present in production.
- `/drills` server-loads the selected profile's bank and the client `DrillDeck` loads the selected profile's bank on profile switches via `apiFetch`, caching per profile and showing loading/error/retry states.
- `PrepBankPanel` shows the profile's full question count and competency count, level filter chips (`All levels`/`Junior`/`Mid`/`Senior` with counts), a competency selector, a bounded question list, and a detail panel that reveals the model answer, rubric signal and external source link (`target="_blank" rel="noopener noreferrer"` with a screen-reader new-tab hint) with hide-answer, question-switch and filter-change reset behavior. Existing curated Interview Drills and self-rating progress remain unchanged.
- Independent UI-integration review (separate reviewer subagent): first pass **7/10 - resubmit required** with 3 blocking issues: (1) this roadmap/decision log had not yet recorded the integration, (2) a revealed answer reappeared when returning to a previously revealed question or filter change, and (3) missing tests for cache-hit/stale-response/loading-error-retry and onboarding-incomplete/inactive-profile API cases. Resolution: D-096 and Phase 9 entries added, selection/filter handlers now clear the revealed answer, a runtime profile-version consistency guard returns 404 on mismatch, non-blocking label/list/new-tab/empty-copy notes addressed, and tests added for cache hits, loading, failed fetch + retry recovery, stale-response cancellation, reveal reset on question/filter changes, 403 `ONBOARDING_REQUIRED`, and inactive-profile 404. Resubmitted and re-reviewed: **10/10 - approved** (all seven criteria PASS, no blocking issues).

## Independent review

The curated resources (item 1) and interview prep bank (item 2) are scored by a separate reviewer subagent with technical interviewer / technical documentation maintenance experience against coverage, accuracy, source authority + citation validity, link liveness, level fit and duplicate/hallucination criteria. The reviewer's score, criterion pass/fail results and blocking issues are tracked to resolution; both items must reach 10/10 before shipping.

- Interview Prep Bank (item 2): **10/10 - approved** (all six criteria PASS, no blocking issues).
- Curated study resources (item 1): first pass **7/10 - resubmit required** with 3 blocking issues: (1) a login-walled IIBA resource URL in `data.stakeholder-delivery` returned HTTP 401, (2) a soft-404 Hugging Face PEFT resource URL in `ml.deep-learning`, and (3) this validation report and roadmap claiming kind/liveness/completion status inaccurately.
  - Resolution: the owning Data Engineer curation subagent replaced the IIBA URL with Atlassian's publicly reachable requirements-gathering page (`https://www.atlassian.com/work-management/project-management/requirements-gathering`, HTTP 200 with matching title/content and updated title/notes); the owning ML Platform curation subagent replaced the PEFT URL with `https://huggingface.co/docs/peft/main/en/conceptual_guides/lora` (HTTP 200 with real LoRA guide content); a full re-sweep of all 489 resource URLs returned HTTP 200 with 0 failures; this report states the exact 516 knowledge / 9 community split and the roadmap was reopened (`In review`) until re-review passed. Independent reviewer re-verified both replacement URLs and content, the structural checks, duplicates and the full 489-URL sweep, then approved Item 1.
  - Resubmission result: **10/10 - approved** (all six criteria PASS, no blocking issues).
- Final independent reviewer outcome: **Item 1 = 10/10, Item 2 = 10/10; both approved.**
