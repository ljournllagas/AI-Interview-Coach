import { describe, expect, it } from "vitest";

import type { PrepBriefView } from "@/lib/prep-briefs/types";

import { normalizeStudyLinks } from "./study-links";

function brief(overrides: Partial<PrepBriefView> = {}): PrepBriefView {
  return {
    id: "brief-1",
    jobDescriptionId: "job-1",
    jobDescriptionVersionId: "version-1",
    jobDescriptionTitle: "Backend Engineer",
    jobDescriptionVersionNumber: 1,
    resumeId: null,
    resumeVersionId: null,
    resumeName: null,
    resumeVersionNumber: null,
    careerProfileKey: "dotnet-backend-engineer",
    careerProfileDisplayName: ".NET Backend Engineer",
    content: {
      summary: "Summary.",
      requirements: [
        {
          requirement: "C# and .NET",
          importance: "required",
          status: "strong",
          resumeEvidence: "r",
          interviewEvidence: "i",
          action: "a",
        },
      ],
      gaps: [{ title: "Gap", priority: "high", why: "w", action: "a" }],
      likelyQuestions: [],
      studyActions: ["Action."],
    },
    createdAt: "2026-12-16T00:00:00Z",
    updatedAt: "2026-12-16T00:00:00Z",
    recommendedCodingChallengeKey: null,
    recommendedCodingChallenges: [],
    ...overrides,
  };
}

const valid = {
  section: "gap",
  index: 0,
  competencyKey: "k1",
  competencyDisplayName: "Name 1",
} as const;

describe("normalizeStudyLinks", () => {
  it("returns_empty_map_for_missing_or_non_array", () => {
    expect(normalizeStudyLinks(brief({ studyLinks: undefined })).size).toBe(0);
    expect(normalizeStudyLinks(brief({ studyLinks: null as never })).size).toBe(0);
    expect(normalizeStudyLinks(brief({ studyLinks: "x" as never })).size).toBe(0);
    expect(normalizeStudyLinks(brief({ studyLinks: {} as never })).size).toBe(0);
  });

  it("keeps_valid_entries_keyed_by_section_and_index", () => {
    const links = normalizeStudyLinks(
      brief({
        studyLinks: [
          {
            section: "gap",
            index: 0,
            competencyKey: "k1",
            competencyDisplayName: "Name 1",
          },
        ],
      }),
    );

    expect(links.get("gap:0")).toEqual(valid);
  });

  it("drops_invalid_entries", () => {
    const links = normalizeStudyLinks(
      brief({
        studyLinks: [
          { ...valid, section: "likely_question" } as never,
          { ...valid, index: 1.5 },
          { ...valid, index: -1 },
          { ...valid, index: 5 },
          { ...valid, competencyKey: "  " },
          { ...valid, competencyKey: 5 } as never,
          { ...valid, competencyDisplayName: "" },
          { section: "gap", index: 0, competencyKey: "k2" } as never,
          null as never,
        ],
      }),
    );

    expect(links.size).toBe(0);
  });

  it("first_valid_duplicate_wins_after_dropping_invalid", () => {
    const links = normalizeStudyLinks(
      brief({
        studyLinks: [
          { ...valid, competencyKey: " " },
          { ...valid, competencyKey: "k2", competencyDisplayName: "Two" },
          { ...valid, competencyKey: "k3", competencyDisplayName: "Three" },
        ],
      }),
    );

    expect(links.get("gap:0")?.competencyKey).toBe("k2");
  });

  it("index_range_uses_matching_list", () => {
    const links = normalizeStudyLinks(
      brief({
        studyLinks: [
          {
            section: "requirement",
            index: 0,
            competencyKey: "k1",
            competencyDisplayName: "Name 1",
          },
          {
            section: "study_action",
            index: 1,
            competencyKey: "k2",
            competencyDisplayName: "Name 2",
          },
        ],
      }),
    );

    expect(links.get("requirement:0")?.competencyKey).toBe("k1");
    expect(links.has("study_action:1")).toBe(false);
  });
});
