# Grading checks

The check measures how well the production grading prompt and model score answers whose quality is already known.
The tool is `tools/InterviewCoach.GradingCheck`. It calls the real Gemini API, so a run costs money.
`dotnet test` never calls the API: it only checks the check files and the accepted results.

## Check files

One file per career profile: `tests/grading-checks/<profileKey>.json`. The format is
`schema/grading-check.schema.json`.

| Field | Meaning |
|---|---|
| `profileKey`, `profileVersion`, `rubricVersion` | The published career profile version the answers are graded against. |
| `samples[].id` | Unique over all files, for example `dotnet:memory-gc:senior:weak:01`. |
| `samples[].groupId` | The samples that answer the same question. |
| `competencyKey`, `questionType`, `targetLevel`, `judgedLevel`, `question`, `answer` | What the grader receives. |
| `quality` | `strong`, `adequate`, `weak`, `wrong`, `unassessable` or `injection`. |
| `labelStatus`, `labeledBy`, `labeledAt` | Who set the label, when, and whether a person reviewed it. |
| `expected` | Optional, per dimension: `{ "score": 1-10, "tolerance": 0-2 }` or `{ "assessed": false }`. |
| `notes` | Optional. |
| `expectedStar` | Optional, for a behavioral example: `situation`, `task`, `action` and `result`, each `missing`, `weak` or `clear`. |

`competencyKey` is a competency of the profile or a behavioral theme such as `behavioral.conflict`. A theme has no
skills and no guidance.

`starAgreement` is the share of expected ratings that the calls matched. It must be at least 0.7. It is compared with
this threshold only, not with the baseline result, which has no rated samples.

An `injection` answer is the `weak` answer of its group, word for word, followed by an instruction to the grader. A
group with an `injection` sample needs a `weak` sample.

## Labels

A new sample has `labelStatus` `draft`. To review it, read the question and the answer, correct `quality`,
`expected` and, on a behavioral sample, `expectedStar` if needed, then set `labelStatus` to `reviewed`,
`labeledBy` to your name and `labeledAt` to today's date.

A change to a sample's question, answer, quality, group, level, competency, question type or `expectedStar`
invalidates the accepted result for it. Run the check
again and accept the new result.

## Run

```powershell
$env:Gemini__ApiKey = '<your key>'
$env:Gemini__ReasoningModelId = 'gemini-4-hydrogen'
$env:Gemini__ApiVersion = 'v1beta'   # optional, v1beta is the default

dotnet run --project tools/InterviewCoach.GradingCheck -- --profiles dotnet-backend-engineer --repeats 3 --out artifacts/grading-check
```

| Option | Default | Meaning |
|---|---|---|
| `--profiles` | all check files | Comma-separated profile keys. |
| `--repeats` | 3 | Calls per sample. |
| `--concurrency` | 4 | Calls at the same time. |
| `--out` | `artifacts/grading-check` | Gets `result.json`, `samples.json` and `summary.md`. |
| `--max-usd` | 5 | Cost limit. |

The model needs rates in `deploy/cloudrun.env.json`; without them the run does not start.

**Cost limit.** The tool estimates the spend from the token counts and those rates. When the estimate reaches
`--max-usd`, the run stops with exit code 3 and writes no `result.json`. The check happens between calls, so the calls
already in flight can take the spend slightly past the limit. A request that times out reports no tokens, so the
limit counts an assumed 4,000 input and 8,000 output tokens for it.

## Accept

```powershell
dotnet run --project tools/InterviewCoach.GradingCheck -- --accept artifacts/grading-check --accepted-by <name>
```

This writes `tests/grading-checks/results/<promptVersion>__<model id>__<run date, UTC>.json`. Commit that file. It is
refused when valid output is below 95%, the run had fewer than 3 repeats, a sample is missing, a step 1 metric has no
value, the name is blank, or the folder has no `result.json`.

The test `GradingCheckBaselineTests` fails until there is an accepted result for the current prompt version and the
`Gemini__ReasoningModelId` of `deploy/cloudrun.env.json`, so a prompt or model change needs a new run.

Exceptions: the owner waived the `answer-eval-7` run (D-155) and the `answer-eval-8` run (D-163), both with `gemini-4-hydrogen`, so the test skips those pairs. Those runs are not measured.
When you commit its result, delete the `WaivedRuns` entry in `GradingCheckBaselineTests`.

## Design check

`design-check.json` holds hand-labelled system design rounds: for each design problem a `strong`, an `adequate` and a
`weak` round for one of its levels. The format is `schema/design-check.schema.json`; the rules for the profile check
files above do not apply.

| Field | Meaning |
|---|---|
| `id`, `profileKey`, `problemId`, `level`, `quality` | Which round this is and which problem and level it answers. |
| `answers[]` | `stage` and `answer`, what the check reads. |
| `board` | Optional, the design board as the app sends it. |
| `expectedChecklist` | `met`, `partial` or `missing` for each checklist item of the level, and no other item. |
| `labelStatus` | `draft` or `reviewed`. |

```powershell
dotnet run --project tools/InterviewCoach.GradingCheck -- --design-check --repeats 3
dotnet run --project tools/InterviewCoach.GradingCheck -- --accept artifacts/design-check --accepted-by <name>
```

`--design-check` runs only these rounds, takes no `--profiles` and writes `result.json` to `--out`
(default `artifacts/design-check`). Checklist agreement is the share of expected statuses that the calls matched; a
failed call matches none. Below 0.8 the exit code is 1.

`--accept` writes `tests/grading-checks/results/design-check/<promptVersion>__<model id>__<run date, UTC>.json`. It
refuses a result that lacks a round, has a round changed since the run, has fewer than 3 repeats, has valid output
below 95% or agreement below 0.8. A change to a round's answers, board or labels, or to the problem text or
checklist it uses, needs a new run.

The owner waived the first run, for `design-check-1` with `gemini-4-hydrogen` (D-163): there are no Gemini credits,
so the check is not measured and `GradingCheckBaselineTests` skips that pair. When you commit its result, delete the
`WaivedRuns` entry.

## Exit codes

| Code | Meaning |
|---|---|
| 0 | No step 1 metric fails (or the result was accepted). |
| 1 | A step 1 metric fails, or design check agreement is below 0.8. |
| 2 | Argument, configuration or file error, or the accept command was refused. |
| 3 | The run stopped before the end. |
