// @vitest-environment jsdom
import { cleanup, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import type {
  CareerProfileCompetencies,
  CareerProfileDetail,
  CareerProfileSummary,
  LearningLevel,
} from "@/lib/career-profiles/types";
import { formatManilaDate } from "@/lib/dates";
import type { SkillsProgressView } from "@/lib/progress/types";

import { CareerProfileExplorer, formatWeight } from "./career-profile-explorer";

afterEach(cleanup);

const profiles: CareerProfileSummary[] = [
  {
    key: "dotnet-backend-engineer",
    displayName: ".NET Backend Engineer",
    description: "Backend engineering on .NET.",
    currentVersion: 2,
  },
  {
    key: "ai-engineer",
    displayName: "AI Engineer",
    description: "Building production systems on language models.",
    currentVersion: 1,
  },
];

const detail: CareerProfileDetail = {
  key: "dotnet-backend-engineer",
  displayName: ".NET Backend Engineer",
  description: "Detail description for the .NET profile.",
  currentVersion: 2,
  publishedAt: "2026-12-17T12:00:00Z",
  codingCapabilities: [
    { language: "csharp", editorMode: "static-review", staticReview: true, execution: false },
    { language: "python", editorMode: "workspace", execution: true },
  ],
  rubricVersion: "1",
};

const competencies: CareerProfileCompetencies = {
  key: "dotnet-backend-engineer",
  version: 2,
  rubricVersion: "1",
  rubricDimensions: [
    { key: "technical_accuracy", displayName: "Technical Accuracy", weight: 0.35 },
    { key: "depth_of_knowledge", displayName: "Depth of Knowledge", weight: 0.25 },
  ],
  competencies: [
    {
      key: "alpha.one",
      category: "Alpha",
      displayName: "Alpha one",
      description: "First competency description",
      coverageWeight: 0.07,
      levelExpectations: {
        junior: "Alpha one junior expectation",
        mid: "Alpha one mid expectation",
        senior: "Alpha one senior expectation",
        architect: "Alpha one architect expectation",
      },
      skills: [
        { key: "skill-matched", displayName: "Matched Skill", category: "Alpha" },
        { key: "skill-missing", displayName: "Missing Skill", category: "Alpha" },
      ],
    },
    {
      key: "alpha.two",
      category: "Alpha",
      displayName: "Alpha two",
      description: "Second competency description",
      coverageWeight: 0.055,
      levelExpectations: { junior: "Alpha two junior expectation" },
      skills: [{ key: "skill-matched", displayName: "Matched Skill", category: "Alpha" }],
    },
    {
      key: "beta.one",
      category: "Beta",
      displayName: "Beta one",
      description: "Beta competency description",
      coverageWeight: 0.08,
      levelExpectations: {
        junior: "Beta junior expectation",
        mid: "Beta mid expectation",
        senior: "Beta senior expectation",
        architect: "Beta architect expectation",
      },
      skills: [],
    },
  ],
};

const skillsProgress: SkillsProgressView = {
  careerProfileKey: "dotnet-backend-engineer",
  displayName: ".NET Backend Engineer",
  profileVersionNumber: 2,
  rubricVersion: "1",
  skills: [
    {
      id: "skill-1",
      skillKey: "skill-matched",
      displayName: "Matched Skill",
      category: "Alpha",
      competencies: [],
      proficiency: "intermediate",
      source: "ai",
      confidence: "medium",
      evidenceCount: 2,
      qualifyingCount: 2,
      lastAssessedAt: "2026-12-12T00:30:00Z",
      manualExplanation: null,
      history: [],
    },
    {
      id: "skill-2",
      skillKey: "skill-other",
      displayName: "Other Skill",
      category: "Alpha",
      competencies: [],
      proficiency: null,
      source: null,
      confidence: null,
      evidenceCount: 0,
      qualifyingCount: 0,
      lastAssessedAt: null,
      manualExplanation: null,
      history: [],
    },
  ],
};

function renderExplorer(overrides: Partial<Parameters<typeof CareerProfileExplorer>[0]> = {}) {
  return render(
    <CareerProfileExplorer
      profiles={profiles}
      defaultProfileKey="dotnet-backend-engineer"
      selectedProfile={profiles[0]}
      detail={detail}
      competencies={competencies}
      skillsProgress={skillsProgress}
      selectedLevel="mid"
      {...overrides}
    />,
  );
}

describe("formatWeight", () => {
  it("formats whole and fractional percentages", () => {
    expect(formatWeight(0.07)).toBe("7%");
    expect(formatWeight(0.055)).toBe("5.5%");
    expect(formatWeight(0.25)).toBe("25%");
    expect(formatWeight(0.35)).toBe("35%");
    expect(formatWeight(0)).toBe("0%");
  });
});

describe("CareerProfileExplorer", () => {
  it("renders_profile_picker_with_descriptions_and_preserves_level", () => {
    renderExplorer();

    const picker = screen.getByRole("region", { name: "Career Profile picker" });
    for (const profile of profiles) {
      expect(within(picker).getByText(profile.displayName)).toBeTruthy();
      expect(within(picker).getByText(profile.description)).toBeTruthy();
      expect(within(picker).getByText(`Version ${profile.currentVersion}`)).toBeTruthy();
    }

    const selected = within(picker).getByRole("link", { name: /\.NET Backend Engineer/ });
    expect(selected.getAttribute("href")).toBe(
      "/career-profiles?profile=dotnet-backend-engineer&level=mid",
    );
    expect(selected.getAttribute("aria-current")).toBe("page");
    expect(
      within(picker).getByRole("link", { name: /AI Engineer/ }).getAttribute("aria-current"),
    ).toBeNull();
    expect(within(picker).getAllByText("Default")).toHaveLength(1);
  });

  it("renders_header_actions_and_level_selector", () => {
    renderExplorer();

    expect(screen.getByText(detail.description)).toBeTruthy();
    expect(screen.getByText(/Version 2 · Rubric 1 · Published/)).toBeTruthy();
    expect(screen.getByText(new RegExp(formatManilaDate(detail.publishedAt)))).toBeTruthy();

    expect(screen.getByRole("link", { name: "Start interview" }).getAttribute("href")).toBe(
      "/interviews/new?profile=dotnet-backend-engineer&level=mid",
    );
    expect(screen.getByRole("link", { name: "View progress" }).getAttribute("href")).toBe(
      "/progress?profile=dotnet-backend-engineer",
    );
    expect(screen.getByRole("link", { name: "Change default" }).getAttribute("href")).toBe(
      "/settings#developer-profile",
    );

    const levelNav = screen.getByRole("navigation", { name: "Learning level" });
    for (const [label, value] of [
      ["Junior", "junior"],
      ["Mid-level", "mid"],
      ["Senior", "senior"],
      ["Architect", "architect"],
    ] as const) {
      const link = within(levelNav).getByRole("link", { name: label });
      expect(link.getAttribute("href")).toBe(
        `/career-profiles?profile=dotnet-backend-engineer&level=${value}`,
      );
      expect(link.getAttribute("aria-current")).toBe(value === "mid" ? "page" : null);
    }
  });

  it("renders_rubric_dimensions_with_formatted_weights", () => {
    renderExplorer();

    expect(screen.getByText("Technical Accuracy")).toBeTruthy();
    expect(screen.getByText("35%")).toBeTruthy();
    expect(screen.getByText("Depth of Knowledge")).toBeTruthy();
    expect(screen.getByText("25%")).toBeTruthy();
  });

  it("renders_empty_rubric_message", () => {
    renderExplorer({ competencies: { ...competencies, rubricDimensions: [] } });

    expect(screen.getByText("No rubric dimensions are published for this profile.")).toBeTruthy();
  });

  it("renders_coding_capabilities_with_execution_note", () => {
    renderExplorer();

    expect(screen.getByText("Coding capability")).toBeTruthy();
    expect(screen.getByText("csharp")).toBeTruthy();
    expect(screen.getByText("static-review")).toBeTruthy();
    expect(screen.getByText("Static review only")).toBeTruthy();
    expect(screen.getByText("python")).toBeTruthy();
    expect(screen.getByText("workspace")).toBeTruthy();
    expect(screen.getByText("Verified test execution")).toBeTruthy();
  });

  it("renders_lenient_coding_capabilities_and_omits_malformed_entries", () => {
    renderExplorer({
      detail: {
        ...detail,
        codingCapabilities: [null, "bad", { language: "csharp", execution: false, editorMode: 7 }],
      },
    });

    expect(screen.getByText("csharp")).toBeTruthy();
    expect(screen.queryByText("Static review only")).toBeTruthy();
    expect(screen.queryByText(/bad/)).toBeNull();
  });

  it("renders_no_coding_section_when_empty", () => {
    renderExplorer({ detail: { ...detail, codingCapabilities: [] } });

    expect(screen.queryByText("Coding capability")).toBeNull();
  });

  it("groups_competencies_by_category_with_category_totals_and_selected_expectation", () => {
    renderExplorer();

    const headings = screen
      .getAllByRole("heading", { level: 3 })
      .map((heading) => heading.textContent);
    expect(headings).toEqual(["Alpha", "Beta"]);
    expect(screen.getByText("12.5% coverage")).toBeTruthy();
    expect(screen.getByText("8% coverage")).toBeTruthy();

    const competencyHeadings = screen
      .getAllByRole("heading", { level: 4 })
      .map((heading) => heading.textContent);
    expect(competencyHeadings).toEqual(["Alpha one", "Alpha two", "Beta one"]);
    expect(screen.getByText("First competency description")).toBeTruthy();
    expect(screen.getByText("Alpha one mid expectation")).toBeTruthy();
    expect(screen.getByText("No expectation published for this level.")).toBeTruthy();
    expect(screen.getAllByText("7%").length).toBeGreaterThan(0);
    expect(screen.getAllByText("5.5%").length).toBeGreaterThan(0);
  });

  it("renders_each_level_expectation", () => {
    const expectations: Record<LearningLevel, string> = {
      junior: "Alpha one junior expectation",
      mid: "Alpha one mid expectation",
      senior: "Alpha one senior expectation",
      architect: "Alpha one architect expectation",
    };

    for (const [level, expectation] of Object.entries(expectations) as [LearningLevel, string][]) {
      const { unmount } = renderExplorer({ selectedLevel: level });
      expect(screen.getByText(expectation)).toBeTruthy();
      unmount();
    }
  });

  it("joins_skills_to_progress_by_key_and_shows_not_assessed", () => {
    renderExplorer();

    const alphaOne = screen.getByRole("heading", { level: 4, name: "Alpha one" }).closest("[data-slot='card']");
    expect(alphaOne).toBeTruthy();
    const card = alphaOne as HTMLElement;
    expect(within(card).getByText("Matched Skill")).toBeTruthy();
    expect(within(card).getByText("Intermediate")).toBeTruthy();
    expect(within(card).getByText("Missing Skill")).toBeTruthy();
    expect(within(card).getByText("Not yet assessed")).toBeTruthy();
  });

  it("renders_skills_without_proficiency_when_progress_is_missing", () => {
    renderExplorer({ skillsProgress: null });

    expect(screen.getAllByText("Matched Skill")).toHaveLength(2);
    expect(screen.queryByText("Intermediate")).toBeNull();
    expect(screen.queryByText("Not yet assessed")).toBeNull();
  });

  it("renders_empty_skills_and_empty_competencies_messages", () => {
    renderExplorer();
    expect(screen.getByText("No linked skills are published.")).toBeTruthy();

    cleanup();
    renderExplorer({ competencies: { ...competencies, competencies: [] } });
    expect(screen.getByText("No competencies are published for this profile.")).toBeTruthy();
  });
});
