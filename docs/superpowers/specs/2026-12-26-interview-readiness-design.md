# G4: interview readiness

**Tier:** Full · **Status:** built · **Branch:** feat/g4-interview-readiness (from feat/interview-gaps)

Part of [the decomposition](./2026-12-26-interview-gap-features-decomposition.md). Design source: [handoff section 6](../../HANDOFF_INTERVIEW_GAP_FEATURES.md). Where this spec and the handoff disagree, this spec wins. The build starts after [G2](./2026-12-26-behavioral-round-design.md) is merged.

## Goal

A learner cannot tell what is still missing for a level. Success: on Progress the learner sees which requirements they meet for one Career Profile and level, from assessed evidence only, with one next step for each open requirement. There is no overall score.

## Terms

- **Level:** `junior`, `mid`, `senior` or `architect`.
- **Window:** the last 120 days, by the time an Interview ended or a drill was evaluated.
- **Current rubric:** the rubric version of the current published version of the Career Profile.
- **Counted Interview:** `mode` `interview`, `status` `ended`, the selected profile and level, the current rubric, inside the window.
- **Counted report:** the newest report of a Counted Interview, when it is completed and has an overall score.
- **Counted drill:** an evaluated Practice Drill inside the window whose source Interview has `mode` `interview`, with the selected profile and level, and with the current rubric in its Career Profile version. A drill without a source Interview does not count.
- **Counted evaluation:** the evaluation of a Turn of a Counted Interview, or of a Counted drill.
- **Scored evaluation:** a counted evaluation with at least one assessed dimension. Its **score** is the mean of its assessed dimension scores, from 1 to 10.
- **Theme answer:** a counted evaluation that holds `star` and has a behavioral theme key. Its time is the end of its Interview or the evaluation of its drill.
- **Target score:** `junior` 5, `mid` 6, `senior` 7.5, `architect` 8.5.
- **Open requirement:** state `not_met` or `no_data`.

## Requirements

### Rules

- **R1:** `ReadinessRules` in `InterviewCoach.Application/Progress` must be pure and hold the limits as constants. Each requirement has the state `met`, `not_met` or `no_data`.
- **R2:** `interviews`: `met` with 3 or more counted reports, `not_met` with 1 or 2, `no_data` with none. Current value: the number of counted reports. Target: 3.
- **R3:** `score`: with fewer than 3 counted reports `no_data` with no current value. Else the current value is the mean overall of the newest 3, rounded to 1 decimal with midpoints away from zero, and the state is `met` when it is at or above the target score, else `not_met`. Target: the target score.
- **R4:** `coverage`: the current value is the share of the coverage weight of the current profile version that is held by competencies with a scored evaluation, as a whole percent rounded down. `met` at 60 or more, `not_met` below, `no_data` with no such competency. Target: 60.
- **R5:** `weak_skills`: over competencies with a coverage weight of 0.05 or more and a scored evaluation. A competency is weak when the mean of the scores of its scored evaluations, rounded to 1 decimal with midpoints away from zero, is below 5. The current value is the number of weak competencies. `met` with 0, `not_met` with 1 or more, `no_data` when no competency is in scope. Target: 0.
- **R6:** `behavioral`: the row exists only for `mid`, `senior` and `architect` when the profile's question mix for the level has no `behavioral` type. The current value is the number of theme answers, the target is 2, and the row also holds the number of parts rated `clear` in the newest theme answer. `met` with 2 or more theme answers where the newest has 3 or more `clear` parts, `no_data` with none, else `not_met`. The newest is the one with the latest time. On equal times, the higher Turn sequence wins.
- **R7:** The summary state must be `not_enough_evidence` with fewer than 2 counted reports, else `all_met` when each requirement is met, else `some_open` with the met and total counts.
- **R8:** For `coverage` and `weak_skills`, a competency key that the current profile version does not have must be ignored. Behavioral theme keys count only for `behavioral`.
- **R9:** Learning Mode Interviews and the drills made from them, `ai_assessed` Interviews, other levels, self-ratings, Coding Lab attempts, Signal Points and Learning Activity must change no requirement.

### Actions

- **R10:** Each open requirement must have one action:
  - `interviews`: "Complete a {level} Interview", to the new Interview page with the profile, level and Interview Mode selected.
  - `score` `not_met`: "Practice {dimension}", the report dimension with the lowest mean over the newest 3 counted reports (ties: rubric order), to the newest counted report.
  - `score` `no_data`: the `interviews` action.
  - `coverage`: "Get evidence for {competency}", the competency with no scored evaluation and the largest coverage weight (ties: profile order), to the new Interview page with the profile, level, Interview Mode and that competency selected.
  - `weak_skills`: "Practice {competency}", the weak competency with the lowest mean (ties: larger coverage weight, then profile order), to the same page. With `no_data`, the competency with the largest coverage weight.
  - `behavioral`: "Do an Interview of 30 minutes or more", to the new Interview page with the profile, level, Interview Mode and 30 minutes selected.
