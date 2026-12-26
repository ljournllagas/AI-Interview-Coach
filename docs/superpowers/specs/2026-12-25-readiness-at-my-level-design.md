# Practice for my level

> **Note (26 December 2026):** D-156 adds a separate **Interview readiness** card built from assessed evidence. The self-rated list in this spec is unchanged and is still not called "readiness".

**Tier:** Spec-only · **Status:** approved · **Branch:** feat/ui-ux-learning-audit (from main)

## Goal

A learner cannot see, in one place, which competencies at their level need practice. The "Suggested priorities" and "Suggested learning order" lists ignore self-ratings, and the explorer's Prep Bank links ignore the level. Success: one ranked, self-rated list per Career Profile and level. Its first row matches the dashboard when the dashboard shows a weak spot.

## Terms

- **Item:** an Interview Drill or a Prep Bank question. A drill suits a level when `levelsForDrill(id)` in `lib/drills/drill-levels.ts` includes it. A question suits a level when its `level` equals it.
- **Level list:** the competencies of the current Career Profile version, ranked for one learning level. The UI never calls it "readiness": the glossary reserves against that word.

## Requirements

- **R1:** If any item of a competency is rated "Needs practice", at any level, the competency has the status "Needs practice".
- **R2:** If no item is rated "Needs practice" and no item at the level is rated, the status is "Not practiced".
- **R3:** If no item is rated "Needs practice" and at least one item at the level is rated, the status is "Solid so far".
- **R4:** The list ranks "Needs practice", then "Not practiced", then "Solid so far", then competencies with no item at the level.
- **R5:** "Needs practice" rows use the order of `selfRatedPractice`. The list omits ratings for competencies that the current version does not have.
- **R6:** "Not practiced" rows order by coverage weight, highest first. "Solid so far" rows order by last rating at any level, oldest first. Ties keep the profile order.
- **R7:** ~~Each row shows the competency name, the status and "{rated} of {total} items practiced". A "Needs practice" row also shows "{n} need practice" ("1 needs practice").~~ Replaced by R19–R21.
- **R8:** If a competency has no item at the level and no weak item, the row shows "No key-free practice at this level" and no practice link.
- **R9:** The first row with a target has a button named "Practice next". The other rows with a target have quiet "Practice" links.
- **R10:** A "Needs practice" target is the weak item from `selfRatedPractice`. Any other target is the first unrated item at the level, else the first item at the level. Drills come before questions.
- **R11:** The heading is "Practice for Junior level", "Practice for Mid-level", "Practice for Senior level" or "Practice for Architect level". The line under it says: "From your own ratings. Not an assessment, and it does not change mastery or scores."
- **R12:** The list shows five rows. The other rows are behind a disclosure named "{n} more competencies", where n counts the hidden rows.
- **R13:** On Progress, the list replaces the content of the "Self-rated practice" card. The level is the level that the learning plan uses. "Practice next" is the solid primary. The header interview link is then an outline button named "Start an interview", and the plan's buttons are not solid.
- **R14:** In the explorer, the list replaces the "Suggested learning order" heading, intro and rows. The level is the selected learning level. "Practice next" is an outline button. Each row keeps its "Study" link.
- **R15:** The explorer keeps "Save suggested priorities" under the list, after the line "Your learning plan ranks by assessed evidence and exam weight."
- **R16:** If the competencies, drill ratings, question ratings or Prep Bank request fails, both pages keep their current content.
- **R17:** In the Learning plan panel, the unsaved list is named "Assessed priorities". It says: "Based on assessed evidence and exam weight, not your self-ratings."
- **R18:** Every other explorer link to the Prep Bank for a competency opens the R10 target question at the selected level, if one exists.
- **R19:** Each row shows the competency name, the status and "{rated} of {total} {level}-level items practiced" ("item" when total is 1), where {level} is Junior, Mid, Senior or Architect. Every number in a row counts items at the selected level only.
- **R20:** A row with items at the level rated "Needs practice" also shows "{n} need practice" ("1 needs practice"). A "Needs practice" row with no such item shows "Rated “Needs practice” at another level" instead, with no number. If it has no item at the level, that text follows "No key-free practice at this level", and the row keeps its status and practice link.
- **R21:** The label of the "Not practiced" status is "Not practiced at this level".

## Decisions

- Weak ratings count at any level: a weak answer stays weak, and the dashboard and the list cannot disagree on it. (default)
- Status counts weak ratings at any level, but the numbers in a row count the selected level only (R19, R20; amended 2026-12-25). Mixed scopes read "0 of 1 item practiced · 3 need practice". (default)
- "Solid so far", not "Ready": one good self-rating is weak evidence. (default)
- Server pages compute the rows and links. The browser never receives the Prep Bank for this. (default)
- No API, schema or mastery change. (default)
- The saved learning plan stays as it is: it holds assessed evidence. (default)
- The spec gates are self-approved: the user's audit brief runs improvement rounds without check-ins. (default)

## Out of scope

- A readiness percentage or score.
- Ratings for Coding Lab challenges (needs a schema change).
- Changes to the dashboard, mastery rules or the saved plan order.
- A weak rating on a removed competency can still show on the dashboard.

## Implementation notes

| File | Change |
|---|---|
| `web/src/lib/progress/level-practice.ts` (new) | Pure function for R1–R6, R8, R10. |
| `web/src/components/progress/level-practice-list.tsx` (new) | R7–R9, R11, R12, R19–R21. |
| `web/src/app/(app)/progress/page.tsx` | R13, R16: also request `/api/v1/interview-prep/{profileKey}`. |
| `web/src/components/progress/learning-plan-panel.tsx` | R17. |
| `web/src/app/(app)/career-profiles/page.tsx` | Request ratings and the Prep Bank, and compute the rows. |
| `web/src/components/career-profiles/career-profile-explorer.tsx` | R14–R16, R18. |
| `docs/PRODUCT_SPEC.md`, `docs/DESIGN_SYSTEM.md`, `docs/DECISION_LOG.md` | Describe the list and the changed Practice links. |

Order: the function, the component, then the two pages. Tests: `level-practice.test.ts` covers R1–R6, R8 and R10. Component and page tests cover the other requirements.
