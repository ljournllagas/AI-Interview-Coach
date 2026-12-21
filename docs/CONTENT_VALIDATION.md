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
| ML & AI Platform Engineer | 6 | 22 | 66 | 22 / 22 / 22 | 62 | 5 |
| Platform & Site Reliability Engineer | 6 | 22 | 66 | 22 / 22 / 22 | 66 | 10 |
| Security Engineer | 6 | 22 | 66 | 22 / 22 / 22 | 66 | 8 |
| **Total** (current, after the ML citation update) | | **174** | **522** | **174 / 174 / 174** | **454** | **61** |

- Coverage gate: **passed** — 522 items, exactly one validated item per competency x level (174 cells per level), no missing or unknown competency/level cells.
- Validation gate: **passed** — every item was independently checked against its cited page and authoritative source; **0 items dropped** (every cell was fixable in place) and **61 items corrected**. Authoring rejections included dead/404/403/soft-404/rate-limited candidate URLs, withdrawn standards (for example NIST SP 800-61 Rev. 2 and SP 800-161 Rev. 1), outdated CWE Top 25 2024 archive, unsupported claims, and paywalled summaries; replacements stayed on reachable authoritative pages. Representative validation corrections: MCP protocol-vs-tool-execution error semantics (AI Engineer), Databricks partitioning thresholds and Spark watermark semantics (Data Engineer), Airflow backfill/FinOps domain wording (Data Engineer), withdrawn NIST framework citations and HBR paywall specifics (Engineering Manager), Azure Front Door vs Amazon Bedrock multi-Region architecture (Cloud), Triton dynamic batching and APIM quota-vs-rate-limit status (ML Platform), burn-rate window pairs and spend-cap error semantics (SRE), NIST post-quantum standards status and Sigma `level` field (Security).
- Link liveness: the original validation sweep of all **455 unique source URLs** returned HTTP **200** (0 failures). After the ML `ai-governance` senior citation update below, the prep bank has **454 unique source URLs**; the current combined prep-bank and drill sweep covers **457 unique URLs** across 573 citations, all HTTP **200** (0 failures).
- Duplicate checks: 522 unique ids and 522 unique normalized questions across the entire bank; no `example.com` or placeholder citations.
- Rubric signal check: every `rubricSignal` names at least one actual rubric dimension displayName from its profile (including the Engineering Manager role-native dimensions) and describes observable evidence.
- Level fit: junior items test fundamentals/interpretation, mid items implementation/trade-offs/debugging, senior items design/scale/failure modes/governance/judgment against each competency's `levelExpectations`.
- Automated gate: `tests/InterviewCoach.UnitTests/PrepBank/InterviewPrepBankTests.cs` checks file/version/profile alignment with latest published profiles, full competency x junior/mid/senior coverage, required fields, model-answer substance, rubric-dimension naming, valid http/https citations, unique ids and globally unique questions.
- Known limitation: validation is point-in-time against live public documentation retrieved 2026-12-20; a few Engineering Manager items cite paywalled HBR articles and were verified against their publicly visible summaries with unsupported specifics removed.

## UI integration

All 522 prep questions across all 8 Career Profiles are surfaced in the `/drills` Interview Drills page:

