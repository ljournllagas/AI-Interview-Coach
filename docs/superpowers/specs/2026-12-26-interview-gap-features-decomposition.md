# Interview gap features: decomposition

To start or resume a piece, invoke /speccing.

**Source:** [HANDOFF_INTERVIEW_GAP_FEATURES.md](../../HANDOFF_INTERVIEW_GAP_FEATURES.md). Each piece copies its design from the handoff section.

## Overall goal

Close the interview gaps that the handoff names, and release them to production. Success: each piece below is merged to `main` with CI green, deployed, and listed on the What's New page where a learner can see it.

## Decisions from the user

- (user) Implement the handoff's features autonomously, with `/speccing` and `/planning`.
- (user) Each spec review and plan review must end with 0 blockers and 0 should-fix.
- (user) A separate subagent does each code review. A piece must have 0 blockers and 0 should-fix before the next dependent piece starts.
- (user) Implement independent pieces in parallel, and dependent pieces in order.
- (user) Update the What's New page. Push to `main`, deploy to production, and check out the latest `main`.

## Decisions taken for the autonomous run

- (default) Scope is each item that the handoff marks **Build** (G1, G2, G3 with G10, G4, G6, G9, G11, G12) and the "save the tries" slice of G7. G5, G8 and the G7 screen are marked **Later** and are not built.
- (default) Each open decision in handoff section 9 uses its suggested answer.
- (default) Step 0 (three real Interviews) is not done. Only the owner can do it in production.
- (default) The handoff reserves some approvals for a person. The build does not give them:
  - G1 samples ship with `labelStatus: "draft"`, and the baseline result is marked provisional.
  - G10 design problems ship with `reviewStatus: "draft"`, so production offers no design round until the owner reviews them.
  - G4 ships behind `Features__InterviewReadiness`, off in production until G1 step 2 passes.
- (default) `feat/interview-gaps` is the integration branch. Each piece has its own branch from it. One pull request takes the integration branch to `main`.

## Pieces, in build order

- [x] **W0: CI green.** The handoff requires it before any feature.
- [x] **G1: grading check set, step 1.** Needs W0.
- [x] **G12: sample report.** Needs W0.
- [x] **G6: interview date and plan for a job.** Needs W0.
- [ ] **G2: behavioral round with STAR scoring.** Needs G1.
- [ ] **G9: real interview record.** Needs G6 and the theme list of G2.
- [ ] **G11: question a score.** Needs G1. Follows G2 and G12, because all three change `report-view.tsx`.
- [ ] **G4: interview readiness.** Needs G1 and G2.
- [x] **G7a: save the answer coach tries.** Merged before G9 and G11, which were not built yet, so no migration needed regenerating.
- [ ] **G10 with G3: one-problem design round, design checklist and design board.** Needs G1 and G2.
- [ ] **Release:** What's New, pull request, CI, merge, deploy, check out `main`.

## Parallel plan

| Wave | Pieces that run together |
|---|---|
| 1 | G1, G12, G6 |
| 2 | G2 |
| 3 | G9, G11, G4, G7a |
| 4 | G10 |

Migrations merge one at a time, in this order: G6, G7a, G9, G11, G10. G7a moved forward on 2026-12-26, while G2 waited for Gemini billing.
