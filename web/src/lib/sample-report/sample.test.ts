import { readFileSync } from "node:fs";
import path from "node:path";
import { describe, expect, it } from "vitest";

import { behavioralName } from "@/lib/interviews/behavioral";

import { sampleInterview, sampleReport, sampleTurns } from "./sample";

type Profile = {
  profileKey: string;
  displayName: string;
  version: number;
  competencies: { key: string; displayName: string }[];
  rubric: {
    rubricVersion: string;
    dimensions: { key: string; displayName: string; weight: number }[];
  };
};

const profile = JSON.parse(
  readFileSync(
    path.resolve(__dirname, "../../../../content/career-profiles/dotnet-backend-engineer/v3.json"),
    "utf8",
  ),
) as Profile;

const report = sampleReport.report!;
const { coveredCompetencies, missedCompetencies } = report.coverage;
const mean = (scores: number[]) => scores.reduce((sum, score) => sum + score, 0) / scores.length;
const evaluationMeans = sampleReport.evaluations.map((evaluation) =>
  mean(evaluation.dimensions.map((dimension) => dimension.score!)),
);

describe("sample report data", () => {
  it("R9 is a completed 30-minute Senior .NET Backend Engineer interview", () => {
    expect(sampleInterview.careerProfileKey).toBe(profile.profileKey);
    expect(sampleInterview.targetRoleTitle).toBe(`Senior ${profile.displayName}`);
    expect(sampleInterview.targetLevel).toBe("senior");
    expect(sampleInterview.mode).toBe("interview");
    expect(sampleInterview.status).toBe("ended");
    expect(sampleInterview.durationLimitMinutes).toBe(30);
    expect(sampleReport.interviewId).toBe(sampleInterview.id);
    expect(sampleReport.status).toBe("completed");
  });

  it("R10 has 8 to 10 turns, each with an answer and an evaluation", () => {
    expect(sampleTurns.length).toBeGreaterThanOrEqual(8);
    expect(sampleTurns.length).toBeLessThanOrEqual(10);
    expect(sampleReport.evaluations).toHaveLength(sampleTurns.length);
    sampleTurns.forEach((turn, index) => {
      expect(turn.answer?.trim()).toBeTruthy();
      expect(sampleReport.evaluations[index]).toMatchObject({
        turnId: turn.id,
        sequence: turn.sequence,
        question: turn.question,
        competencyKey: turn.competencyKey,
      });
    });
    expect(new Set(sampleTurns.map((turn) => turn.id)).size).toBe(sampleTurns.length);
  });

  it("R11 has a weak answer and a strong answer", () => {
    expect(Math.min(...evaluationMeans)).toBeLessThanOrEqual(4);
    expect(Math.max(...evaluationMeans)).toBeGreaterThanOrEqual(8);
  });

  it("R12 R37 opens, asks one theme question with a STAR row and closes", () => {
    const behavioral = sampleTurns.filter((turn) => turn.questionType === "behavioral");
    expect(behavioral.map((turn) => turn.competencyKey)).toEqual([
      "behavioral.introduction",
      "behavioral.conflict",
      "behavioral.your-questions",
    ]);
    expect(sampleTurns[0]).toBe(behavioral[0]);
    expect(sampleTurns.at(-1)).toBe(behavioral[2]);
    expect(behavioral[0].question).toBe("Tell me about yourself and why this role fits you.");
    expect(behavioral[2].question).toBe(
      "What questions do you have for me about the role or the team?",
    );

    const withStar = sampleReport.evaluations.filter((evaluation) => evaluation.star);
    expect(withStar.map((evaluation) => evaluation.competencyKey)).toEqual(["behavioral.conflict"]);
    const star = withStar[0].star!;
    const completeness = [star.situation, star.task, star.action, star.result].reduce(
      (sum, part) => sum + (part.rating === "clear" ? 1 : part.rating === "weak" ? 0.5 : 0),
      0,
    );
    expect(star.completeness).toBe(completeness);
  });

  it("R13 has the weighted mean of the assessed dimensions as the overall score", () => {
    const assessed = report.dimensions.filter((dimension) => dimension.assessed);
    const weighted =
      assessed.reduce((sum, dimension) => sum + dimension.weight * dimension.score!, 0) /
      assessed.reduce((sum, dimension) => sum + dimension.weight, 0);

    // A mean that ends in exactly 5 at the second decimal would round differently in the API.
    expect(Math.round(weighted * 100) % 10).not.toBe(5);
    expect(report.overall).toBe(Math.round(weighted * 10) / 10);
  });

  it("R14 R35 uses the v3 rubric and profile competencies", () => {
    expect(profile.version).toBe(3);
    expect(sampleInterview.profileVersionNumber).toBe(3);
    expect(sampleInterview.rubricVersion).toBe("2");
    expect(profile.rubric.rubricVersion).toBe("2");

    const rubric = profile.rubric.dimensions.map(({ key, displayName, weight }) => ({
      key,
      displayName,
      weight,
    }));
    expect(rubric).toHaveLength(5);
    expect(
      report.dimensions.map(({ key, displayName, weight }) => ({ key, displayName, weight })),
    ).toEqual(rubric);
    for (const evaluation of sampleReport.evaluations) {
      expect(evaluation.dimensions.map(({ key, displayName }) => ({ key, displayName }))).toEqual(
        rubric.map(({ key, displayName }) => ({ key, displayName })),
      );
    }

    const scored = [report, ...sampleReport.evaluations].flatMap((item) => item.dimensions);
    for (const dimension of scored) {
      expect(Number.isInteger(dimension.score)).toBe(true);
      expect(dimension.score).toBeGreaterThanOrEqual(1);
      expect(dimension.score).toBeLessThanOrEqual(10);
    }

    for (const item of sampleInterview.coverage) {
      expect(profile.competencies).toContainEqual(
        expect.objectContaining({ key: item.competencyKey, displayName: item.displayName }),
      );
    }
  });

  it("R16 states a gap and leaves a competency not covered", () => {
    expect(report.weaknesses.length).toBeGreaterThan(0);
    expect(missedCompetencies.length).toBeGreaterThan(0);
  });

  it("R36 is partial, has nothing to compare with and no points", () => {
    expect(sampleReport.coveragePartial).toBe(true);
    expect(sampleReport.comparable).toEqual([]);
    expect(sampleReport.signalPoints).toBeNull();

    const planned = sampleInterview.coverage.map((item) => item.competencyKey);
    for (const key of [...coveredCompetencies, ...missedCompetencies]) {
      expect(planned).toContain(key);
    }
    for (const turn of sampleTurns.filter((item) => !behavioralName(item.competencyKey))) {
      expect(coveredCompetencies).toContain(turn.competencyKey);
      expect(missedCompetencies).not.toContain(turn.competencyKey);
    }
  });

  it("R8 judges every answer at the starting level, as the API does for a fixed target", () => {
    expect(sampleInterview.startingLevel).toBe("senior");
    expect(sampleReport.assessedLevel).toBe(sampleInterview.startingLevel);
    expect(report.assessedLevel).toBe(sampleInterview.startingLevel);
    for (const evaluation of sampleReport.evaluations) {
      expect(evaluation.judgedLevel).toBe(sampleInterview.startingLevel);
    }
  });

  // InterviewPlanner: a themed 30-minute interview keeps 22 minutes for at most 4 competencies.
  it("R8 plans no more than a real 30-minute interview can", () => {
    const minutes = sampleInterview.coverage.map((item) => item.minutes);
    expect(sampleInterview.coverage.length).toBeLessThanOrEqual(4);
    expect(minutes.reduce((sum, value) => sum + value, 0)).toBe(22);
    for (const { competencyKey } of sampleInterview.coverage) {
      const followUps = sampleTurns.filter(
        (turn) => turn.competencyKey === competencyKey && turn.isFollowUp,
      );
      expect(followUps.length).toBeLessThanOrEqual(2);
    }
  });
});