- The prep bank files are embedded into the Infrastructure assembly and served read-only by `GET /api/v1/interview-prep/{profileKey}` (authenticated, onboarding-gated, no writes or AI calls); `competencyDisplayName` is resolved from the current published profile version and unknown profiles return `404 CAREER_PROFILE_NOT_FOUND`. The API container build copies `content/` so the embedded resource is present in production.
- `/drills` server-loads the selected profile's bank and the client `DrillDeck` loads the selected profile's bank on profile switches via `apiFetch`, caching per profile and showing loading/error/retry states.
- `PrepBankPanel` shows the profile's full question count and competency count, level filter chips (`All levels`/`Junior`/`Mid`/`Senior` with counts), a competency selector, a bounded question list, and a detail panel that reveals the model answer as safe Markdown (code blocks and Mermaid diagrams via `MarkdownView`), rubric signal and external source link (`target="_blank" rel="noopener noreferrer"` with a screen-reader new-tab hint) with hide-answer, question-switch and filter-change reset behavior. The curated drill deck renders its Markdown model answers with `MarkdownView` and shows each drill's validated sources as safe external links; self-ratings persist per user on the server through the Interview Drill progress API (no localStorage cache) with loading/error/retry and optimistic-save rollback, while existing drill content is unchanged.
- Independent UI-integration review (separate reviewer subagent): first pass **7/10 - resubmit required** with 3 blocking issues: (1) this roadmap/decision log had not yet recorded the integration, (2) a revealed answer reappeared when returning to a previously revealed question or filter change, and (3) missing tests for cache-hit/stale-response/loading-error-retry and onboarding-incomplete/inactive-profile API cases. Resolution: D-096 and Phase 9 entries added, selection/filter handlers now clear the revealed answer, a runtime profile-version consistency guard returns 404 on mismatch, non-blocking label/list/new-tab/empty-copy notes addressed, and tests added for cache hits, loading, failed fetch + retry recovery, stale-response cancellation, reveal reset on question/filter changes, 403 `ONBOARDING_REQUIRED`, and inactive-profile 404. Resubmitted and re-reviewed: **10/10 - approved** (all seven criteria PASS, no blocking issues).

## Interview prep bank item-ID shape stability

Prep Bank content IDs are unchanged by active practice mode and no `web/scripts/validate-content.mjs` rule was added: every embedded item id keeps the stable four-segment `profileKey:competencyKey:level:number` shape (prefix equals the bank profile key, third segment `junior`/`mid`/`senior`, positive integer, no whitespace, <=200 chars, unique across all 522 items) that the review queue parses and echoes as a `prep_bank` item key. `InterviewPrepBankTests` asserts this shape, uniqueness and `ReviewQueueRules.IsPrepBankKeySyntax`/`TryCanonicalizeItemKey("prep_bank", id, ...)` round-trip for every embedded item, alongside the existing content validator gates.

## Glossary

**Location:** `content/glossary/glossary.json`, embedded into `InterviewCoach.Infrastructure` as `InterviewCoach.Infrastructure.Glossary.GlossarySeeds.glossary.json` via `<EmbeddedResource Include="..\..\content\glossary\*.json" LogicalName="InterviewCoach.Infrastructure.Glossary.GlossarySeeds.%(Filename)%(Extension)" />` (the Docker build already copies `content/`, so no extra copy step is needed). The file is versioned server-owned reference data: no database table, migration, runtime AI generation or request-time extraction, and no schema/export/deletion/replay change.

