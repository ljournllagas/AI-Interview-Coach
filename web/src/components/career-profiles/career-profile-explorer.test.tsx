// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AiAccessProvider } from "@/components/ai/ai-access-provider";
import { apiFetch, invalidateBootstrap } from "@/lib/api/client";

import type {
  CareerProfileCompetencies,
  CareerProfileDetail,
  CareerProfileRubricStudy,
  CareerProfileSummary,
  CompetencyView,
  LearningLevel,
} from "@/lib/career-profiles/types";
import type { CodingChallenge } from "@/lib/coding/types";
import { formatManilaDate } from "@/lib/dates";
import type { SkillProgressView, SkillsProgressView } from "@/lib/progress/types";

import { difficultyLabel, formatWeight, languageLabel } from "@/lib/career-profiles/presentation";
import {
  CareerProfileExplorer,
  learningPriorities,
  proficiencyRank,
} from "./career-profile-explorer";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);
const invalidateBootstrapMock = vi.mocked(invalidateBootstrap);

beforeEach(() => {
  apiFetchMock.mockReset();
  invalidateBootstrapMock.mockReset();
});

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

const codingChallenges: CodingChallenge[] = [
  {
    key: "distinct-in-order",
    title: "Distinct in order",
    language: "csharp",
    careerProfileKey: "dotnet-backend-engineer",
    careerProfileDisplayName: ".NET Backend Engineer",
    description: "Remove duplicates.",
    starterCode: "",
    difficulty: "easy",
    competencyKeys: ["dotnet.code-quality-review"],
    examples: [{ input: "Solution.DistinctInOrder(new[] { 1, 1 })", output: "[1]", explanation: "Removes duplicates." }],
    hints: ["Hint one.", "Hint two.", "Hint three."],
  },
  {
    key: "paginate-window",
    title: "Paginate window",
    language: "csharp",
    careerProfileKey: "dotnet-backend-engineer",
    careerProfileDisplayName: ".NET Backend Engineer",
    description: "Paginate a window.",
    starterCode: "",
    difficulty: "medium",
    competencyKeys: ["dotnet.api-design-validation"],
    examples: [{ input: "Solution.Paginate(10, 1, 5)", output: "[0,5]", explanation: "Returns the window." }],
    hints: ["Hint one.", "Hint two.", "Hint three."],
  },
  {
    key: "top-k-tokens",
    title: "Top K tokens",
    language: "python",
    careerProfileKey: "ai-engineer",
    careerProfileDisplayName: "AI Engineer",
    description: "Count tokens.",
    starterCode: "",
    difficulty: "easy",
    competencyKeys: ["ai.python-engineering"],
    examples: [{ input: "top_k_tokens(\"a b\", 1)", output: "[\"a\"]", explanation: "Picks the top token." }],
    hints: ["Hint one.", "Hint two.", "Hint three."],
  },
];

function renderExplorer(overrides: Partial<Parameters<typeof CareerProfileExplorer>[0]> = {}) {
  return render(
    <CareerProfileExplorer
      profiles={profiles}
      primaryProfileKey="dotnet-backend-engineer"
      selectedProfileKeys={["dotnet-backend-engineer"]}
      selectedProfile={profiles[0]}
      detail={detail}
      competencies={competencies}
      skillsProgress={skillsProgress}
      selectedLevel="mid"
      codingChallenges={[]}
      rubricStudy={null}
      {...overrides}
    />,
  );
}

function renderExplorerLimited(
  overrides: Partial<Parameters<typeof CareerProfileExplorer>[0]> = {},
) {
  return render(
    <AiAccessProvider
      initialAiAccess={{
        keyState: "missing",
        keySource: "none",
        maskedKey: null,
        tier: null,
        limitedMode: true,
        aiAvailable: false,
      }}
      initialAiConsentState="current"
    >
      <CareerProfileExplorer
        profiles={profiles}
        primaryProfileKey="dotnet-backend-engineer"
        selectedProfileKeys={["dotnet-backend-engineer"]}
        selectedProfile={profiles[0]}
        detail={detail}
        competencies={competencies}
        skillsProgress={skillsProgress}
        selectedLevel="mid"
        codingChallenges={[]}
        rubricStudy={null}
        {...overrides}
      />
    </AiAccessProvider>,
  );
}