- **R24:** The new Interview page must select the Career Profile of its `profile` parameter when that profile is published, also when it is not one of the learner's Selected Career Profiles.
- **R25:** A saved setup draft on the new Interview page must record the profile, level, mode and duration that its link gave. When the link of the page gives other values than the draft records, each value that the link gives must win over the draft. Otherwise, with the same link values or a link that gives none, the draft applies as it does today, so the learner's own edits stay after history navigation.

### API

- **R11:** `GET /api/v1/progress/readiness?careerProfileKey={key}&targetLevel={level}` must return the profile key, level, current rubric version, summary state, met and total counts, each requirement (key, state, current value, target value, for `behavioral` the newest clear-part count, action), the window in days, the computed time and `rubricChanged`. An action is data only: a type, and the competency key and name, the dimension key and name or the Interview id that the type needs. The web app makes the text and the link.
- **R12:** `rubricChanged` must be true when the summary state is `not_enough_evidence` and the learner has a completed `interview` mode report for the profile and level, inside the window, with another rubric version.
- **R13:** An unknown level must give 400 and an unknown profile 404 `CAREER_PROFILE_NOT_FOUND`. The route must require a signed-in user and read only that user's data.
- **R14:** The route must make no AI call and no database write, and must work without a key or consent.
- **R15:** With `Features:InterviewReadiness` false, the route must give 404. The setting must default to false, and must be true in development and in the e2e environment (`scripts/e2e-up.ps1` and `scripts/e2e-up.sh` set it).

### Web

- **R16:** Progress must show an "Interview readiness" card below the Career Profile chips and above all other cards, with a level picker. The default level is the level that the page already uses for "Practice for my level". A picked level is the `level` query parameter of `/progress`. It keeps the selected profile and changes only this card. Picking another profile goes back to the default level.
- **R17:** The card must show "Not enough evidence yet", "{n} of {total} requirements met" or "All requirements met", then each requirement with "Met", "Not met" or "No data", its current value and target, and the action of each open requirement.
- ~~**R18:** The card must show "Built from your assessed Interviews and drills at this level. It is not a hiring prediction." It must never show an overall number or percentage, "Ready to apply" or "You will pass".~~ Replaced by R26.
- **R26:** The card must show "Built from your assessed Interviews and drills at this level in the last {windowDays} days. It is not a hiring prediction.", with `windowDays` from the API. It must never show an overall number or percentage, "Ready to apply" or "You will pass".
- **R19:** With `rubricChanged` the card must say "This profile has a new rubric. Interviews scored with the old rubric do not count."
- **R20:** When the request fails or gives 404, the page must show no card and work as before.
- **R21:** The card must use no color-only meaning and have no horizontal overflow at 390 and 1440 pixels in both themes.
- **R22:** The server's target score of each level must equal the target that the report page shows. A test must fail when they differ.

### Docs

- **R23:** `docs/DECISION_LOG.md` (D-156, which reverses D-049, with the requirements, limits and evidence filter), `docs/API_SPEC.md`, `docs/PRODUCT_SPEC.md`, `docs/DESIGN_SYSTEM.md`, `GLOSSARY.md` (**Interview readiness**) and a note in `docs/superpowers/specs/2026-12-25-readiness-at-my-level-design.md` must describe it.

## Decisions

- (user) The handoff's design applies.
- (default) Q4.1 and Q4.2: show "Interview readiness" as a list with no number, behind a setting that is off in production until G1 step 2 passes.
- (user, 2027-01-02) On in production before G1 step 2 passes (D-180). The default in `appsettings.json` stays off.
- (default) Q4.3: the requirements and limits above. Q4.4 and Q4.5: no self-ratings and no Coding Lab.
- (default) The window applies to all requirements, so old Interviews do not show readiness.
- (default) `score` needs 3 reports, because a mean of one Interview says little.
- (default) The web app keeps its target constant and a test compares it with the server constant. The public sample report needs the target without an API call.
- (default) The "Practice for my level" list (D-151) stays a separate card.
- (default) The coverage and weak-skill actions open an Interview Mode setup, not the Competency Hub as the handoff says, because nothing on the hub makes counted evidence.
- (default) A link to the new Interview page wins over the Selected Career Profiles and over a draft that another link made, because an action must set up what it names.
- (default) The card names the evidence window (R26). Without it, Interviews older than the window read as never done, and a `Met` row can turn to `No data` with no reason.

## States and quality needs

| State | Behaviour |
|---|---|
| New learner | "Not enough evidence yet", each requirement `No data` |
| New rubric version | R12, R19 |
| Competency removed in a new version | R8 |
| Profile and level with no behavioral row | 4 requirements |
| Report retry | The newest report version counts |
| Setting off, or the request fails | No card (R20) |

- **Data:** computed on read. No migration, nothing new in export or deletion.
- **Deploy and rollback:** additive. Rollback removes the route and card.
- **Security:** user query filters; a two-user test. **Performance:** the queries are limited to one profile. **Observability:** not applicable.

## Out of scope

- A number for readiness, or a hiring prediction.
- Self-ratings, Coding Lab and study evidence.
- Saved history of readiness.
- Turning the setting on in production.
