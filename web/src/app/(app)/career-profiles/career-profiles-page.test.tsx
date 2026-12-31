// @vitest-environment jsdom
import { cleanup, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type {
  CareerProfileCompetencies,
  CareerProfileDetail,
  CareerProfileSummary,
} from "@/lib/career-profiles/types";
import type { CodingChallenge } from "@/lib/coding/types";
import { leaderboardBoard } from "@/lib/leaderboards/test-data";
import type { SkillsProgressView } from "@/lib/progress/types";

import CareerProfilesPage from "./page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/career-profiles" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  useRouter: () => ({ refresh: vi.fn(), push: vi.fn() }),
}));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));

const serverApiJsonMock = vi.mocked(serverApiJson);

const dotnet: CareerProfileSummary = {
  key: "dotnet-backend-engineer",
  displayName: ".NET Backend Engineer",
  description: "Backend engineering on .NET.",
  currentVersion: 2,
};

const ai: CareerProfileSummary = {
  key: "ai-engineer",
  displayName: "AI Engineer",
  description: "Building production systems on language models.",
  currentVersion: 1,
};

const profiles = [dotnet, ai];

type DeveloperProfile = {
  primaryCareerProfileKey: string | null;
  defaultTargetLevel: string | null;
};

const developerProfile: DeveloperProfile = {
  primaryCareerProfileKey: "dotnet-backend-engineer",
  defaultTargetLevel: "senior",
};

function detailFor(profile: CareerProfileSummary): CareerProfileDetail {
  return {
    key: profile.key,
    displayName: profile.displayName,
    description: `Detail for ${profile.displayName}`,
    currentVersion: profile.currentVersion,
    publishedAt: "2026-12-17T12:00:00Z",
    codingCapabilities: [],
    rubricVersion: "1",
  };
}

function competenciesFor(profile: CareerProfileSummary): CareerProfileCompetencies {
  return {
    key: profile.key,
    version: profile.currentVersion,
    rubricVersion: "1",
    rubricDimensions: [
      { key: "technical_accuracy", displayName: "Technical Accuracy", weight: 0.35 },
    ],
    competencies: [
      {
        key: `${profile.key}.one`,
        category: "Alpha",
        displayName: `${profile.displayName} competency`,
        description: `${profile.displayName} description`,
        coverageWeight: 0.2,
        levelExpectations: {
          junior: `${profile.displayName} junior expectation`,
          mid: `${profile.displayName} mid expectation`,
          senior: `${profile.displayName} senior expectation`,
          architect: `${profile.displayName} architect expectation`,
        },
        skills: [{ key: "async-await", displayName: "Async/await", category: "Alpha" }],
      },
    ],
  };
}

function skillsFor(profile: CareerProfileSummary): SkillsProgressView {
  return {
    careerProfileKey: profile.key,
    displayName: profile.displayName,
    profileVersionNumber: profile.currentVersion,
    rubricVersion: "1",
    skills: [
      {
        id: "skill-1",
        skillKey: "async-await",
        displayName: "Async/await",
        category: "Alpha",
        competencies: [],
        proficiency: "advanced",
        source: "ai",
        confidence: "high",
        evidenceCount: 3,
        qualifyingCount: 3,
        lastAssessedAt: "2026-12-12T00:30:00Z",
        manualExplanation: null,
        history: [],
      },
    ],
  };
}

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

function rubricStudyFor(profile: CareerProfileSummary) {
  return {
    key: profile.key,
    version: profile.currentVersion,
    rubricVersion: "1",
    dimensions: [
      {
        key: competenciesFor(profile).rubricDimensions[0].key,
        displayName: "Technical Accuracy",
        weight: 0.35,
        evidenceRequirement: `Evidence requirement for ${profile.displayName}.`,
        anchors: [
          { band: "1-2", description: "Core claims are wrong." },
          { band: "3-4", description: "Significant misconceptions." },
          { band: "5-6", description: "Mostly correct." },
          { band: "7-8", description: "Correct with edge cases." },
          { band: "9-10", description: "Precise throughout." },
        ],
      },
    ],
  };
}

