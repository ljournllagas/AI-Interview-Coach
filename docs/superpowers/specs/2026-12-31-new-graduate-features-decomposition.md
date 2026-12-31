To start or resume a piece, invoke /speccing.

# New graduate features: decomposition

**Source:** [HANDOFF_ALL_PLANNED_FEATURES.md](../../HANDOFF_ALL_PLANNED_FEATURES.md), sections F11 and F12. Each piece copies its design from the handoff.

## Overall goal

A new graduate can find out whether the app fits them, and can build one project of their own and explain it. Success: each piece below has an open pull request to `main` with CI green.

## Decisions from the user (2026-12-31)

- (user) Implement F11 (step A) and F12 now.
- (user) The F11 gate (F11.3) does not block the build. Build the brief and the page now, with the content marked `draft` and `Features:GuidedProject` off in production. One new graduate tries the brief before it is turned on.
- (user) Accept the handoff's suggested answers for F11-Q1 to Q4, F12-Q1 and F12-Q2.
- (user) Run through to pull requests. Pick the recommended option for each detail question, record it in the spec, and still run the spec, plan and code reviews.
- (user) Stop at the pull request. Nothing is merged or deployed without the owner.

## Pieces, in build order

- [ ] **F12, the ready check.** Public page `/ready`, two entry lines. No API, no table, no setting. Needs nothing.
- [ ] **F11 step A, the guided project.** Content file, one table, four routes, one page, one card and one line. Needs nothing from F12.

Both pieces add a line to `career-profile-explorer.tsx`, so the second pull request to merge may need that conflict resolved. F11 adds its What's New entry when the owner turns the feature on.

## Before F11 is deployed (owner)

The weekly backup has never succeeded: the repository secrets `BACKUP_R2_ACCESS_KEY_ID` and `BACKUP_R2_SECRET_ACCESS_KEY` are missing. F11 adds a table, and the handoff (section 2.3) asks for a green backup before the first migration.