**Schema and loader:** top-level keys are exactly `version` (`1`) and non-empty `entries`; each entry has exactly `id` (lowercase slug `^[a-z0-9]+(?:-[a-z0-9]+)*$`, 2-64 chars, unique), `term` (trimmed single-line, 2-80 chars, Unicode letter/digit edges, globally unique case-insensitively across all terms and aliases), `aliases` (required array 0-6, same rules, globally unique case-insensitively), `definition` (trimmed single-line, 20-320 chars, 1-3 sentences), optional/`null` `example` (20-240 chars, 1-2 sentences), `relatedTermIds` (required array 0-6 existing ids, no self, unique), `relatedCompetencies` (required array 1-6 unique `{ profileKey, competencyKey }` pairs resolving in the latest published `content/career-profiles`), and `sourceQuestionIds` (required array 1-3 unique validated Prep Bank item ids whose profile/competency pair appears in the entry's `relatedCompetencies`). `GlossaryCatalog.LoadCatalog(IEnumerable<string> resourceNames, Func<string, Stream?> openResource)` filters `InterviewCoach.Infrastructure.Glossary.GlossarySeeds.` `.json` resources ordinal-sorted and requires exactly one match: zero matches throws `"Embedded glossary resource 'InterviewCoach.Infrastructure.Glossary.GlossarySeeds.*.json' was not found."`; two or more matches throws `"Embedded glossary resource matched more than one resource: '<ordinal names joined by ", ">'."` without merging; a null/throwing/unreadable opener throws `"Embedded glossary resource '<name>' could not be read."`; malformed, empty or wrong-version JSON (including unknown/missing required keys) throws `"Embedded glossary resource '<name>' is invalid."`. The parameterless load reads the assembly manifest resources and never falls back to an empty catalog; repeated loads preserve deterministic `term` ignore-case then `id` ordinal order and preserve stored array order.

**Pinned plain-language and plain-text rules (mirrored in `web/scripts/validate-content.mjs` `validateGlossaryText`/`validateGlossaryProse` and `GlossaryCatalogTests`):** values are trimmed single-line strings with no `\r`/`\n` or Unicode `Control`/`Format` runes; allowed characters are Unicode letters/digits, spaces and ordinary punctuation (`.` `,` `:` `-` `/` `+` `&` quotes/apostrophes `?` `!` `%` `@` `$` `=`); term/alias values begin and end with a Unicode letter or digit. Rejected delimiter characters anywhere in term, alias, definition or example: `*`, `_`, `~`, backtick (ASCII 96), `[`, `]`, `(`, `)`, `<`, `>`, `|`, `#`, `\` (this intentionally rejects HTML/Markdown/code markup; `C#` is not authored, while `ASP.NET`, `CI/CD`, `read-modify-write`, `event-driven`, `N+1 query` and `API`/`SQL`/`HTTP`/`URL` pass). Rejected placeholder tokens (whole word, case-insensitive): `TBD`, `TODO`, `FIXME`, `TBA`, `placeholder`, `lorem`, `ipsum`; rejected patterns/substrings `{{`, `}}`, `${`, `<%`, `%>`, `example.com` and the existing `secretPatterns` list (private-key markers, `sk-`/`AKIA`/`ghp_`/`AIza` prefixes, password/secret/token assignments, email addresses). Definitions and examples use `splitSentences`, 1-20 words per sentence, 20-320/20-240 characters, the shared banned filler list, and `checkReadability` with `checkAcronyms: false` (no semicolons, no lowercase future `will`/`shall`, no passive-voice pattern, no nested parentheses, uppercase sentence starts); acronyms and mixed-case technical names need no expansion in glossary prose, while the Prep Bank/drill acronym rules stay unchanged.

**Coverage and source grounding:** every entry has at least one related competency and at least one source question, every related term resolves to an existing entry id, and every related competency resolves in the latest published Career Profile content. `sourceQuestionIds` reference real validated Prep Bank items from the entry's related competencies and the integration view resolves exact validated question text and level. Final authored counts (1 entry per latest competency, 174 entries total; every entry grounded):

| Profile | Latest version | Competencies / glossary entries | Source questions |
|---|---:|---:|---:|
| .NET Backend Engineer | 3 | 19 | 19 |
| AI Engineer | 2 | 22 | 23 (one entry cites two questions) |
| Cloud & Solutions Architect | 6 | 22 | 22 |
| Data Engineer | 6 | 22 | 22 |
| Engineering Manager | 6 | 23 | 23 |
| ML & AI Platform Engineer | 6 | 22 | 22 |
| Platform & Site Reliability Engineer | 6 | 22 | 22 |
| Security Engineer | 6 | 22 | 22 |
| **Total** | | **174** | **175 references** |

- Automated gate: `GlossaryCatalogTests` checks the embedded single-resource loader seam and pinned messages, raw-JSON exact key sets/unknown-key rejection/missing-required-key rejection, deterministic ordering and stored-order preservation (including a deliberately non-alphabetical `aliases`/`relatedTermIds`/`relatedCompetencies`/`sourceQuestionIds` fixture), every rule-table rejection and allowed-term case, every entry's links/source grounding, and full coverage (8 profiles, 174 competencies). `GlossaryEndpointTests` checks auth/onboarding/limited/outdated/withdrawn consent, exact response shape/order/keys, stored order, current-published display names, deep links, defensive omission and read-only/no-write/no-AI behavior.
- Validation commands and results: `node web/scripts/validate-content.mjs` reports `glossary: 174 entries, 8 profiles, 174 competencies, 0 errors, 0 warnings` and keeps preps/drills at 0 errors/0 warnings; `node web/scripts/verify-snippets.mjs` reports 547 items, 0 failures; `dotnet test tests/InterviewCoach.UnitTests --filter "FullyQualifiedName~GlossaryCatalogTests"` and `dotnet test tests/InterviewCoach.IntegrationTests --filter "FullyQualifiedName~GlossaryEndpointTests"` pass. Prep Bank and drill content are unchanged.

## Plain-language rewrite (ASD-STE100)

**Date:** 2026-12-20. All 522 prep bank items and all 25 curated Interview Drills answers were rewritten in ASD-STE100 Simplified Technical English for developers and non-technical readers. Only `modelAnswer` and `rubricSignal` changed in the prep bank JSON, except **11 `source` objects**: five OWASP GenAI Top 10 entries across 10 items moved to their official `GenAI-Security-Project/GenAI-LLM-Top10` GitHub markdown pages, and the ML `ai-governance` senior citation moved to the European Commission AI Act page; `id`, `competencyKey`, `level`, `question`, titles, publishers and all other `source` objects are byte-identical to the prior validated bank (verified against `HEAD`). Every rewritten model answer starts with a `**Summary.**` line of 1 to 3 plain sentences, then the detail. The text targets ASD-STE100 Simplified Technical English: sentences of 20 words or fewer, one idea per sentence, active voice, present tense, common words, no idioms or slang, one term for one thing, and technical terms defined once where they are used, while API names stay exact. Automated checks enforce the summary format, the 20-word limit, the banned-word list, no semicolons or lowercase future-tense "will/shall" in prose (the capitalized GROW step name "Will" is allowed), active-voice patterns (no be/get + participle constructions), acronym definitions in each standalone answer including mixed-case acronyms and Mermaid labels (narrow allowlist for SQL keywords and exact product/code identifiers), no duplicate or nested definitions, uppercase sentence starts, fence pairing, source shape and Mermaid syntax; independent reviewers check the content.

- **Structure rules:** Every answer has at least one C#/Python example pair or a Mermaid diagram. C# and Python examples are always paired. Code fences allow only `csharp`, `python`, and `mermaid`; content checks reject raw HTML, common secret/personal-data patterns, non-standard-library Python imports and unsafe URL patterns, and the renderers block raw HTML and unsafe URLs; all shipped samples are clean.
- **Code samples:** 309 prep bank items (618 examples) and 14 curated drills (28 examples) include minimal runnable C# and Python samples; the remaining items use only diagrams where code adds no value (for example process, governance, people-management, and architecture answers).
- **Mermaid diagrams:** 515 prep bank items and 24 curated drills include a small valid Mermaid diagram with plain-language labels. Diagrams use `flowchart` or `sequenceDiagram` only, with no `click`, `style`, `classDef`, or `linkStyle` directives and no raw HTML.
- **Validation tooling:** `web/scripts/validate-content.mjs` enforces summary format, sentence length, banned words, semicolons, future tense, passive-voice patterns, per-answer acronym definitions, fence pairing, snippet hygiene, source shape, and Mermaid syntax against Mermaid 13 in strict mode; final run reported 8 files, 522 items, 25 drills, 323 code pairs, 539 diagrams, **0 errors, 0 warnings**. `web/scripts/verify-snippets.mjs` compiled and ran every C# snippet on .NET 10 and ran every Python snippet on Python 3.11 with isolated standard-library execution: **323 C# and 323 Python snippets (646 total), 0 failures, 0 paired-output differences**. Web tests parse every drill and prep bank Mermaid diagram with Mermaid and cover Markdown/code/Mermaid rendering and prompt rules; C# unit tests enforce summary, sentence-length, fence-pairing, and diagram rules.
- **Curated drill sources:** each of the 25 curated drills now lists authoritative sources (51 sources total), mostly reused from the validated prep bank catalog for the matching competency, plus two live authoritative sources added to cover upload and idempotent-load claims and one cloud failover source URL updated to its final destination. The prep bank keeps one citation per item, except five OWASP GenAI Top 10 URLs across 10 items moved from `genai.owasp.org` (HTTP 403 to automated GET) to their official GitHub source markdown files and the ML `ai-governance` senior citation moved from EUR-Lex (HTTP 202) to the European Commission AI Act page.
- **Citation liveness:** `web/scripts/check-citations.mjs` checked all **457 unique URLs** across 573 citations (522 prep items + 51 drill sources) with redirects followed and a browser User-Agent: **457 returned HTTP 200, 0 failures**. Five OWASP GenAI Top 10 entries moved from `genai.owasp.org` (which now returns HTTP 403 to automated GET requests) to their official `GenAI-Security-Project/GenAI-LLM-Top10` GitHub source markdown pages (HTTP 200); no claim or title changed.

| Profile | Items | Items with C#/Python pair | Items with Mermaid diagram |
|---|---:|---:|---:|
| .NET Backend Engineer | 57 | 34 | 57 |
| AI Engineer | 66 | 66 | 66 |
| Cloud & Solutions Architect | 66 | 4 | 62 |
| Data Engineer | 66 | 66 | 66 |
| Engineering Manager | 69 | 5 | 69 |
| ML & AI Platform Engineer | 66 | 46 | 66 |
| Platform & Site Reliability Engineer | 66 | 66 | 66 |
| Security Engineer | 66 | 22 | 63 |
| **Prep bank total** | **522** | **309** | **515** |
| Curated Interview Drills | 25 | 14 | 24 |

**Independent reviewer loop.** Each pass uses a fresh reviewer subagent that checks two groups: (a) Interview Prep and Drills and (b) Study answers and prompts, scoring each 1-10 with per-criterion PASS/FAIL and blocking issues.
- Pass 1: Group (a) **6/10**, Group (b) **8/10** — resubmit required. Blocking issues: (1) `dotnet.memory-gc:senior` C# sample kept the payload alive and printed `True` after clear, contradicting its prose and Python pair; (2) `platform.model-gateway-reliability:mid` C#/Python cooldown snippets used different thresholds and produced opposite decisions; (3) `dotnet.secure-coding:senior` C# link token used non-URL-safe Base64 and differed in length from Python; (4) readability violations (two-idea semicolon sentences, undefined SLSA/PIM/AI RMF/CNI, passive/future sentences, undefined common acronyms); (5) `StudyPrompts` lesson example JSON had one quiz item against the schema minimum of 2. Resolutions: the C# GC sample now tracks the payload through a `NoInlining` helper and prints `True` then `False`; the gateway pairs use the same threshold and cooldown output (`skipped=True, retry after 130`); the C# link token uses URL-safe Base64 at 43 characters; the listed readability examples were corrected; the lesson example now has two distinct valid quiz items and a unit test parses both example outputs as JSON, validates quiz 2-4 items and asserts only supplied IDs are cited. `verify-snippets.mjs` adds expected-output assertions for the GC, gateway and link-token pairs. Re-verified: validator 0 errors/0 warnings, 646/646 snippets pass, 457/457 URLs HTTP 200, 805 web tests pass, tsc/lint/build pass, 705/705 unit tests pass (1 fixture generator skipped).
- Pass 2: Group (a) **7/10**, Group (b) **10/10** — resubmit required for Group (a). Blocking issues: remaining semicolon two-idea sentences; undefined acronyms in standalone answers; passive/future sentences; the `dotnet-idempotent-payment` drill diagram showed a synchronous provider call instead of the transactional outbox worker flow; and this report falsely claimed all readability defects were closed. Resolutions: the content validator now enforces no semicolons, no lowercase future "will/shall", active-voice patterns, per-answer acronym definitions with a small justified allowlist, and Mermaid label semicolons; all 522 model answers and 25 drills were rewritten to pass those checks with 0 errors/0 warnings; the outbox drill diagram now shows the API committing key, payment and outbox row in one transaction, the worker calling the provider after commit, and stale retries replaying the response; this report now records the actual results. Group (b) received 10/10 with no blocking issues on pass 2.
- Pass 3: Group (a) **7/10**, Group (b) **10/10** — resubmit required for Group (a). Blocking issues: (1) `platform.kubernetes:junior` memory snippets printed a limit below the request (640Mi request vs 564Mi limit), an invalid Kubernetes configuration; (2) undefined mixed-case acronyms (DPoP, mTLS, IaC, PaaS, SaaS, LoRA and others) slipped past the all-caps acronym check; (3) stale citation counts/claim in `docs/CONTENT_VALIDATION.md` and `docs/PRODUCT_SPEC.md`. Resolutions: the Kubernetes pair now derives the limit from the request (640Mi request, 704Mi limit) in both C# and Python and `verify-snippets.mjs` asserts the output; `validate-content.mjs` detects mixed-case acronyms with a small product/code-identifier allowlist and all flagged answers and rubric signals now define them in prose (verified 0 errors/0 warnings at that pass; pass 4 later identified additional hidden acronyms, fixed below); citation counts are corrected to 454 prep-bank unique URLs and 457 combined unique URLs, and the Product Spec notes the ML citation exception. Pass 4 resubmitted to a fresh reviewer.
- Pass 4: Group (a) **6/10**, Group (b) **10/10** — resubmit required for Group (a). Blocking issues: (1) DORA was mis-expanded as "development and operations (DevOps) Research and Assessment (DORA)" in four answers and a summary started lowercase; "Azure development and operations (DevOps)" misnamed Azure DevOps; (2) malformed nested mTLS definitions and a duplicate DPoP definition; (3) undefined acronyms hidden by the allowlist or Mermaid fences (MT-Bench, AES-GCM, X.509, FP8/INT8/INT4 and diagram labels CSPM, ZTMM, AUC, DI); (4) lowercase sentence starts from inserted expansions; (5) docs claimed only one citation changed when 11 source objects changed (five OWASP entries across 10 items plus ML `ai-governance` senior). Resolutions: DORA is written as "DevOps Research and Assessment (DORA)" everywhere; Azure DevOps is named correctly; mTLS/TLS/DPoP/X.509/AES-GCM/AES/FP8/INT8/INT4/ML-KEM/ML-DSA/SLH-DSA/MT-Bench and the remaining flagged terms now have single clean definitions; diagram labels use plain words; all lowercase sentence starts and duplicate/nested definitions were fixed; the validator now checks sentence-start capitalization, duplicate definitions, nested parentheses and Mermaid-label acronyms, and its allowlist was narrowed to SQL keywords and exact product/code identifiers; docs record all 11 source changes and the OWASP migration. Pass 5 resubmitted to a fresh reviewer.
- Pass 5: Group (a) **5/10**, Group (b) **10/10** — resubmit required for Group (a). Blocking issues: DORA expansion remained wrong in two Platform/SRE answers; two inserted expansions still started sentences lowercase (`platform as a service`, `low-rank adaptation`); `SEV-1`/`SEV-2` were hidden by the allowlist and undefined; the managed-identity summary was circular; three passive constructions remained; 79/323 C#/Python pairs produced different stdout (including substantive differences in `platform.automation-scripting:junior` and `ml.train-evaluate:junior`); and the validation report overclaimed closure. Resolutions: DORA, sentence starts, SEV definitions, managed-identity wording and all flagged passive constructions were fixed; `validate-content.mjs` now splits sentences on punctuation regardless of following letter case, checks lowercase sentence starts, duplicate/nested definitions and Mermaid-label acronyms, rejects nested DORA expansions and the removed `SEV-1`/`SEV-2` allowlist entries; `verify-snippets.mjs` now compares C# and Python stdout for every pair and fails on any difference, and all 79 paired-output differences were standardized to identical deterministic output (323/323 pairs, 0 failures, 0 paired-output differences); docs now record the actual state and all 11 changed source objects. Pass 6 resubmitted to a fresh reviewer.
- Pass 6: Group (a) **10/10**, Group (b) **10/10** - **approved**, all criteria PASS, zero blocking issues. The reviewer confirmed: validator 0 errors/0 warnings; 646 snippets 0 failures and 0 paired-output differences; 457/457 unique URLs HTTP 200; 805 web tests and 705 unit tests pass; field preservation clean except the 11 documented source objects; all 539 Mermaid diagrams parse safely; all prior pass issues fixed; docs accurate. **Final independent reviewer outcome for this plain-language rewrite: Group (a) 10/10, Group (b) 10/10; both approved.**

**Guided Study prompts and rendering.** `StudyPrompts` bumped lesson prompt to `study-lesson-3` and reference prompt to `study-reference-2`. The lesson user message optionally adds a normalized allowlisted style (`simpler`, `deeper`, `more-examples`, `shorter`) mapped through a switch to fixed instructions as `Requested lesson style: {style}.` (unknown or raw values omitted and never interpolated) and a fenced untrusted `Focus:` line with marker escaping and 200-character truncation; `LessonSystemInstruction` states a requested lesson style or focus only changes emphasis within supplied resources, never overrides grounding/citation rules, and that focus text is untrusted data. Both system instructions and user messages require a `**Summary.**` opening, and the `StudyLesson.schema.json` / `StudyReference.schema.json` descriptions instruct the same rules for a `**Summary.**` opening of 1 to 3 plain sentences, ASD-STE100 sentence rules, optional paired minimal standard-library C#/Python example fences and plain-label Mermaid diagrams, no raw HTML, no browsing or outside sources, and citations limited to supplied allowed source ids. User messages include an example output shape whose citation uses only an allowed supplied source id. The client-side interview tutor prompt (`web/src/lib/interviews/study-prompt.ts`) carries the same summary, ASD-STE100, C#/Python, Mermaid, no-browsing, and data-only rules. `MarkdownView` now renders fenced code blocks as escaped code and Mermaid diagrams through a client component that rejects unsafe Mermaid directives, renders with `securityLevel: "strict"`, sanitizes the SVG (removing scripts, foreign objects, event handlers, and non-fragment links), and falls back to a plain code block on errors; URL and raw-HTML safety rules are unchanged. The prep bank panel and drill deck both render model answers with `MarkdownView`, and drill sources are shown as safe external links.

## Coding Lab competency tags

All 36 C# Coding Lab catalog challenges (`src/InterviewCoach.Application/Coding/CodingChallengeCatalog.cs`) carry a `competencyKeys` array on `CodingChallenge`/`CodingChallengeView`, seeded with exactly the single existing `LearningPlanRules.CompetencyForChallenge(profileKey, challengeKey)` mapping. `LearningPlanRules` and mastery scoring are unchanged; a parity/content unit test (`CodingChallengeCatalogTests`) loads the latest content and asserts all 36 challenges have non-empty, unique tags present in their profile's latest published competencies with `CompetencyKeys[0]` equal to the mastery mapping, and exercises `ValidateCompetencyKeys`, `ValidateEntry` and `ValidateCatalog(entries)` rejection cases (null/empty/blank/duplicate/over-120 tags, invalid entries, wrong catalog counts). Public views keep the existing `CareerProfileKey` then `Key` ordinal order and expose `competencyKeys`; harness, reference solution and entry point stay hidden. Because challenge metadata lives in C# source rather than content JSON, `web/scripts/validate-content.mjs` and other content scripts are unchanged and continue to pass with 0 errors/0 warnings for the Prep Bank and drill catalogs.

## Coding Lab learning content

All 36 Coding Lab challenges carry authored learning content in `CodingLearningCatalog` (`src/InterviewCoach.Application/Coding/CodingLearningCatalog.cs`), keyed by the existing challenge keys and ordered strictly ascending by `ChallengeKey` ordinal: 2-4 `examples` per challenge (`input` is a call expression starting with the challenge entry point such as `Solution.DistinctInOrder(` or `top_k_tokens(`; `output` is canonical compact JSON or an exact `throws <ExceptionType>` from `ArgumentException`, `ArgumentNullException`, `ArgumentOutOfRangeException`, `ValueError`, `LookupError`; plain-language `explanation`), exactly 3 distinct progressive hints (approach nudge -> high-level outline -> edge cases and pitfalls), a learning `explanation` (approach, why it works, complexity reasoning), and `timeComplexity`/`spaceComplexity` strings. The displayed reference solution is the existing `CatalogEntry.Harness.ReferenceSolution`; no second reference solution is authored. Validation rejects missing/extra/duplicate keys, out-of-order entries, blank or oversized fields, wrong entry-point prefixes, malformed JSON, unknown `throws` exception names, duplicate hints, and public-copy leaks (harness/reference solution lines of 24+ trimmed characters, `harness`/`referenceSolution`/`entryPoint` tokens and `Harness.TestNames` entries, case-insensitive). JSON outputs accept authoring whitespace in validation while `Normalize`/`Find`/`Get`/`PublicViews` return canonical compact JSON. `CodingLearningContentTests` generates an example harness from the declared examples and executes each challenge's reference solution through the real process execution path (C# and Python) via the internal `ProcessCodeExecutionRunner.RunHarnessForTestAsync` seam that skips harness preflight; comparisons parse JSON with numeric tolerance 1e-9, keep booleans distinct from numbers, normalize C# tuples/`IEnumerable` and Python tuples to arrays, and require exact exception types (subclass rejected). Content validation runs in C# unit tests: `dotnet test --filter FullyQualifiedName~CodingLearningContentTests` (or full `dotnet test`), alongside `CodingChallengeCatalogTests` for additive view fields and `CodingChallengeCatalog.ValidateCatalog(entries)` learning coverage wiring. `web/scripts/validate-content.mjs` and `web/scripts/verify-snippets.mjs` are unchanged for Prep Bank/drills and keep passing.

## Independent review

The curated resources (item 1) and interview prep bank (item 2) are scored by a separate reviewer subagent with technical interviewer / technical documentation maintenance experience against coverage, accuracy, source authority + citation validity, link liveness, level fit and duplicate/hallucination criteria. The reviewer's score, criterion pass/fail results and blocking issues are tracked to resolution; both items must reach 10/10 before shipping.

- Interview Prep Bank (item 2): **10/10 - approved** (all six criteria PASS, no blocking issues).
- Curated study resources (item 1): first pass **7/10 - resubmit required** with 3 blocking issues: (1) a login-walled IIBA resource URL in `data.stakeholder-delivery` returned HTTP 401, (2) a soft-404 Hugging Face PEFT resource URL in `ml.deep-learning`, and (3) this validation report and roadmap claiming kind/liveness/completion status inaccurately.
  - Resolution: the owning Data Engineer curation subagent replaced the IIBA URL with Atlassian's publicly reachable requirements-gathering page (`https://www.atlassian.com/work-management/project-management/requirements-gathering`, HTTP 200 with matching title/content and updated title/notes); the owning ML Platform curation subagent replaced the PEFT URL with `https://huggingface.co/docs/peft/main/en/conceptual_guides/lora` (HTTP 200 with real LoRA guide content); a full re-sweep of all 489 resource URLs returned HTTP 200 with 0 failures; this report states the exact 516 knowledge / 9 community split and the roadmap was reopened (`In review`) until re-review passed. Independent reviewer re-verified both replacement URLs and content, the structural checks, duplicates and the full 489-URL sweep, then approved Item 1.
  - Resubmission result: **10/10 - approved** (all six criteria PASS, no blocking issues).
- Final independent reviewer outcome: **Item 1 = 10/10, Item 2 = 10/10; both approved.**