type ApiOptions = {
  profiles?: CareerProfileSummary[];
  developerProfile?: DeveloperProfile;
  failDeveloperProfile?: boolean;
  failProgress?: boolean;
  failCodingChallenges?: boolean;
  failRubricStudy?: boolean;
  failLeaderboard?: boolean;
  /** The Prep Bank; without one its request fails. */
  prepBank?: unknown;
  /** The guided project; without one its request fails. */
  project?: unknown;
  detailError?: Error;
};

function setupApi(options: ApiOptions = {}) {
  const list = options.profiles ?? profiles;
  const developer = options.developerProfile ?? developerProfile;

  serverApiJsonMock.mockImplementation(async (path: string) => {
    if (path === "/api/v1/career-profiles") return list as never;
    if (path === "/api/v1/developer-profile") {
      if (options.failDeveloperProfile) throw new Error("developer profile unavailable");
      return { defaultTargetLevel: developer.defaultTargetLevel } as never;
    }
    if (path === "/api/v1/bootstrap") {
      if (options.failDeveloperProfile) throw new Error("bootstrap unavailable");
      return {
        primaryCareerProfileKey: developer.primaryCareerProfileKey,
        selectedCareerProfileKeys: developer.primaryCareerProfileKey ? [developer.primaryCareerProfileKey] : [],
      } as never;
    }
    if (path === "/api/v1/coding-challenges") {
      if (options.failCodingChallenges) throw new Error("coding challenges unavailable");
      return codingChallenges as never;
    }
    const rubricMatch = path.match(/^\/api\/v1\/career-profiles\/([^/]+)\/rubric$/);
    if (rubricMatch) {
      if (options.failRubricStudy) throw new Error("rubric study unavailable");
      const profile = list.find((entry) => entry.key === rubricMatch[1]) ?? list[0];
      return rubricStudyFor(profile) as never;
    }
    if (path.startsWith("/api/v1/progress/skills?")) {
      if (options.failProgress) throw new Error("skills unavailable");
      const key = new URL(path, "http://test").searchParams.get("careerProfileKey") ?? "";
      const profile = list.find((entry) => entry.key === key) ?? list[0];
      return skillsFor(profile) as never;
    }
    if (/^\/api\/v1\/career-profiles\/[^/]+\/project$/.test(path) && options.project) {
      return options.project as never;
    }
    const detailMatch = path.match(/^\/api\/v1\/career-profiles\/([^/]+)$/);
    if (detailMatch) {
      if (options.detailError) throw options.detailError;
      const profile = list.find((entry) => entry.key === detailMatch[1]) ?? list[0];
      return detailFor(profile) as never;
    }
    const competenciesMatch = path.match(/^\/api\/v1\/career-profiles\/([^/]+)\/competencies$/);
    if (competenciesMatch) {
      const profile = list.find((entry) => entry.key === competenciesMatch[1]) ?? list[0];
      return competenciesFor(profile) as never;
    }
    const boardMatch = path.match(/^\/api\/v1\/leaderboards\/([^/?]+)\?window=week&level=all$/);
    if (boardMatch) {
      if (options.failLeaderboard) throw new Error("leaderboard unavailable");
      return leaderboardBoard({ profileKey: boardMatch[1] }) as never;
    }
    if (path === "/api/v1/interview-drill-progress") return [] as never;
    if (path === "/api/v1/prep-bank-progress") return [] as never;
    if (path === "/api/v1/coding-attempts/results") return [] as never;
    if (path === "/api/v1/glossary") return [] as never;
    if (path === "/api/v1/glossary-progress") return [] as never;
    if (path.startsWith("/api/v1/interview-prep/") && options.prepBank) {
      return options.prepBank as never;
    }
    throw new Error(`unexpected path: ${path}`);
  });
}

function requestedPaths() {
  return serverApiJsonMock.mock.calls.map(([path]) => path);
}

async function renderPage(params?: { profile?: string; level?: string }) {
  return render(
    await CareerProfilesPage(
      params ? { searchParams: Promise.resolve(params) } : undefined,
    ),
  );
}

const projectSteps = [
  "An empty API that runs",
  "Two",
  "Three",
  "Four",
  "Five",
  "Six",
  "Seven",
  "Eight",
].map((title, index) => ({
  id: `s${index + 1}`,
  title,
  checks: [{ id: `s${index + 1}-1` }, { id: `s${index + 1}-2` }],
}));

