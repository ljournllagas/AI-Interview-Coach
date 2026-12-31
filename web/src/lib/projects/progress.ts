import type { Project, ProjectStep } from "./types";

export function stepDoneCount(step: ProjectStep, done: ReadonlySet<string>): number {
  return step.checks.filter((check) => done.has(check.id)).length;
}

const isDone = (step: ProjectStep, done: ReadonlySet<string>) =>
  stepDoneCount(step, done) === step.checks.length;

export function projectStatus(project: Project, done: ReadonlySet<string>) {
  return {
    doneSteps: project.steps.filter((step) => isDone(step, done)).length,
    next: project.steps.find((step) => !isDone(step, done)) ?? null,
    started: project.steps.some((step) => stepDoneCount(step, done) > 0),
  };
}

export function questionsOpen(project: Project, done: ReadonlySet<string>): boolean {
  const step = project.steps.find((candidate) => candidate.id === project.questionsOpenAfter);
  return step !== undefined && isDone(step, done);
}
