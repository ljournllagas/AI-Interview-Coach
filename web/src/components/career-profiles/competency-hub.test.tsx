// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import type { CompetencyHubView } from "@/lib/career-profiles/types";
import { formatManilaDate } from "@/lib/dates";

import { CompetencyHub } from "./competency-hub";

vi.mock("@/lib/api/client", () => ({
  apiFetch: vi.fn(async (path: string) =>
    path === "/api/v1/interview-drill-progress"
      ? [
          {
            profileKey: "dotnet-backend-engineer",
            drillId: "dotnet-ef-n-plus-one",
            competencyKey: "dotnet.efcore-data-access",
            rating: "needs-practice",
            updatedAt: "2026-12-20T00:00:00Z",
          },
        ]
      : path === "/api/v1/coding-attempts/results"
        ? [
            {
              profileKey: "dotnet-backend-engineer",
              challengeKey: "keyset-page-filter",
              competencyKey: "dotnet.efcore-data-access",
              rating: "got-it",
              updatedAt: "2026-12-20T00:00:00Z",
            },
          ]
        : [],
  ),
}));

function hub(overrides: Partial<CompetencyHubView> = {}): CompetencyHubView {
  return {
    profileKey: "dotnet-backend-engineer",
    profileDisplayName: ".NET Backend Engineer",
    profileVersionNumber: 3,
    rubricVersion: "2",
    competency: {
      key: "dotnet.efcore-data-access",
      category: "SQL, data modeling, and EF Core",
      displayName: "EF Core data access",
      description: "Model configuration and query translation with EF Core.",
      coverageWeight: 0.05,
      levelExpectations: {
        junior: "Junior expectation.",
        mid: "Mid expectation.",
        senior: "Senior expectation.",
        architect: "Architect expectation.",
      },
      skills: [
        { key: "efcore-modeling", displayName: "EF Core model configuration", category: "Data" },
      ],
    },
    mastery: {
      mastery: "proficient",
      masteryScore: 73,
      evidenceCount: 3,
      interviewEvidenceCount: 1,
      drillEvidenceCount: 1,
      codingEvidenceCount: 1,
      lastPracticedAt: "2026-12-18T04:00:00+00:00",
      nextReviewAt: "2026-12-25T04:00:00+00:00",
      reviewDue: false,
    },
    studyResources: [
      {
        kind: "knowledge",
        title: "Efficient Querying - EF Core",
        url: "https://learn.microsoft.com/ef/core/performance/efficient-querying",
        notes: "Query notes.",
      },
      {
        kind: "community",
        title: "EF Core community",
        url: "https://example.org/community",
        notes: "Community notes.",
      },
    ],
    studyWorkspaces: [
      { id: "workspace-1", topic: "EF Core workspace", updatedAt: "2026-12-18T04:00:00+00:00" },
    ],
    prepQuestions: [
      {
        id: "dotnet-backend-engineer:dotnet.efcore-data-access:junior:1",
        level: "junior",
        question: "How do EF Core migrations work?",
      },
      {
        id: "dotnet-backend-engineer:dotnet.efcore-data-access:mid:1",
        level: "mid",
        question: "How do you avoid N+1 queries?",
      },
      {
        id: "dotnet-backend-engineer:dotnet.efcore-data-access:architect:1",
        level: "architect",
        question: "Which data access standard do you set for ten teams?",
      },
    ],
    drills: [{ id: "dotnet-ef-n-plus-one", title: "Diagnosing an N+1 query" }],
    codingChallenges: [
      {
        key: "keyset-page-filter",
        title: "Keyset page filter",
        language: "csharp",
        difficulty: "medium",
      },
    ],
    ...overrides,
  };
}

function renderHub({
  view = hub(),
  learningLevel = "mid",
  aiBlocked = false,
  blockers = { needsKey: false, needsConsent: false },
}: {
  view?: CompetencyHubView;
  learningLevel?: "junior" | "mid" | "senior" | "architect";
  aiBlocked?: boolean;
  blockers?: { needsKey: boolean; needsConsent: boolean };
} = {}) {
  return render(
    <CompetencyHub
      hub={view}
      learningLevel={learningLevel}
      aiBlocked={aiBlocked}
      blockers={blockers}
    />,
  );
}