const projectWith = (doneIds: string[]) => ({
  project: { profileKey: "dotnet-backend-engineer", steps: projectSteps },
  doneIds,
  answers: {},
});

const allChecks = projectSteps.flatMap((step) => step.checks.map((check) => check.id));

const projectStates = [
  { doneIds: [], line: "Eight steps in your own GitHub. No AI key needed.", link: "See the project" },
  { doneIds: ["s1-1"], line: "0 of 8 steps done. Next: An empty API that runs.", link: "Continue" },
  { doneIds: allChecks, line: "You built it. Can you explain it?", link: "Practise the questions" },
];

const projectHeading = () =>
  screen.queryByRole("heading", { name: "Build a project you can show" });

beforeEach(() => {
  serverApiJsonMock.mockReset();
});

afterEach(cleanup);

describe("CareerProfilesPage", () => {
  it.each(projectStates)("shows_the_project_card_with_$link", async ({ doneIds, line, link }) => {
    setupApi({ project: projectWith(doneIds) });

    await renderPage({ level: "junior" });

    expect(projectHeading()).toBeTruthy();
    expect(screen.getByText(line)).toBeTruthy();
    const open = screen.getByRole("link", { name: link });
    expect(open.getAttribute("href")).toBe("/career-profiles/dotnet-backend-engineer/project");
    expect(open.classList.contains("bg-primary")).toBe(false);
    const card = projectHeading()!.closest('[data-slot="card"]')!;
    expect(card.textContent).not.toMatch(
      /\b(verified|completed course|certified|certification|qualified|accredited|expert|passed the interview|ready to be hired|job-ready|hired|guaranteed|official|score)\b/i,
    );
  });

  it("shows_the_project_card_at_mid_and_adds_no_solid_button", async () => {
    const solid = () => document.querySelectorAll(".bg-primary").length;
    setupApi();
    const first = await renderPage({ level: "mid" });
    const without = solid();
    first.unmount();

    setupApi({ project: projectWith([]) });
    await renderPage({ level: "mid" });

    expect(projectHeading()).toBeTruthy();
    expect(solid()).toBe(without);
  });

  it("shows_no_project_card_at_senior", async () => {
    setupApi({ project: projectWith([]) });

    await renderPage({ level: "senior" });

    expect(projectHeading()).toBeNull();
    expect(requestedPaths().some((path) => path.endsWith("/project"))).toBe(false);
  });

  it("keeps_the_page_when_the_project_request_fails", async () => {
    setupApi();

    await renderPage({ level: "junior" });

    expect(projectHeading()).toBeNull();
    expect(screen.getByRole("region", { name: "Competencies" })).toBeTruthy();
    expect(requestedPaths()).toContain("/api/v1/career-profiles/dotnet-backend-engineer/project");
  });

  it("lists_practice_for_the_selected_level_when_the_ratings_and_prep_bank_load", async () => {
    const competencyKey = "ai-engineer.one";
    setupApi({ prepBank: { items: [{ id: "q1", competencyKey, level: "junior" }] } });

    await renderPage({ profile: "ai-engineer", level: "junior" });

    expect(screen.getByRole("heading", { name: "Practice for Junior level" })).toBeTruthy();
    expect(screen.queryByRole("heading", { name: "Suggested learning order" })).toBeNull();
    expect(screen.getByRole("link", { name: /^Practice next/ }).getAttribute("href")).toBe(
      "/drills?profile=ai-engineer&competency=ai-engineer.one&question=q1#prep-bank",
    );
  });

  it("keeps_the_suggested_learning_order_when_the_prep_bank_fails", async () => {
    setupApi();

    await renderPage({ profile: "ai-engineer" });

    expect(screen.getByRole("heading", { name: "Suggested learning order" })).toBeTruthy();
    expect(screen.queryByRole("heading", { name: /^Practice for/ })).toBeNull();
  });

  it("shows_the_leaderboard_of_the_selected_profile", async () => {
    setupApi();

    await renderPage({ profile: "ai-engineer" });

    expect(screen.getByRole("link", { name: "View leaderboard" }).getAttribute("href")).toBe(
      "/career-profiles/ai-engineer/leaderboard",
    );
  });

  it("keeps_the_page_when_the_leaderboard_fails", async () => {
    setupApi({ failLeaderboard: true });

    await renderPage();

    expect(screen.getByText("The leaderboard could not load.")).toBeTruthy();
    expect(screen.getByRole("region", { name: "Career Profile picker" })).toBeTruthy();
  });

  it("redirects_unauthenticated_to_signin", async () => {
    serverApiJsonMock.mockRejectedValue(new UnauthorizedError());

    await expect(CareerProfilesPage()).rejects.toThrow(
      "redirect:/signin?returnUrl=%2Fcareer-profiles",
    );
  });

  it("renders_connecting_shell_when_api_not_ready", async () => {
    serverApiJsonMock.mockRejectedValue(new NotReadyError());

    render(await CareerProfilesPage());

    expect(screen.getByText("Connecting")).toBeTruthy();
    expect(screen.queryByRole("heading", { name: "Career Profiles" })).toBeNull();
  });

  it("renders_empty_state_without_loading_details", async () => {
    setupApi({ profiles: [] });

    render(await CareerProfilesPage());

    expect(screen.getByText("No active career profiles")).toBeTruthy();
    expect(
      screen.getByText(
        "No active Career Profiles are available right now. A learning map appears once a Career Profile is published.",
      ),
    ).toBeTruthy();
    expect(requestedPaths()).not.toContain("/api/v1/career-profiles/dotnet-backend-engineer");
    expect(requestedPaths().some((path) => path.includes("/competencies"))).toBe(false);
  });

  it("selects_profile_from_query_default_or_first", async () => {
    setupApi();
    const { unmount } = await renderPage({ profile: "ai-engineer" });
    const picker = screen.getByRole("region", { name: "Career Profile picker" });
    expect(
      within(picker).getByRole("link", { name: /AI Engineer/ }).getAttribute("aria-current"),
    ).toBe("page");
    expect(requestedPaths()).toContain("/api/v1/career-profiles/ai-engineer");
    unmount();

    cleanup();
    serverApiJsonMock.mockClear();
    setupApi();
    const second = await renderPage({ profile: "unknown-profile" });
    expect(
      within(screen.getByRole("region", { name: "Career Profile picker" }))
        .getByRole("link", { name: /\.NET Backend Engineer/ })
        .getAttribute("aria-current"),
    ).toBe("page");
    expect(requestedPaths()).toContain("/api/v1/career-profiles/dotnet-backend-engineer");
    second.unmount();

    cleanup();
    serverApiJsonMock.mockClear();
    setupApi({ developerProfile: { primaryCareerProfileKey: null, defaultTargetLevel: null } });
    await renderPage();
    expect(
      within(screen.getByRole("region", { name: "Career Profile picker" }))
        .getByRole("link", { name: /\.NET Backend Engineer/ })
        .getAttribute("aria-current"),
    ).toBe("page");
  });

  it("selects_level_from_query_default_or_mid", async () => {
    setupApi();
    const { unmount } = await renderPage({ level: "architect" });
    expect(screen.getByText(".NET Backend Engineer architect expectation")).toBeTruthy();
    expect(
      within(screen.getByRole("navigation", { name: "Learning level" }))
        .getByRole("link", { name: "Architect" })
        .getAttribute("aria-current"),
    ).toBe("page");
    unmount();

    cleanup();
    serverApiJsonMock.mockClear();
    setupApi();
    const second = await renderPage({ level: "ai_assessed" });
    expect(screen.getByText(".NET Backend Engineer senior expectation")).toBeTruthy();
    second.unmount();

    cleanup();
    serverApiJsonMock.mockClear();
    setupApi({ developerProfile: { primaryCareerProfileKey: null, defaultTargetLevel: "ai_assessed" } });
    await renderPage({ level: "nonsense" });
    expect(screen.getByText(".NET Backend Engineer mid expectation")).toBeTruthy();
  });

  it.each([
    ["junior is the saved level", "junior", undefined, true],
    ["the page shows junior", "senior", "junior", true],
    ["no level is saved", null, undefined, true],
    ["another level is saved", "mid", undefined, false],
  ])("R15: the ready check line when %s", async (_, defaultTargetLevel, level, shown) => {
    setupApi({ developerProfile: { primaryCareerProfileKey: null, defaultTargetLevel } });

    await renderPage(level ? { level } : undefined);

    expect(screen.queryByRole("link", { name: /Try five short questions first\./ }) !== null).toBe(
      shown,
    );
  });

  it("tolerates_developer_profile_failure", async () => {
    setupApi({ failDeveloperProfile: true });

    await renderPage();

    expect(
      within(screen.getByRole("region", { name: "Career Profile picker" }))
        .getByRole("link", { name: /\.NET Backend Engineer/ })
        .getAttribute("aria-current"),
    ).toBe("page");
    expect(screen.getByText(".NET Backend Engineer mid expectation")).toBeTruthy();
    // R15: an unread profile is not "no saved level".
    expect(screen.queryByRole("link", { name: /Try five short questions first\./ })).toBeNull();
  });

  it("tolerates_progress_skills_failure", async () => {
    setupApi({ failProgress: true });

    await renderPage();

    expect(screen.getByText("Async/await")).toBeTruthy();
    expect(screen.queryByText("Advanced")).toBeNull();
    expect(screen.queryByText("Not yet assessed")).toBeNull();
  });

  it("renders_profile_filtered_coding_practice", async () => {
    setupApi();
    const { unmount } = await renderPage();
    const aside = screen.getByRole("complementary", { name: "Scoring and practice" });
    expect(
      within(aside).getByRole("link", { name: "Practice: Distinct in order" }).getAttribute("href"),
    ).toBe("/coding?challenge=distinct-in-order#challenge-distinct-in-order");
    expect(within(aside).queryByText("Top K tokens")).toBeNull();
    expect(requestedPaths()).toContain("/api/v1/coding-challenges");
    unmount();

    cleanup();
    serverApiJsonMock.mockClear();
    setupApi();
    await renderPage({ profile: "ai-engineer" });
    const aiAside = screen.getByRole("complementary", { name: "Scoring and practice" });
    expect(
      within(aiAside).getByRole("link", { name: "Practice: Top K tokens" }).getAttribute("href"),
    ).toBe("/coding?challenge=top-k-tokens#challenge-top-k-tokens");
    expect(within(aiAside).queryByText("Distinct in order")).toBeNull();
  });

  it("tolerates_coding_challenges_failure", async () => {
    setupApi({ failCodingChallenges: true });

    await renderPage();

    expect(
      screen.getByText("No Coding Lab challenges are published for this profile yet."),
    ).toBeTruthy();
    expect(
      screen.getByRole("heading", { level: 4, name: ".NET Backend Engineer competency" }),
    ).toBeTruthy();
  });

  it("renders_selected_profile_scoring_guide", async () => {
    setupApi();

    await renderPage({ profile: "ai-engineer" });

    expect(screen.getByText("Scoring guide for Technical Accuracy")).toBeTruthy();
    expect(screen.getByText("Evidence: Evidence requirement for AI Engineer.")).toBeTruthy();
    expect(screen.getByText("1-2: Core claims are wrong.")).toBeTruthy();
    expect(screen.getByText("9-10: Precise throughout.")).toBeTruthy();
    expect(requestedPaths()).toContain("/api/v1/career-profiles/ai-engineer/rubric");
  });

  it("renders_selected_profile_practice_links", async () => {
    setupApi();

    await renderPage({ profile: "ai-engineer" });

    const links = screen.getAllByRole("link", { name: /Practice .* with a learning interview/ });
    expect(links.length).toBeGreaterThan(0);
    expect(links[0].getAttribute("href")).toContain("profile=ai-engineer");
    expect(links[0].getAttribute("href")).toContain("mode=learning");
  });

  it("tolerates_rubric_study_failure", async () => {
    setupApi({ failRubricStudy: true });

    await renderPage();

    expect(screen.getByText("Technical Accuracy")).toBeTruthy();
    expect(screen.getByText("35%")).toBeTruthy();
    expect(screen.queryByText(/Scoring guide for/)).toBeNull();
  });

  it("propagates_detail_or_competencies_errors", async () => {
    setupApi({ detailError: new Error("detail boom") });

    await expect(CareerProfilesPage()).rejects.toThrow("detail boom");

    serverApiJsonMock.mockReset();
    setupApi({ detailError: new NotReadyError() });

    render(await CareerProfilesPage());

    expect(screen.getByText("Connecting")).toBeTruthy();
  });
});
