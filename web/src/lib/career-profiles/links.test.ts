import { describe, expect, it } from "vitest";

import {
  codingChallengeHref,
  competencyHubHref,
  glossaryCompetencyHref,
  interviewDrillHref,
  learningInterviewHref,
  prepBankQuestionHref,
  studyWorkspaceFormHref,
} from "./links";

describe("competencyHubHref", () => {
  it("builds the learning hub path for a profile and competency", () => {
    expect(competencyHubHref("dotnet-backend-engineer", "dotnet.efcore-data-access")).toBe(
      "/career-profiles/dotnet-backend-engineer/competencies/dotnet.efcore-data-access",
    );
  });

  it("encodes both path segments", () => {
    expect(competencyHubHref("a b/c", "x?y#z")).toBe(
      "/career-profiles/a%20b%2Fc/competencies/x%3Fy%23z",
    );
  });
});

describe("prepBankQuestionHref", () => {
  it("targets a Prep Bank question for a competency", () => {
    expect(
      prepBankQuestionHref(
        "dotnet-backend-engineer",
        "dotnet.async-concurrency",
        "dotnet-backend-engineer:dotnet.async-concurrency:junior:1",
      ),
    ).toBe(
      "/drills?profile=dotnet-backend-engineer&competency=dotnet.async-concurrency&question=dotnet-backend-engineer%3Adotnet.async-concurrency%3Ajunior%3A1#prep-bank",
    );
  });

  it("omits the question parameter when the id is absent or blank", () => {
    const expected = "/drills?profile=dotnet-backend-engineer&competency=dotnet.async-concurrency#prep-bank";
    expect(prepBankQuestionHref("dotnet-backend-engineer", "dotnet.async-concurrency")).toBe(expected);
    expect(prepBankQuestionHref("dotnet-backend-engineer", "dotnet.async-concurrency", null)).toBe(
      expected,
    );
    expect(prepBankQuestionHref("dotnet-backend-engineer", "dotnet.async-concurrency", undefined)).toBe(
      expected,
    );
    expect(prepBankQuestionHref("dotnet-backend-engineer", "dotnet.async-concurrency", "")).toBe(
      expected,
    );
  });

  it("encodes every query value", () => {
    expect(prepBankQuestionHref("a/b c", "x:y", "p:q/r")).toBe(
      "/drills?profile=a%2Fb%20c&competency=x%3Ay&question=p%3Aq%2Fr#prep-bank",
    );
  });
});

describe("interviewDrillHref", () => {
  it("targets an Interview Drill for a profile", () => {
    expect(interviewDrillHref("ai-engineer", "ai-rag-retrieval-quality")).toBe(
      "/drills?profile=ai-engineer&drill=ai-rag-retrieval-quality",
    );
  });

  it("encodes the query values", () => {
    expect(interviewDrillHref("a/b c", "x:y/z")).toBe(
      "/drills?profile=a%2Fb%20c&drill=x%3Ay%2Fz",
    );
  });
});

describe("codingChallengeHref", () => {
  it("targets a Coding Lab challenge and its anchor", () => {
    expect(codingChallengeHref("keyset-page-filter")).toBe(
      "/coding?challenge=keyset-page-filter#challenge-keyset-page-filter",
    );
  });

  it("encodes the query value and keeps the raw key in the anchor", () => {
    expect(codingChallengeHref("a/b c")).toBe("/coding?challenge=a%2Fb%20c#challenge-a/b c");
  });
});

describe("glossaryCompetencyHref", () => {
  it("prefills the glossary for a profile competency", () => {
    expect(glossaryCompetencyHref("dotnet-backend-engineer", "dotnet.efcore-data-access")).toBe(
      "/glossary?profile=dotnet-backend-engineer&competency=dotnet.efcore-data-access",
    );
  });

  it("encodes the query values", () => {
    expect(glossaryCompetencyHref("a/b c", "x:y")).toBe(
      "/glossary?profile=a%2Fb%20c&competency=x%3Ay",
    );
  });
});

describe("learningInterviewHref", () => {
  it("starts a learning interview for a profile competency at a level", () => {
    expect(learningInterviewHref("ai-engineer", "senior", "ai.rag")).toBe(
      "/interviews/new?profile=ai-engineer&level=senior&mode=learning&competency=ai.rag",
    );
  });

  it("encodes profile and competency while keeping the level raw", () => {
    expect(learningInterviewHref("a/b c", "mid", "x:y")).toBe(
      "/interviews/new?profile=a%2Fb%20c&level=mid&mode=learning&competency=x%3Ay",
    );
  });
});

describe("studyWorkspaceFormHref", () => {
  it("prefills the study workspace form for a profile competency", () => {
    expect(studyWorkspaceFormHref("ai-engineer", "ai.rag")).toBe(
      "/study?profile=ai-engineer&competency=ai.rag",
    );
  });

  it("encodes the query values", () => {
    expect(studyWorkspaceFormHref("a/b c", "x:y")).toBe(
      "/study?profile=a%2Fb%20c&competency=x%3Ay",
    );
  });
});
