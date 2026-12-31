import { readFileSync } from "node:fs";

import { describe, expect, it } from "vitest";

import { projectStatus, questionsOpen, stepDoneCount } from "./progress";
import type { Project } from "./types";

const project = JSON.parse(
  readFileSync(new URL("../../../../content/projects/dotnet-backend-engineer.json", import.meta.url), "utf8").replace(
    /^\uFEFF/,
    "",
  ),
) as Project;

const checksOf = (stepId: string) =>
  project.steps.find((step) => step.id === stepId)!.checks.map((check) => check.id);
const all = () => project.steps.flatMap((step) => step.checks.map((check) => check.id));
const status = (ids: string[]) => projectStatus(project, new Set(ids));

describe("project progress", () => {
  it("starts at step 1 with nothing done", () => {
    expect(status([])).toMatchObject({ doneSteps: 0, started: false });
    expect(status([]).next?.id).toBe("s1");
  });

  it("is started after one tick, with no step done", () => {
    expect(status(["s1-1"])).toMatchObject({ doneSteps: 0, started: true });
    expect(stepDoneCount(project.steps[0], new Set(["s1-1"]))).toBe(1);
  });

  it("moves to the next step when all checks of one are ticked", () => {
    expect(status(checksOf("s1"))).toMatchObject({ doneSteps: 1 });
    expect(status(checksOf("s1")).next?.id).toBe("s2");
  });

  it("has no next step when all are done, and returns to a step that lost a tick", () => {
    expect(status(all())).toMatchObject({ doneSteps: 8, next: null });
    expect(status(all().filter((id) => id !== "s1-2")).next?.id).toBe("s1");
  });

  it("opens the questions only when every check of step 5 is ticked", () => {
    expect(questionsOpen(project, new Set(checksOf("s5")))).toBe(true);
    expect(questionsOpen(project, new Set(checksOf("s5").slice(1)))).toBe(false);
  });
});