function cardFor(title: string): HTMLElement {
  const card = screen
    .getByRole("heading", { level: 2, name: title })
    .closest<HTMLElement>("[data-slot='card']");
  if (!card) throw new Error(`No card for ${title}`);
  return card;
}

afterEach(cleanup);

describe("CompetencyHub", () => {
  it("renders headings, target expectation, mastery, workspace and practice links", () => {
    renderHub();

    expect(screen.getByRole("heading", { level: 1, name: "EF Core data access" })).toBeTruthy();
    expect(screen.getByText(/\.NET Backend Engineer/).textContent).toContain(
      "SQL, data modeling, and EF Core",
    );
    expect(screen.getByText(/\.NET Backend Engineer/).textContent).toContain("5%");
    const back = screen.getByRole("link", { name: "Back to Learning Map" });
    expect(back.getAttribute("href")).toBe("/career-profiles?profile=dotnet-backend-engineer");

    const guided = screen.getByRole("region", { name: "Guided learning path" });
    expect(within(guided).getByRole("heading", { level: 2, name: "Start here" })).toBeTruthy();
    expect(within(guided).getByRole("status").textContent).toBe("Next step: Know the target");

    for (const title of [
      "Target-level expectation",
      "Your mastery",
      "Your study workspaces",
      "Practice and study",
      "Curated study resources",
      "Prep Bank questions",
      "Interview Drills",
      "Coding Lab practice",
    ]) {
      expect(screen.getByRole("heading", { level: 2, name: title })).toBeTruthy();
    }

    const targetCard = cardFor("Target-level expectation");
    expect(targetCard.id).toBe("hub-target-expectation");
    expect(targetCard.className).toContain("scroll-mt-12");
    expect(within(targetCard).getAllByText("Mid-level").length).toBeGreaterThanOrEqual(1);
    expect(within(targetCard).getAllByText("Mid expectation.").length).toBeGreaterThanOrEqual(1);
    const details = within(targetCard)
      .getByText("All level expectations")
      .closest("details") as HTMLElement;
    expect(
      within(details)
        .getAllByRole("heading", { level: 3 })
        .map((heading) => heading.textContent),
    ).toEqual(["Junior", "Mid-level", "Senior", "Architect"]);

    const masteryCard = cardFor("Your mastery");
    expect(within(masteryCard).getByText("Proficient")).toBeTruthy();
    expect(within(masteryCard).getByText("Mastery 73/100")).toBeTruthy();
    expect(
      within(masteryCard).getByText("Evidence: 3 · 1 interview, 1 drill, 1 Coding Lab attempt"),
    ).toBeTruthy();
    expect(
      within(masteryCard).getByText(
        `Last practiced ${formatManilaDate("2026-12-18T04:00:00+00:00")}`,
      ),
    ).toBeTruthy();
    expect(
      within(masteryCard).getByText(`Next review ${formatManilaDate("2026-12-25T04:00:00+00:00")}`),
    ).toBeTruthy();
    expect(within(masteryCard).queryByText("Review due")).toBeNull();
    expect(
      within(masteryCard).getByText(
        "Mastery counts scored evidence only: interviews, practice drills started from an interview report, and Coding Lab. Self-rated practice, from your ratings and code runs, is counted separately.",
      ),
    ).toBeTruthy();

    const workspaceCard = cardFor("Your study workspaces");
    const workspaceLink = within(workspaceCard).getByRole("link", {
      name: "Open workspace: EF Core workspace",
    });
    expect(workspaceLink.getAttribute("href")).toBe("/study/workspace-1");
    expect(within(workspaceCard).getByText(/EF Core workspace/)).toBeTruthy();

    const practiceSection = screen.getByRole("region", { name: "Practice and study" });
    const practiceLinks = within(practiceSection).getAllByRole("link");
    const practiceSolid = practiceLinks.filter((link) => link.classList.contains("bg-primary"));
    expect(practiceSolid).toHaveLength(0);
    expect(
      within(practiceSection)
        .getByRole("link", { name: "Practice" })
        .getAttribute("href"),
    ).toBe(
      "/interviews/new?profile=dotnet-backend-engineer&level=mid&mode=learning&competency=dotnet.efcore-data-access",
    );
    expect(
      within(practiceSection).getByRole("link", { name: "Study" }).className,
    ).toContain("border-border-control");
    expect(within(practiceSection).getByRole("link", { name: "Study" }).className).not.toContain(
      "bg-primary ",
    );
    const studyHelper = within(practiceSection).getByText(
      "Opens Study with this topic ready. Nothing is created until you choose to start.",
    );
    expect(studyHelper.className).toContain("text-sm");
    expect(studyHelper.className).toContain("max-w-prose");
    expect(studyHelper.parentElement?.contains(within(practiceSection).getByRole("link", { name: "Study" }))).toBe(true);
    const practiceGrid = studyHelper.parentElement?.parentElement as HTMLElement;
    expect(practiceGrid.className.split(/\s+/)).toContain("grid");
    expect(practiceGrid.className.split(/\s+/)).toContain("md:grid-cols-3");
    expect(practiceGrid.children).toHaveLength(3);
    // Every action carries one caption, so the three buttons and their captions line up.
    for (const column of [...practiceGrid.children]) {
      expect(column.querySelectorAll("a")).toHaveLength(1);
      expect(column.querySelectorAll("p")).toHaveLength(1);
    }
    expect(
      within(practiceSection).getByText(
        "Starts a learning interview on this competency at your target level.",
      ),
    ).toBeTruthy();
    expect(
      within(practiceSection)
        .getByRole("link", { name: "Review questions" })
        .getAttribute("href"),
    ).toBe(
      `/drills?profile=dotnet-backend-engineer&competency=dotnet.efcore-data-access&question=${encodeURIComponent("dotnet-backend-engineer:dotnet.efcore-data-access:mid:1")}#prep-bank`,
    );
    expect(
      within(practiceSection)
        .getByRole("link", { name: "Review questions" })
        .className.split(/\s+/),
    ).not.toContain("bg-primary");
    expect(
      within(practiceSection).getByText(
        "Curated resources, Prep Bank questions, Interview Drills and Coding Lab tests work without a Gemini API key. Learning interviews and lesson generation need your Gemini API key and current AI consent.",
      ),
    ).toBeTruthy();
    expect(
      within(practiceSection).getByText(
        "Opens Study with this topic ready. Nothing is created until you choose to start.",
      ),
    ).toBeTruthy();
    expect(
      within(practiceSection).getByText(
        "Opens the Prep Bank filtered to this competency. Answers stay hidden until you reveal them.",
      ),
    ).toBeTruthy();
  });

  it("renders resources, prep previews, drills and coding links without hidden answers", () => {
    renderHub();

    const resourcesCard = cardFor("Curated study resources");
    expect(resourcesCard.id).toBe("hub-resources");
    expect(resourcesCard.className).toContain("scroll-mt-12");
    const firstLink = within(resourcesCard).getByRole("link", {
      name: /Efficient Querying - EF Core/,
    });
    expect(firstLink.querySelector(".sr-only")?.textContent?.trim()).toBe("(opens in a new tab)");
    expect(firstLink.getAttribute("href")).toBe(
      "https://learn.microsoft.com/ef/core/performance/efficient-querying",
    );
    expect(firstLink.getAttribute("target")).toBe("_blank");
    expect(firstLink.getAttribute("rel")).toBe("noopener noreferrer");
    expect(within(resourcesCard).getByText("Knowledge")).toBeTruthy();
    expect(within(resourcesCard).getByText("Community")).toBeTruthy();
    expect(within(resourcesCard).getByText("Query notes.")).toBeTruthy();
    expect(
      within(resourcesCard).getByText(
        "Curated starting points for this competency; a new study workspace starts with these resources.",
      ),
    ).toBeTruthy();

    const prepCard = cardFor("Prep Bank questions");
    const firstQuestionLink = within(prepCard).getByRole("link", {
      name: "How do EF Core migrations work?",
    });
    expect(firstQuestionLink.getAttribute("href")).toBe(
      `/drills?profile=dotnet-backend-engineer&competency=dotnet.efcore-data-access&question=${encodeURIComponent("dotnet-backend-engineer:dotnet.efcore-data-access:junior:1")}#prep-bank`,
    );
    const firstQuestionTokens = firstQuestionLink.className.split(/\s+/);
    expect(firstQuestionTokens).toContain("min-h-11");
    expect(firstQuestionTokens).toContain("tap-link");
    const secondQuestionLink = within(prepCard).getByRole("link", {
      name: "How do you avoid N+1 queries?",
    });
    expect(secondQuestionLink.getAttribute("href")).toBe(
      `/drills?profile=dotnet-backend-engineer&competency=dotnet.efcore-data-access&question=${encodeURIComponent("dotnet-backend-engineer:dotnet.efcore-data-access:mid:1")}#prep-bank`,
    );
    expect(within(prepCard).getByText("Junior")).toBeTruthy();
    expect(within(prepCard).getByText("Mid")).toBeTruthy();
    expect(within(prepCard).getByText("Architect")).toBeTruthy();
    expect(within(prepCard).queryByText(/Model answer/i)).toBeNull();
    expect(
      within(prepCard).getByRole("link", { name: "Review questions" }).getAttribute("href"),
    ).toContain("#prep-bank");

    const drillsCard = cardFor("Interview Drills");
    expect(
      within(drillsCard)
        .getByRole("link", { name: "Diagnosing an N+1 query" })
        .getAttribute("href"),
    ).toBe("/drills?profile=dotnet-backend-engineer&drill=dotnet-ef-n-plus-one");
    expect(
      within(drillsCard).getByText(
        "Key-free practice prompts with model answers and self-ratings.",
      ),
    ).toBeTruthy();

    const codingCard = cardFor("Coding Lab practice");
    const codingLink = within(codingCard).getByRole("link", { name: "Keyset page filter · C# · Medium" });
    expect(codingLink.getAttribute("href")).toBe(
      "/coding?challenge=keyset-page-filter#challenge-keyset-page-filter",
    );
    expect(codingLink.textContent).toContain("C#");
    expect(codingLink.textContent).toContain("Medium");
    expect(
      within(codingCard).getByText(
        "Tests run without a Gemini API key; AI coaching feedback is optional and key-gated.",
      ),
    ).toBeTruthy();
  });

  it("omits_cards_with_empty_lists_and_keeps_mastery_and_practice_links", () => {
    renderHub({
      view: hub({
        competency: {
          ...hub().competency,
          coverageWeight: 0.075,
          levelExpectations: { junior: "Only junior." },
        },
        mastery: {
          mastery: "not_started",
          masteryScore: null,
          evidenceCount: 0,
          interviewEvidenceCount: 0,
          drillEvidenceCount: 0,
          codingEvidenceCount: 0,
          lastPracticedAt: null,
          nextReviewAt: null,
          reviewDue: false,
        },
        studyResources: [],
        studyWorkspaces: [],
        prepQuestions: [],
        drills: [],
        codingChallenges: [],
      }),
    });

    expect(screen.getByText(/\.NET Backend Engineer/).textContent).toContain("7.5%");
    expect(screen.getAllByText("No level expectation is recorded for this level.").length).toBe(1);
    const masteryCard = cardFor("Your mastery");
    expect(within(masteryCard).queryByText("Not started")).toBeNull();
    expect(within(masteryCard).getByText("No scored evidence yet")).toBeTruthy();
    expect(
      within(masteryCard).getByText(
        "Interviews, report drills and Coding Lab runs add scored evidence.",
      ),
    ).toBeTruthy();
    expect(within(masteryCard).queryByText(/Mastery \d/)).toBeNull();
    expect(within(masteryCard).queryByText(/Last practiced/)).toBeNull();
    expect(within(masteryCard).queryByText(/Next review/)).toBeNull();

    for (const title of [
      "Your study workspaces",
      "Curated study resources",
      "Prep Bank questions",
      "Interview Drills",
      "Coding Lab practice",
    ]) {
      expect(screen.queryByRole("heading", { level: 2, name: title })).toBeNull();
    }
    expect(screen.queryByText(/No study workspace/)).toBeNull();
    expect(screen.queryByText(/No curated resources/)).toBeNull();
    expect(screen.queryByText(/No Prep Bank questions/)).toBeNull();
    expect(screen.queryByText(/No Interview Drill is linked/)).toBeNull();
    expect(screen.queryByText(/No Coding Lab challenge is linked/)).toBeNull();
    expect(screen.queryByText(/No .* is linked/)).toBeNull();
    expect(screen.queryByText(/No .* are available/)).toBeNull();
    expect(document.getElementById("hub-resources")).toBeNull();

    const practiceSection = screen.getByRole("region", { name: "Practice and study" });
    const reviewLinks = within(practiceSection).getAllByRole("link", {
      name: "Review questions",
    });
    expect(reviewLinks).toHaveLength(1);
    expect(reviewLinks[0].getAttribute("href")).toBe(
      "/drills?profile=dotnet-backend-engineer&competency=dotnet.efcore-data-access#prep-bank",
    );
  });

  it("renders Prep Bank question links with inline code and no raw backticks", () => {
    renderHub({
      view: hub({
        prepQuestions: [
          {
            id: "dotnet-backend-engineer:dotnet.efcore-data-access:mid:9",
            level: "mid",
            question: "How does `List<T>` behave under `IEnumerable`?",
          },
        ],
      }),
    });

    const prepCard = cardFor("Prep Bank questions");
    expect(prepCard.textContent).not.toContain("`");
    const link = within(prepCard).getByRole("link", {
      name: "How does List<T> behave under IEnumerable?",
    });
    expect(link.getAttribute("href")).toBe(
      `/drills?profile=dotnet-backend-engineer&competency=dotnet.efcore-data-access&question=${encodeURIComponent("dotnet-backend-engineer:dotnet.efcore-data-access:mid:9")}#prep-bank`,
    );
    expect([...link.querySelectorAll("code")].map((node) => node.textContent)).toEqual([
      "List<T>",
      "IEnumerable",
    ]);
    expect(link.className.split(/\s+/)).toContain("min-h-11");
  });

  it("shows the self-rated counts for this competency next to mastery", async () => {
    renderHub();

    expect(
      await within(cardFor("Your mastery")).findByText(
        "Self-rated practice: 2 practiced, 1 needs practice",
      ),
    ).toBeTruthy();
  });

  it("falls back to the first Prep Bank question when none matches the learner's level", () => {
    renderHub({ learningLevel: "senior" });

    const practiceSection = screen.getByRole("region", { name: "Practice and study" });
    expect(
      within(practiceSection).getByRole("link", { name: "Review questions" }).getAttribute("href"),
    ).toContain(encodeURIComponent("dotnet-backend-engineer:dotnet.efcore-data-access:junior:1"));
  });

  it("shows review due and python/easy labels when present", () => {
    renderHub({
      view: hub({
        mastery: { ...hub().mastery, reviewDue: true },
        codingChallenges: [
          { key: "top-k-tokens", title: "Top K tokens", language: "python", difficulty: "easy" },
        ],
      }),
    });

    const masteryCard = cardFor("Your mastery");
    expect(within(masteryCard).getByText("Review due")).toBeTruthy();
    expect(within(masteryCard).queryByText(/Next review/)).toBeNull();
    const codingCard = cardFor("Coding Lab practice");
    const link = within(codingCard).getByRole("link", { name: "Top K tokens · Python · Easy" });
    expect(link.textContent).toContain("Python");
    expect(link.textContent).toContain("Easy");
  });

  it("replaces Practice with settings links when AI is blocked", () => {
    const { unmount } = renderHub({
      aiBlocked: true,
      blockers: { needsKey: true, needsConsent: false },
    });

    expect(screen.queryByRole("link", { name: "Practice" })).toBeNull();
    const practiceSection = screen.getByRole("region", { name: "Practice and study" });
    const unlock = within(practiceSection).getByRole("link", { name: "Add Gemini API key" });
    expect(unlock.getAttribute("href")).toBe("/settings#gemini-key");
    expect(unlock.classList.contains("bg-primary")).toBe(false);
    expect(unlock.className.split(/\s+/)).toContain("border-border-control");
    const practiceLinks = within(practiceSection).getAllByRole("link");
    expect(practiceLinks.filter((link) => link.classList.contains("bg-primary"))).toHaveLength(0);
    const reviewBlocked = within(practiceSection).getByRole("link", { name: "Review questions" });
    expect(reviewBlocked.className.split(/\s+/)).toContain("border-border-control");
    expect(
      within(practiceSection).getByRole("link", { name: "Study" }).className,
    ).toContain("border-border-control");
    expect(
      screen.getByText(/AI practice is off until you add a Gemini API key\./),
    ).toBeTruthy();
    expect(
      screen.getByText(
        /Study, Prep Bank questions, Interview Drills and Coding Lab stay available\./,
      ),
    ).toBeTruthy();
    expect(screen.getByRole("link", { name: "Study" })).toBeTruthy();
    expect(screen.getAllByRole("link", { name: "Review questions" }).length).toBeGreaterThan(0);
    expect(screen.getByRole("link", { name: "Keyset page filter · C# · Medium" })).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "30 min" }));
    expect(
      screen
        .getByRole("link", { name: "Add Gemini API key for guided practice" })
        .getAttribute("href"),
    ).toBe("/settings#gemini-key");
    expect(
      screen.getByText("Guided practice stays locked until you add a Gemini API key."),
    ).toBeTruthy();
    expect(screen.getByRole("link", { name: "Keyset page filter · C# · Medium" })).toBeTruthy();
    unmount();

    renderHub({
      aiBlocked: true,
      blockers: { needsKey: false, needsConsent: true },
    });
    expect(screen.queryByRole("link", { name: "Practice" })).toBeNull();
    const consentSection = screen.getByRole("region", { name: "Practice and study" });
    const consentUnlock = within(consentSection).getByRole("link", { name: "Review AI consent" });
    expect(consentUnlock.getAttribute("href")).toBe("/settings#privacy");
    expect(consentUnlock.classList.contains("bg-primary")).toBe(false);
    expect(consentUnlock.className.split(/\s+/)).toContain("border-border-control");
    const consentPracticeLinks = within(consentSection).getAllByRole("link");
    expect(consentPracticeLinks.filter((link) => link.classList.contains("bg-primary"))).toHaveLength(0);
    expect(
      within(consentSection).getByRole("link", { name: "Study" }).className,
    ).toContain("border-border-control");
    fireEvent.click(screen.getByRole("button", { name: "30 min" }));
    expect(
      screen
        .getByRole("link", { name: "Review AI consent for guided practice" })
        .getAttribute("href"),
    ).toBe("/settings#privacy");
    expect(
      screen.getByText("Guided practice stays locked until you review AI consent."),
    ).toBeTruthy();
  });
});

describe("CompetencyHub solid button (R42)", () => {
  it("has one solid link, on the next step", () => {
    renderHub();

    const solid = screen
      .getAllByRole("link")
      .filter((link) => link.classList.contains("bg-primary"));
    expect(solid.map((link) => link.textContent)).toEqual(["Read target expectation"]);
  });

  it("opens all level expectations with the chevron pattern (R39)", () => {
    renderHub();

    const summary = screen.getByText("All level expectations");
    expect(summary.classList.contains("list-none")).toBe(true);
    expect(summary.querySelector("svg")).toBeTruthy();
  });
});