function skillEntry(
  skillKey: string,
  proficiency: string | null,
  overrides: Partial<SkillProgressView> = {},
): SkillProgressView {
  return {
    id: `id-${skillKey}`,
    skillKey,
    displayName: `${skillKey} display`,
    category: "Alpha",
    competencies: [],
    proficiency,
    source: "ai",
    confidence: "medium",
    evidenceCount: 1,
    qualifyingCount: 1,
    lastAssessedAt: "2026-12-12T00:30:00Z",
    manualExplanation: null,
    history: [],
    ...overrides,
  };
}

function progressWith(entries: SkillProgressView[]): SkillsProgressView {
  return { ...skillsProgress, skills: entries };
}

function competency(
  key: string,
  weight: number,
  skillKeys: string[],
): CompetencyView {
  return {
    key,
    category: "Alpha",
    displayName: key,
    description: `${key} description`,
    coverageWeight: weight,
    levelExpectations: { mid: `${key} mid expectation` },
    skills: skillKeys.map((skillKey) => ({
      key: skillKey,
      displayName: `${skillKey} display`,
      category: "Alpha",
    })),
  };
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
  it("renders_compact_profile_picker_cards_and_preserves_level", () => {
    renderExplorer();

    const picker = screen.getByRole("region", { name: "Career Profile picker" });
    for (const profile of profiles) {
      expect(within(picker).getByRole("link", { name: new RegExp(profile.displayName.replace(".", "\\.")) })).toBeTruthy();
      expect(within(picker).queryByText(profile.description)).toBeNull();
      expect(within(picker).queryByText(`Version ${profile.currentVersion}`)).toBeNull();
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

  it("adds an unselected profile to the user selections and invalidates bootstrap", async () => {
    apiFetchMock.mockResolvedValue({ profiles: [] } as never);
    renderExplorer();

    const picker = screen.getByRole("region", { name: "Career Profile picker" });
    expect(within(picker).getAllByRole("button", { name: "Add to my profiles" })).toHaveLength(1);
    // The action sits inside its tile, pinned to the tile's bottom edge.
    const addButton = within(picker).getByRole("button", { name: "Add to my profiles" });
    const tile = addButton.closest("[data-profile-tile]") as HTMLElement;
    expect(tile.className).toContain("rounded-tile");
    expect(tile.className).toContain("border");
    expect(within(tile).getByRole("link", { name: /AI Engineer/ })).toBeTruthy();
    expect(addButton.className).toContain("mt-auto");
    fireEvent.click(within(picker).getByRole("button", { name: "Add to my profiles" }));

    await waitFor(() => expect(apiFetchMock).toHaveBeenCalled());
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/career-profile-selections", {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        profileKeys: ["dotnet-backend-engineer", "ai-engineer"],
        primaryProfileKey: "dotnet-backend-engineer",
      }),
    });
    expect(invalidateBootstrapMock).toHaveBeenCalled();
    await waitFor(() =>
      expect(within(picker).queryByRole("button", { name: "Add to my profiles" })).toBeNull(),
    );
  });

  it("renders_header_actions_and_level_selector", () => {
    renderExplorer();

    expect(screen.getByText(detail.description)).toBeTruthy();
    expect(screen.getByText(/Version 2 · Rubric 1 · Published/)).toBeTruthy();
    expect(screen.getByText(new RegExp(formatManilaDate(detail.publishedAt)))).toBeTruthy();

    const startInterview = screen.getByRole("link", { name: "Start interview" });
    expect(startInterview.getAttribute("href")).toBe(
      "/interviews/new?profile=dotnet-backend-engineer&level=mid",
    );
    expect(startInterview.className.split(/\s+/)).toContain("bg-primary");
    const drills = screen.getByRole("link", { name: "Interview Drills" });
    expect(drills.getAttribute("href")).toBe("/drills?profile=dotnet-backend-engineer");
    expect(drills.className).toContain("bg-surface");
    expect(
      startInterview.compareDocumentPosition(drills) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(screen.getByRole("link", { name: "View progress" }).getAttribute("href")).toBe(
      "/progress?profile=dotnet-backend-engineer",
    );
    expect(screen.getByRole("link", { name: "Manage profiles" }).getAttribute("href")).toBe(
      "/settings#career-profiles",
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

  it("makes Interview Drills the solid primary and the key link outline for limited users", () => {
    renderExplorerLimited();

    expect(screen.queryByRole("link", { name: "Start interview" })).toBeNull();
    const unlock = screen.getByRole("link", { name: "Add Gemini API key" });
    expect(unlock.getAttribute("href")).toBe("/settings#gemini-key");
    expect(unlock.className.split(/\s+/)).toContain("bg-surface");
    expect(unlock.className.split(/\s+/)).not.toContain("bg-primary");
    // Wraps inside its half of a narrow screen.
    expect(unlock.className.split(/\s+/)).toContain("whitespace-normal");
    expect(unlock.className.split(/\s+/)).not.toContain("whitespace-nowrap");
    const drills = screen.getByRole("link", { name: "Interview Drills" });
    expect(drills.getAttribute("href")).toBe("/drills?profile=dotnet-backend-engineer");
    expect(drills.className.split(/\s+/)).toContain("bg-primary");
    expect(
      drills.compareDocumentPosition(unlock) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    const solid = [...document.querySelectorAll("a[data-slot='button'], button[data-slot='button']")].filter(
      (element) => element.classList.contains("bg-primary"),
    );
    expect(solid).toHaveLength(1);
    expect(solid[0].textContent).toContain("Interview Drills");
  });

  it("offers Review AI consent when only consent blocks AI", () => {
    render(
      <AiAccessProvider
        initialAiAccess={{
          keyState: "active",
          keySource: "personal",
          maskedKey: "••••••••1234",
          tier: "paid",
          limitedMode: false,
          aiAvailable: false,
        }}
        initialAiConsentState="never"
      >
        <CareerProfileExplorer
          profiles={profiles}
          primaryProfileKey="dotnet-backend-engineer"
          selectedProfileKeys={["dotnet-backend-engineer"]}
          selectedProfile={profiles[0]}
          detail={detail}
          competencies={competencies}
          skillsProgress={skillsProgress}
          selectedLevel="mid"
          codingChallenges={[]}
          rubricStudy={null}
        />
      </AiAccessProvider>,
    );

    const consent = screen.getByRole("link", { name: "Review AI consent" });
    expect(consent.getAttribute("href")).toBe("/settings#privacy");
    expect(consent.className.split(/\s+/)).toContain("bg-surface");
    expect(consent.className.split(/\s+/)).not.toContain("bg-primary");
    expect(screen.queryByRole("link", { name: "Add Gemini API key" })).toBeNull();
    const drills = screen.getByRole("link", { name: "Interview Drills" });
    expect(drills.className.split(/\s+/)).toContain("bg-primary");
    expect(
      drills.compareDocumentPosition(consent) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
  });

  it("renders_rubric_dimensions_with_formatted_weights", () => {
    renderExplorer();

    expect(screen.getByText("Technical Accuracy")).toBeTruthy();
    expect(screen.getByText("35%")).toBeTruthy();
    expect(screen.getByText("Depth of Knowledge")).toBeTruthy();
    expect(screen.getByText("25%")).toBeTruthy();
  });

  it("uses_readable_measures_for_explanatory_copy", () => {
    renderExplorer();

    const expectations = screen.getByText(/Expectations below reflect the/);
    expect(expectations.className).toContain("text-sm");
    expect(expectations.className).toContain("max-w-prose");
    const startHere = screen.getByText(/Start here: the topics that carry/);
    expect(startHere.className).toContain("text-sm");
    expect(startHere.className).toContain("max-w-prose");
    const rubricHint = screen.getByText("How your answers are scored overall.");
    expect(rubricHint.className).toContain("text-sm");
    expect(rubricHint.className).toContain("max-w-prose");
  });

  it("renders_empty_rubric_message", () => {
    renderExplorer({ competencies: { ...competencies, rubricDimensions: [] } });

    expect(screen.getByText("No rubric dimensions are published for this profile.")).toBeTruthy();
  });

  it("renders_rubric_scoring_guide_when_available", () => {
    const rubricStudy: CareerProfileRubricStudy = {
      key: "dotnet-backend-engineer",
      version: 2,
      rubricVersion: "1",
      dimensions: [
        {
          key: "technical_accuracy",
          displayName: "Technical Accuracy",
          weight: 0.35,
          evidenceRequirement: "A checkable technical claim.",
          anchors: [
            { band: "1-2", description: "Wrong claims." },
            { band: "7-8", description: "Correct with edge cases." },
          ],
        },
      ],
    };
    renderExplorer({ rubricStudy });

    // R39: the chevron pattern, not the native triangle.
    for (const label of ["Scoring guide for Technical Accuracy", "Profile details"]) {
      const summary = screen.getByText(label);
      expect(summary.classList.contains("list-none")).toBe(true);
      expect(summary.querySelector("svg")).toBeTruthy();
    }
    expect(screen.getByText("Evidence: A checkable technical claim.")).toBeTruthy();
    const items = screen
      .getByText("Scoring guide for Technical Accuracy")
      .closest("details")
      ?.querySelectorAll("li");
    expect([...(items ?? [])].map((item) => item.textContent)).toEqual([
      "1-2: Wrong claims.",
      "7-8: Correct with edge cases.",
    ]);
    expect(screen.queryByText("Scoring guide for Depth of Knowledge")).toBeNull();
  });

  it("omits_blank_scoring_guide_parts_and_fully_empty_guides", () => {
    const rubricStudy: CareerProfileRubricStudy = {
      key: "dotnet-backend-engineer",
      version: 2,
      rubricVersion: "1",
      dimensions: [
        {
          key: "technical_accuracy",
          displayName: "Technical Accuracy",
          weight: 0.35,
          evidenceRequirement: "Evidence line.",
          anchors: [],
        },
        {
          key: "depth_of_knowledge",
          displayName: "Depth of Knowledge",
          weight: 0.25,
          evidenceRequirement: "   ",
          anchors: [
            { band: "5-6", description: "Explains main mechanism." },
            { band: "9-10", description: "Connects layers." },
          ],
        },
      ],
    };
    renderExplorer({ rubricStudy });

    const technical = screen
      .getByText("Scoring guide for Technical Accuracy")
      .closest("details") as HTMLElement;
    expect(within(technical).getByText("Evidence: Evidence line.")).toBeTruthy();
    expect(within(technical).queryByRole("list")).toBeNull();

    const depth = screen
      .getByText("Scoring guide for Depth of Knowledge")
      .closest("details") as HTMLElement;
    expect(within(depth).queryByText(/Evidence:/)).toBeNull();
    expect(within(depth).getAllByRole("listitem").map((item) => item.textContent)).toEqual([
      "5-6: Explains main mechanism.",
      "9-10: Connects layers.",
    ]);

    cleanup();
    renderExplorer({
      rubricStudy: {
        ...rubricStudy,
        dimensions: [
          {
            key: "technical_accuracy",
            displayName: "Technical Accuracy",
            weight: 0.35,
            evidenceRequirement: " ",
            anchors: [],
          },
        ],
      },
    });
    expect(screen.queryByText("Scoring guide for Technical Accuracy")).toBeNull();
  });

  it("omits_scoring_guides_when_rubric_study_is_missing_or_unmatched", () => {
    renderExplorer();
    expect(screen.queryByText(/Scoring guide for/)).toBeNull();

    cleanup();
    renderExplorer({
      rubricStudy: {
        key: "dotnet-backend-engineer",
        version: 2,
        rubricVersion: "1",
        dimensions: [
          {
            key: "other_dimension",
            displayName: "Other",
            weight: 0.5,
            evidenceRequirement: "Other evidence.",
            anchors: [],
          },
        ],
      },
    });
    expect(screen.queryByText(/Scoring guide for/)).toBeNull();
  });

  it("renders_coding_capabilities_with_execution_note", () => {
    renderExplorer();

    expect(screen.getByText("Coding capability")).toBeTruthy();
    expect(screen.getByText("C#")).toBeTruthy();
    const staticPill = screen.getByText("Static review only");
    expect(staticPill.className).toContain("w-fit");
    expect(screen.getByText("Python")).toBeTruthy();
    const verifiedPill = screen.getByText("Verified test execution");
    expect(verifiedPill.className).toContain("w-fit");
    expect(screen.queryByText("static-review")).toBeNull();
  });

  it("renders_lenient_coding_capabilities_and_omits_malformed_entries", () => {
    renderExplorer({
      detail: {
        ...detail,
        codingCapabilities: [null, "bad", { language: "csharp", execution: false, editorMode: 7 }],
      },
    });

    expect(screen.getByText("C#")).toBeTruthy();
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

  it("renders_practice_links_for_priorities_and_competencies", () => {
    renderExplorer({ selectedLevel: "senior" });

    const priorityLink = screen.getByRole("link", {
      name: "Practice Beta one with a learning interview",
    });
    expect(priorityLink.getAttribute("href")).toBe(
      "/interviews/new?profile=dotnet-backend-engineer&level=senior&mode=learning&competency=beta.one",
    );

    const competencyLinks = screen.getAllByRole("link", {
      name: "Practice Alpha one with a learning interview",
    });
    expect(competencyLinks.length).toBeGreaterThanOrEqual(2);
    for (const link of competencyLinks) {
      expect(link.getAttribute("href")).toBe(
        "/interviews/new?profile=dotnet-backend-engineer&level=senior&mode=learning&competency=alpha.one",
      );
    }

    const priorityStudyLinks = screen.getAllByRole("link", {
      name: "Open or create study workspace for Beta one",
    });
    expect(priorityStudyLinks[0].getAttribute("href")).toBe(
      "/study?profile=dotnet-backend-engineer&competency=beta.one",
    );
    const competencyStudyLinks = screen.getAllByRole("link", {
      name: "Open or create study workspace for Alpha one",
    });
    expect(competencyStudyLinks.length).toBeGreaterThanOrEqual(2);
    for (const link of competencyStudyLinks) {
      expect(link.getAttribute("href")).toBe(
        "/study?profile=dotnet-backend-engineer&competency=alpha.one",
      );
    }

    const hubLinks = screen.getAllByRole("link", { name: "Open competency hub for Alpha one" });
    expect(hubLinks).toHaveLength(1);
    expect(hubLinks[0].textContent).toContain("Open competency hub");
    for (const link of hubLinks) {
      expect(link.getAttribute("href")).toBe(
        "/career-profiles/dotnet-backend-engineer/competencies/alpha.one",
      );
    }
    expect(
      screen
        .getByRole("link", { name: "Open competency hub for Beta one" })
        .getAttribute("href"),
    ).toBe("/career-profiles/dotnet-backend-engineer/competencies/beta.one");
  });

  it("links limited users to the key-free Prep Bank for each competency", () => {
    renderExplorerLimited();

    expect(screen.queryByRole("link", { name: /with a learning interview/ })).toBeNull();
    const links = screen.getAllByRole("link", { name: "Practice Alpha one with Prep Bank questions" });
    expect(links).toHaveLength(2);
    for (const link of links) {
      expect(link.getAttribute("href")).toBe(
        "/drills?view=prep-bank&profile=dotnet-backend-engineer&competency=alpha.one",
      );
    }
  });

  it("collapses the profile chooser and returns focus to it after a pick", () => {
    renderExplorer();

    const picker = screen.getByRole("region", { name: "Career Profile picker" });
    const disclosure = picker.querySelector("details") as HTMLDetailsElement;
    const summary = disclosure.querySelector("summary") as HTMLElement;
    expect(disclosure.open).toBe(false);
    expect(summary.textContent).toBe("Profile: .NET Backend EngineerChange profile");

    disclosure.open = true;
    fireEvent.click(within(picker).getByRole("link", { name: /AI Engineer/ }));

    expect(disclosure.open).toBe(false);
    expect(document.activeElement).toBe(summary);
  });

  it("keeps closed competency summaries within the compact card height", () => {
    renderExplorer();

    const summary = screen
      .getAllByText("Alpha one")
      .map((element) => element.closest("summary"))
      .find(Boolean) as HTMLElement;
    expect(summary).toBeTruthy();
    expect(summary.className).toContain("min-h-14");
    const card = summary.closest("[data-slot='card']") as HTMLElement;
    expect(card).toBeTruthy();
    expect(card.className).toContain("py-0");
    expect(card.className).toContain("gap-0");
  });

  it("ranks_learning_priorities_with_rounding_ties_and_null_progress", () => {
    expect(proficiencyRank("beginner")).toBe(1);
    expect(proficiencyRank("basic")).toBe(2);
    expect(proficiencyRank("intermediate")).toBe(3);
    expect(proficiencyRank("advanced")).toBe(4);
    expect(proficiencyRank("expert")).toBe(5);
    expect(proficiencyRank(null)).toBe(0);
    expect(proficiencyRank(undefined)).toBe(0);
    expect(proficiencyRank("certain")).toBe(0);
    expect(languageLabel("csharp")).toBe("C#");
    expect(languageLabel("python")).toBe("Python");
    expect(languageLabel("kotlin")).toBe("kotlin");
    expect(difficultyLabel("easy")).toBe("Easy");
    expect(difficultyLabel("medium")).toBe("Medium");
    expect(difficultyLabel("hard")).toBe("Hard");

    const views = [
      competency("a", 0.08, ["s-beginner", "s-unassessed"]),
      competency("b", 0.06, ["s-expert"]),
      competency("c", 0.05, ["s-intermediate"]),
      competency("d", 0.05, ["s-expert", "s-expert"]),
      competency("e", 0.05, []),
      competency("f", 0.04, ["s-beginner", "s-advanced"]),
      competency("g", 0.04, ["s-basic", "s-intermediate"]),
    ];
    const progress = progressWith([
      skillEntry("s-beginner", "beginner"),
      skillEntry("s-expert", "expert"),
      skillEntry("s-intermediate", "intermediate"),
      skillEntry("s-advanced", "advanced"),
      skillEntry("s-basic", "basic"),
    ]);

    const ranked = learningPriorities(views, progress);
    expect(ranked.map((item) => item.competencyKey)).toEqual(["a", "c", "f", "g"]);
    expect(ranked[0]).toMatchObject({
      coverageWeight: 0.08,
      assessedCount: 1,
      skillCount: 2,
      priority: 0.072,
    });
    expect(ranked[2].priority).toBe(ranked[3].priority);

    const noProgress = learningPriorities(views, null);
    expect(noProgress.map((item) => item.competencyKey)).toEqual([
      "a",
      "b",
      "c",
      "d",
      "f",
      "g",
    ]);
    expect(noProgress[0]).toMatchObject({ priority: 0.08, assessedCount: 0, skillCount: 2 });

    const roundingTie = [
      competency("h", 0.04, ["s-beginner", "s-intermediate"]),
      competency("i", 0.04, ["s-basic", "s-basic"]),
    ];
    const tied = learningPriorities(roundingTie, progress);
    expect(tied.map((item) => item.competencyKey)).toEqual(["h", "i"]);
    expect(tied[0].priority).toBe(tied[1].priority);
  });

  it("renders_suggested_learning_order_card_with_top_three", () => {
    const views = [
      competency("Priority one", 0.08, ["s-beginner", "s-unassessed"]),
      competency("Priority two", 0.05, ["s-intermediate"]),
      competency("Priority three", 0.04, ["s-beginner", "s-advanced"]),
      competency("Priority four", 0.04, ["s-basic", "s-intermediate"]),
      competency("No skills", 0.09, []),
    ];
    renderExplorer({
      competencies: { ...competencies, competencies: views },
      skillsProgress: progressWith([
        skillEntry("s-beginner", "beginner"),
        skillEntry("s-intermediate", "intermediate"),
        skillEntry("s-advanced", "advanced"),
        skillEntry("s-basic", "basic"),
      ]),
    });

    const suggested = screen
      .getByRole("heading", { name: "Suggested learning order" })
      .closest("[data-slot='card']") as HTMLElement;
    expect(within(suggested).getByText("Priority one")).toBeTruthy();
    expect(within(suggested).getByText("Priority two")).toBeTruthy();
    expect(within(suggested).getByText("Priority three")).toBeTruthy();
    expect(within(suggested).queryByText("Priority four")).toBeNull();
    expect(within(suggested).queryByText("No skills")).toBeNull();
    expect(
      within(suggested).getByText(/Alpha · 8% coverage · 1 of 2 linked skills assessed/),
    ).toBeTruthy();
    expect(
      within(suggested).getByRole("button", { name: "Save suggested priorities" }),
    ).toBeTruthy();
    expect(screen.getAllByRole("heading", { level: 3 }).map((heading) => heading.textContent)).toEqual([
      "Alpha",
    ]);
    expect(screen.getAllByRole("heading", { level: 4 }).map((heading) => heading.textContent)).toEqual([
      "Priority one",
      "Priority two",
      "Priority three",
      "Priority four",
      "No skills",
    ]);
  });

  const levelRow = {
    competencyKey: "alpha.one",
    displayName: "Alpha one",
    status: "not-practiced" as const,
    rated: 0,
    total: 1,
    needsPractice: 0,
    weakOnlyIn: [],
    href: "/drills?profile=dotnet-backend-engineer&drill=d1",
    questionId: "q1",
    drillId: null,
    drillHref: null,
  };

  it("replaces_the_learning_order_with_the_level_list_and_keeps_study_and_save", () => {
    renderExplorer({ levelRows: [levelRow] });

    expect(screen.queryByRole("heading", { name: "Suggested learning order" })).toBeNull();
    const card = screen
      .getByRole("heading", { name: "Practice for Mid-level" })
      .closest("[data-slot='card']") as HTMLElement;
    const next = within(card).getByRole("link", { name: "Practice next: Alpha one" });
    expect(next.className).toContain("border-border-control");
    expect(next.className).not.toContain("bg-primary ");
    expect(
      within(card)
        .getByRole("link", { name: "Open or create study workspace for Alpha one" })
        .getAttribute("href"),
    ).toBe("/study?profile=dotnet-backend-engineer&competency=alpha.one");
    const line = within(card).getByText(
      "Your learning plan ranks by assessed evidence and exam weight.",
    );
    const save = within(card).getByRole("button", { name: "Save suggested priorities" });
    expect(line.compareDocumentPosition(save) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  it("opens_the_level_question_from_prep_bank_links_without_ai", () => {
    renderExplorerLimited({ levelRows: [levelRow] });

    const links = screen.getAllByRole("link", {
      name: "Practice Alpha one with Prep Bank questions",
    });
    expect(links.map((link) => link.getAttribute("href"))).toEqual([
      "/drills?profile=dotnet-backend-engineer&competency=alpha.one&question=q1#prep-bank",
    ]);
  });

  it("renders_no_priorities_message_when_all_skills_are_expert_or_missing", () => {
    renderExplorer({
      competencies: {
        ...competencies,
        competencies: [competency("Mastered skill", 0.08, ["s-expert"])],
      },
      skillsProgress: progressWith([skillEntry("s-expert", "expert")]),
    });

    expect(
      screen.getByText("No learning priorities identified from the current skill profile."),
    ).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Save suggested priorities" })).toBeNull();
  });

  it("renders_skill_evidence_details", () => {
    renderExplorer({
      skillsProgress: progressWith([
        skillEntry("skill-matched", "advanced", {
          evidenceCount: 4,
          confidence: "medium",
          lastAssessedAt: "2026-12-12T00:30:00Z",
        }),
      ]),
    });

    const alphaOne = screen
      .getByRole("heading", { level: 4, name: "Alpha one" })
      .closest("[data-slot='card']") as HTMLElement;
    expect(within(alphaOne).getByText("Advanced")).toBeTruthy();
    const detailsSummary = within(alphaOne).getByText("Evidence details").closest("summary");
    expect(detailsSummary?.className).toContain("min-h-11");
    expect(detailsSummary?.className).not.toContain("min-h-8");
    expect(within(alphaOne).getByText("Evidence: 4")).toBeTruthy();
    expect(within(alphaOne).getByText("Confidence: Medium")).toBeTruthy();
    expect(
      within(alphaOne).getByText(`Last assessed ${formatManilaDate("2026-12-12T00:30:00Z")}`),
    ).toBeTruthy();
    expect(within(alphaOne).getByText("Not yet assessed")).toBeTruthy();

    cleanup();
    renderExplorer({
      skillsProgress: progressWith([
        skillEntry("skill-matched", "certain", {
          confidence: "high",
          lastAssessedAt: "2026-12-12T00:30:00Z",
          evidenceCount: 0,
        }),
      ]),
    });
    const unknown = screen
      .getByRole("heading", { level: 4, name: "Alpha one" })
      .closest("[data-slot='card']") as HTMLElement;
    expect(within(unknown).getAllByText("Not yet assessed")).toHaveLength(2);
    expect(within(unknown).queryByText("Evidence details")).toBeNull();
    expect(within(unknown).queryByText("Evidence: 0")).toBeNull();
    expect(within(unknown).queryByText(/Confidence:/)).toBeNull();
    expect(within(unknown).queryByText(/Last assessed/)).toBeNull();
  });

  it("filters_and_renders_coding_lab_practice", () => {
    renderExplorer({ codingChallenges });

    const aside = screen.getByRole("complementary", { name: "Scoring and practice" });
    expect(within(aside).getByRole("heading", { name: "Hands-on practice" })).toBeTruthy();
    const distinct = within(aside).getByRole("link", { name: "Practice: Distinct in order" });
    expect(distinct.getAttribute("href")).toBe(
      "/coding?challenge=distinct-in-order#challenge-distinct-in-order",
    );
    const paginate = within(aside).getByRole("link", { name: "Practice: Paginate window" });
    expect(paginate.getAttribute("href")).toBe(
      "/coding?challenge=paginate-window#challenge-paginate-window",
    );
    expect(within(aside).getByText("C# · Easy")).toBeTruthy();
    expect(within(aside).getByText("C# · Medium")).toBeTruthy();
    expect(
      within(aside)
        .getAllByText(/^C# ·/)
        .length,
    ).toBe(2);
    expect(within(aside).queryByText("Top K tokens")).toBeNull();
    const links = within(aside)
      .getAllByRole("link")
      .map((link) => link.getAttribute("href"));
    expect(links).toEqual([
      "/coding?challenge=distinct-in-order#challenge-distinct-in-order",
      "/coding?challenge=paginate-window#challenge-paginate-window",
    ]);
  });

  it("renders_ai_practice_challenges_and_empty_practice_message", () => {
    renderExplorer({ selectedProfile: profiles[1], codingChallenges });

    const aside = screen.getByRole("complementary", { name: "Scoring and practice" });
    const topK = within(aside).getByRole("link", { name: "Practice: Top K tokens" });
    expect(topK.getAttribute("href")).toBe(
      "/coding?challenge=top-k-tokens#challenge-top-k-tokens",
    );
    expect(within(aside).getByText("Python · Easy")).toBeTruthy();
    expect(within(aside).queryByText("Distinct in order")).toBeNull();

    cleanup();
    renderExplorer({ codingChallenges: [codingChallenges[2]] });
    const emptyAside = screen.getByRole("complementary", { name: "Scoring and practice" });
    expect(
      within(emptyAside).getByText("No Coding Lab challenges are published for this profile yet."),
    ).toBeTruthy();
  });
});
