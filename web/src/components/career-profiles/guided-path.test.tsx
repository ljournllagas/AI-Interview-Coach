// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import type { CompetencyHubView, LearningLevel } from "@/lib/career-profiles/types";

import { GuidedPath } from "./guided-path";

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
      skills: [],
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
    studyResources: [
      {
        kind: "knowledge",
        title: "Efficient Querying - EF Core",
        url: "https://learn.microsoft.com/ef/core/performance/efficient-querying",
        notes: "Query notes.",
      },
    ],
    studyWorkspaces: [],
    prepQuestions: [
      {
        id: "dotnet-backend-engineer:dotnet.efcore-data-access:junior:1",
        level: "junior",
        question: "How do EF Core migrations work?",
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

function renderPath({
  view = hub(),
  learningLevel = "mid",
  aiBlocked = false,
  blockers = { needsKey: false, needsConsent: false },
  account = null,
}: {
  view?: CompetencyHubView;
  learningLevel?: LearningLevel;
  aiBlocked?: boolean;
  blockers?: { needsKey: boolean; needsConsent: boolean };
  account?: string | null;
} = {}) {
  return render(
    <GuidedPath
      hub={view}
      learningLevel={learningLevel}
      aiBlocked={aiBlocked}
      blockers={blockers}
      account={account}
    />,
  );
}

function stepTitles(): string[] {
  const list = screen.getByRole("list", { name: "Guided competency path steps" });
  return within(list)
    .getAllByRole("listitem")
    .map((item) => within(item).getByRole("checkbox").nextElementSibling?.textContent ?? "");
}

afterEach(() => {
  cleanup();
  window.localStorage.clear();
});

describe("GuidedPath", () => {
  it("shows the first three steps for the default 10-minute session", () => {
    renderPath();

    expect(screen.getByRole("region", { name: "Guided learning path" })).toBeTruthy();
    expect(screen.getByRole("heading", { level: 2, name: "Start here" })).toBeTruthy();
    expect(
      screen.getByText(
        "Pick a session length and work down the steps; practice you have already done is checked for you, and your checks stay on this page only.",
      ),
    ).toBeTruthy();
    // One plain sentence: no internal terms in the intro.
    const intro = screen.getByText(/^Pick a session length/).textContent ?? "";
    expect(intro).not.toMatch(/mastery|Proficiency|evidence|Prep Bank/);
    expect(intro.match(/\./g)).toHaveLength(1);

    const tenMin = screen.getByRole("button", { name: "10 min" });
    expect(tenMin.getAttribute("aria-pressed")).toBe("true");
    expect(screen.getByRole("button", { name: "20 min" }).getAttribute("aria-pressed")).toBe("false");
    expect(screen.getByRole("button", { name: "30 min" }).getAttribute("aria-pressed")).toBe("false");

    expect(stepTitles()).toEqual(["Know the target", "Learn", "Check terms"]);
    expect(screen.queryByText("Recall and practice")).toBeNull();
    expect(screen.queryByText("Prove it")).toBeNull();
    expect(screen.getByRole("status").textContent).toBe("Next step: Know the target");
    expect(screen.getByText("Read the Mid-level expectation for this competency.")).toBeTruthy();
  });

  it("saves_checked_steps_per_account_and_competency_and_restores_them", () => {
    const first = renderPath({ account: "ada@example.com" });
    expect(screen.getByText(/your checks are saved in this browser\./)).toBeTruthy();

    fireEvent.click(screen.getByRole("checkbox", { name: "Know the target" }));
    expect(screen.getByRole("status").textContent).toBe("Next step: Learn");
    first.unmount();

    renderPath({ account: "ada@example.com" });
    expect(
      (screen.getByRole("checkbox", { name: "Know the target" }) as HTMLInputElement).checked,
    ).toBe(true);
    expect(screen.getByRole("status").textContent).toBe("Next step: Learn");
    cleanup();

    // Another account, or another competency, starts with a clean checklist.
    renderPath({ account: "grace@example.com" });
    expect(
      (screen.getByRole("checkbox", { name: "Know the target" }) as HTMLInputElement).checked,
    ).toBe(false);
    cleanup();
    renderPath({
      account: "ada@example.com",
      view: hub({ competency: { ...hub().competency, key: "dotnet.async" } }),
    });
    expect(
      (screen.getByRole("checkbox", { name: "Know the target" }) as HTMLInputElement).checked,
    ).toBe(false);
  });

  it("does_not_store_the_account_email_in_plain_text", () => {
    renderPath({ account: "ada@example.com" });
    fireEvent.click(screen.getByRole("checkbox", { name: "Learn" }));

    const keys = Object.keys(window.localStorage);
    expect(keys).toHaveLength(1);
    expect(keys[0]).toMatch(/^guided-path-v1:/);
    expect(keys[0]).not.toContain("ada");
    expect(keys[0]).toContain("dotnet-backend-engineer:dotnet.efcore-data-access");
  });

  it("without_an_account_keeps_checks_on_the_page_only", () => {
    renderPath();
    fireEvent.click(screen.getByRole("checkbox", { name: "Learn" }));

    expect(Object.keys(window.localStorage)).toHaveLength(0);
  });

  it("checks_practice_steps_from_real_evidence", () => {
    renderPath({
      view: hub({
        mastery: { ...hub().mastery, drillEvidenceCount: 1 },
        studyWorkspaces: [{ id: "w1", topic: "EF Core", updatedAt: "2026-12-20T00:00:00Z" }],
      }),
    });
    fireEvent.click(screen.getByRole("button", { name: "30 min" }));

    for (const title of ["Recall and practice", "Prove it"]) {
      const checkbox = screen.getByRole("checkbox", { name: title }) as HTMLInputElement;
      expect(checkbox.checked).toBe(true);
      expect(checkbox.disabled).toBe(true);
      expect(checkbox.getAttribute("aria-describedby")).toBeTruthy();
      expect(document.getElementById(checkbox.getAttribute("aria-describedby")!)?.textContent).toBe(
        "Done from your practice history",
      );
    }
    expect(
      (screen.getByRole("checkbox", { name: "Know the target" }) as HTMLInputElement).disabled,
    ).toBe(false);
    expect(screen.getByRole("status").textContent).toBe("Next step: Know the target");
  });

  it("makes each checkbox and title a 44px label target", () => {
    renderPath();

    for (const title of ["Know the target", "Learn", "Check terms"]) {
      const checkbox = screen.getByRole("checkbox", { name: title });
      const label = checkbox.closest("label");
      expect(label).toBeTruthy();
      expect(label?.className).toContain("min-h-11");
      expect(label?.className).toContain("min-w-11");
      expect(label?.textContent).toBe(title);
    }
  });

  it("lays each step out as one row from lg with the step left and links right on the title row", () => {
    renderPath();
    fireEvent.click(screen.getByRole("button", { name: "30 min" }));

    const list = screen.getByRole("list", { name: "Guided competency path steps" });
    const steps = within(list).getAllByRole("listitem");
    expect(steps.length).toBeGreaterThan(0);
    for (const step of steps) {
      const tokens = step.className.split(/\s+/);
      expect(tokens).toEqual(
        expect.arrayContaining(["flex", "flex-col", "lg:flex-row", "lg:items-start", "lg:justify-between"]),
      );
      // Centring the row put the links between the title and the description.
      expect(tokens).not.toContain("lg:items-center");
      expect(tokens).not.toContain("gap-1.5");
      const stepColumn = step.firstElementChild as HTMLElement;
      const linksColumn = step.lastElementChild as HTMLElement;
      expect(stepColumn.contains(within(step).getByRole("checkbox"))).toBe(true);
      expect(stepColumn.querySelector("p.text-sm")).toBeTruthy();
      expect(linksColumn.contains(within(step).getAllByRole("link")[0])).toBe(true);
      expect(linksColumn.className.split(/\s+/)).toContain("lg:justify-end");
      expect(linksColumn.className.split(/\s+/)).not.toContain("lg:items-center");
      // The title label and each link are both 44px, so their text shares a line.
      expect(stepColumn.querySelector("label")?.className).toContain("min-h-11");
      for (const link of within(linksColumn).getAllByRole("link")) {
        expect(link.className).toContain("min-h-11");
      }
    }
  });

  it("keeps the prove-it notes readable at 14px with limited line length", () => {
    renderPath({ aiBlocked: true, blockers: { needsKey: true, needsConsent: false } });
    fireEvent.click(screen.getByRole("button", { name: "30 min" }));

    const proveItStep = screen.getByRole("checkbox", { name: "Prove it" }).closest("li") as HTMLElement;
    const notes = [
      within(proveItStep).getByText("Guided practice stays locked until you add a Gemini API key."),
      within(proveItStep).getByText(
        "Study opens with this topic ready. Nothing is created until you choose to start. Interview practice needs a Gemini API key and current AI consent.",
      ),
    ];
    for (const note of notes) {
      expect(note.className).toContain("text-sm");
      expect(note.className).toContain("max-w-prose");
    }
    expect(proveItStep.className.split(/\s+/)).not.toContain("gap-1.5");
  });

  it("updates the next-step status as steps are checked and unchecked", () => {
    renderPath();

    const knowTarget = screen.getByRole("checkbox", { name: "Know the target" });
    const learn = screen.getByRole("checkbox", { name: "Learn" });
    const checkTerms = screen.getByRole("checkbox", { name: "Check terms" });

    fireEvent.click(knowTarget);
    expect(screen.getByRole("status").textContent).toBe("Next step: Learn");
    fireEvent.click(learn);
    expect(screen.getByRole("status").textContent).toBe("Next step: Check terms");
    fireEvent.click(checkTerms);
    expect(screen.getByRole("status").textContent).toBe("All steps in this session are checked.");
    fireEvent.click(learn);
    expect(screen.getByRole("status").textContent).toBe("Next step: Learn");
  });

  it("reveals steps for 20 and 30 minutes while keeping checked state", () => {
    renderPath();

    fireEvent.click(screen.getByRole("checkbox", { name: "Know the target" }));
    fireEvent.click(screen.getByRole("button", { name: "20 min" }));

    expect(screen.getByRole("button", { name: "20 min" }).getAttribute("aria-pressed")).toBe("true");
    expect(screen.getByRole("button", { name: "10 min" }).getAttribute("aria-pressed")).toBe("false");
    expect(stepTitles()).toEqual([
      "Know the target",
      "Learn",
      "Check terms",
      "Recall and practice",
    ]);
    expect(screen.queryByText("Prove it")).toBeNull();
    expect((screen.getByRole("checkbox", { name: "Know the target" }) as HTMLInputElement).checked).toBe(
      true,
    );
    expect(screen.getByRole("status").textContent).toBe("Next step: Learn");

    fireEvent.click(screen.getByRole("button", { name: "30 min" }));
    expect(stepTitles()).toEqual([
      "Know the target",
      "Learn",
      "Check terms",
      "Recall and practice",
      "Prove it",
    ]);
    expect((screen.getByRole("checkbox", { name: "Know the target" }) as HTMLInputElement).checked).toBe(
      true,
    );
    fireEvent.click(screen.getByRole("checkbox", { name: "Prove it" }));

    fireEvent.click(screen.getByRole("button", { name: "10 min" }));
    expect(stepTitles()).toEqual(["Know the target", "Learn", "Check terms"]);
    expect(screen.getByRole("status").textContent).toBe("Next step: Learn");

    fireEvent.click(screen.getByRole("button", { name: "30 min" }));
    expect((screen.getByRole("checkbox", { name: "Prove it" }) as HTMLInputElement).checked).toBe(
      true,
    );
  });

  it("builds the exact links for each step", () => {
    renderPath();

    expect(
      screen.getByRole("link", { name: "Read target expectation" }).getAttribute("href"),
    ).toBe("#hub-target-expectation");
    expect(screen.getByRole("link", { name: "Curated resources" }).getAttribute("href")).toBe(
      "#hub-resources",
    );
    expect(
      screen.getByRole("link", { name: "Open Prep Bank question" }).getAttribute("href"),
    ).toBe(
      "/drills?profile=dotnet-backend-engineer&competency=dotnet.efcore-data-access&question=dotnet-backend-engineer%3Adotnet.efcore-data-access%3Ajunior%3A1#prep-bank",
    );
    expect(
      screen.getByRole("link", { name: "Open glossary for this competency" }).getAttribute("href"),
    ).toBe(
      "/glossary?profile=dotnet-backend-engineer&competency=dotnet.efcore-data-access",
    );

    fireEvent.click(screen.getByRole("button", { name: "30 min" }));

    expect(
      screen.getByRole("link", { name: "Practice Prep Bank question" }).getAttribute("href"),
    ).toBe(
      "/drills?profile=dotnet-backend-engineer&competency=dotnet.efcore-data-access&question=dotnet-backend-engineer%3Adotnet.efcore-data-access%3Ajunior%3A1#prep-bank",
    );
    expect(
      screen
        .getByRole("link", { name: "Open Interview Drill: Diagnosing an N+1 query" })
        .getAttribute("href"),
    ).toBe("/drills?profile=dotnet-backend-engineer&drill=dotnet-ef-n-plus-one");
    expect(
      screen
        .getByRole("link", { name: "Practice Coding Lab: Keyset page filter" })
        .getAttribute("href"),
    ).toBe("/coding?challenge=keyset-page-filter#challenge-keyset-page-filter");
    expect(
      screen.getByRole("link", { name: "Start learning interview" }).getAttribute("href"),
    ).toBe(
      "/interviews/new?profile=dotnet-backend-engineer&level=mid&mode=learning&competency=dotnet.efcore-data-access",
    );
    expect(screen.getByRole("link", { name: "Open Study" }).getAttribute("href")).toBe(
      "/study?profile=dotnet-backend-engineer&competency=dotnet.efcore-data-access",
    );
    expect(
      screen.getByText(
        "Study opens with this topic ready. Nothing is created until you choose to start. Interview practice needs a Gemini API key and current AI consent.",
      ),
    ).toBeTruthy();
  });

  it("opens the Prep Bank question at the learner's level", () => {
    renderPath({
      view: hub({
        prepQuestions: [
          { id: "q-junior", level: "junior", question: "Junior?" },
          { id: "q-mid", level: "mid", question: "Mid?" },
        ],
      }),
    });

    expect(
      screen.getByRole("link", { name: "Open Prep Bank question" }).getAttribute("href"),
    ).toContain("question=q-mid#");
  });

  it.each([
    ["junior", "Junior drill"],
    ["mid", "Older drill"],
    ["senior", "Older drill"],
    ["architect", "Older drill"],
  ] as const)("opens the drill closest to the %s level", (learningLevel, title) => {
    renderPath({
      learningLevel,
      view: hub({
        drills: [
          // Written for mid-level and senior, and for junior and mid-level.
          { id: "dotnet-async-threadpool", title: "Older drill" },
          { id: "dotnet-three-calls-in-a-row", title: "Junior drill" },
        ],
      }),
    });
    fireEvent.click(screen.getByRole("button", { name: "30 min" }));

    expect(
      screen.getAllByRole("link", { name: /^Open Interview Drill:/ }).map((link) => link.textContent),
    ).toEqual([`Open Interview Drill: ${title}`]);
  });

  it("encodes special characters in hub keys without pre-encoding them", () => {
    renderPath({
      view: hub({
        profileKey: "a/b c",
        competency: { ...hub().competency, key: "x:y" },
        prepQuestions: [{ id: "p:q/r", level: "junior", question: "Question?" }],
        drills: [{ id: "d/e f", title: "Drill" }],
        codingChallenges: [
          { key: "a/b c", title: "Challenge", language: "csharp", difficulty: "medium" },
        ],
      }),
    });

    expect(
      screen.getByRole("link", { name: "Open Prep Bank question" }).getAttribute("href"),
    ).toBe("/drills?profile=a%2Fb%20c&competency=x%3Ay&question=p%3Aq%2Fr#prep-bank");
    expect(
      screen.getByRole("link", { name: "Open glossary for this competency" }).getAttribute("href"),
    ).toBe("/glossary?profile=a%2Fb%20c&competency=x%3Ay");

    fireEvent.click(screen.getByRole("button", { name: "30 min" }));

    expect(screen.getByRole("link", { name: "Open Interview Drill: Drill" }).getAttribute("href")).toBe(
      "/drills?profile=a%2Fb%20c&drill=d%2Fe%20f",
    );
    expect(
      screen.getByRole("link", { name: "Practice Coding Lab: Challenge" }).getAttribute("href"),
    ).toBe("/coding?challenge=a%2Fb%20c#challenge-a/b c");
    expect(
      screen.getByRole("link", { name: "Start learning interview" }).getAttribute("href"),
    ).toBe("/interviews/new?profile=a%2Fb%20c&level=mid&mode=learning&competency=x%3Ay");
    expect(screen.getByRole("link", { name: "Open Study" }).getAttribute("href")).toBe(
      "/study?profile=a%2Fb%20c&competency=x%3Ay",
    );
  });

  it("drops_empty_lines_and_keeps_each_step_useful_when_content_is_missing", () => {
    renderPath({
      view: hub({ prepQuestions: [], drills: [], codingChallenges: [] }),
    });
    fireEvent.click(screen.getByRole("button", { name: "20 min" }));

    expect(screen.queryByText(/No Prep Bank question/)).toBeNull();
    expect(screen.queryByText(/No Interview Drill is linked/)).toBeNull();
    expect(screen.queryByText(/No Coding Lab challenge is linked/)).toBeNull();
    expect(
      screen.getByRole("link", { name: "Open Prep Bank" }).getAttribute("href"),
    ).toBe("/drills?view=prep-bank&profile=dotnet-backend-engineer");
    expect(
      screen.getByRole("link", { name: "Practice Prep Bank" }).getAttribute("href"),
    ).toBe("/drills?view=prep-bank&profile=dotnet-backend-engineer");
    expect(screen.getByRole("link", { name: "Curated resources" }).getAttribute("href")).toBe(
      "#hub-resources",
    );
    expect(screen.queryByRole("link", { name: "Practice Prep Bank question" })).toBeNull();
    expect(screen.queryByRole("link", { name: /Open Interview Drill:/ })).toBeNull();
    expect(screen.queryByRole("link", { name: /Practice Coding Lab:/ })).toBeNull();
    expect(screen.getByRole("link", { name: "Read target expectation" })).toBeTruthy();
  });

  it("never_links_to_hub_resources_when_there_are_no_resources", () => {
    renderPath({
      view: hub({ studyResources: [], prepQuestions: [], drills: [], codingChallenges: [] }),
    });
    fireEvent.click(screen.getByRole("button", { name: "30 min" }));

    const hashLinks = screen
      .getAllByRole("link")
      .filter((link) => link.getAttribute("href") === "#hub-resources");
    expect(hashLinks).toHaveLength(0);
    expect(screen.queryByRole("link", { name: "Curated resources" })).toBeNull();
    expect(screen.queryByRole("link", { name: "Open curated resources" })).toBeNull();
    expect(
      screen.getByRole("link", { name: "Open Prep Bank" }).getAttribute("href"),
    ).toBe("/drills?view=prep-bank&profile=dotnet-backend-engineer");
    expect(
      screen.getByRole("link", { name: "Practice Prep Bank" }).getAttribute("href"),
    ).toBe("/drills?view=prep-bank&profile=dotnet-backend-engineer");
    expect(screen.getByRole("link", { name: "Open glossary for this competency" })).toBeTruthy();
    expect(screen.getByRole("link", { name: "Read target expectation" })).toBeTruthy();
    expect(screen.getByRole("link", { name: "Open Study" })).toBeTruthy();
  });

  it("omits_a_filtered_prep_bank_link_when_another_practice_action_exists", () => {
    renderPath({
      view: hub({ prepQuestions: [] }),
    });
    fireEvent.click(screen.getByRole("button", { name: "20 min" }));

    expect(screen.queryByRole("link", { name: "Practice Prep Bank" })).toBeNull();
    expect(screen.queryByRole("link", { name: "Practice Prep Bank question" })).toBeNull();
    expect(
      screen
        .getByRole("link", { name: "Open Interview Drill: Diagnosing an N+1 query" })
        .getAttribute("href"),
    ).toBe("/drills?profile=dotnet-backend-engineer&drill=dotnet-ef-n-plus-one");
  });

  it("shows the Gemini API key settings link with locked copy when AI is blocked", () => {
    renderPath({ aiBlocked: true, blockers: { needsKey: true, needsConsent: false } });
    fireEvent.click(screen.getByRole("button", { name: "30 min" }));

    const unlock = screen.getByRole("link", { name: "Add Gemini API key for guided practice" });
    expect(unlock.getAttribute("href")).toBe("/settings#gemini-key");
    expect(unlock.textContent).toBe("Add Gemini API key");
    expect(
      screen.getByText("Guided practice stays locked until you add a Gemini API key."),
    ).toBeTruthy();
    expect(screen.queryByRole("link", { name: "Start learning interview" })).toBeNull();
    expect(screen.getByRole("link", { name: "Open Study" }).getAttribute("href")).toBe(
      "/study?profile=dotnet-backend-engineer&competency=dotnet.efcore-data-access",
    );
    expect(
      screen.getByText(
        "Study opens with this topic ready. Nothing is created until you choose to start. Interview practice needs a Gemini API key and current AI consent.",
      ),
    ).toBeTruthy();
  });

  it("shows the AI consent settings link with locked copy when consent is missing", () => {
    renderPath({ aiBlocked: true, blockers: { needsKey: false, needsConsent: true } });
    fireEvent.click(screen.getByRole("button", { name: "30 min" }));

    const review = screen.getByRole("link", { name: "Review AI consent for guided practice" });
    expect(review.getAttribute("href")).toBe("/settings#privacy");
    expect(review.textContent).toBe("Review AI consent");
    expect(
      screen.getByText("Guided practice stays locked until you review AI consent."),
    ).toBeTruthy();
    expect(screen.queryByRole("link", { name: "Start learning interview" })).toBeNull();
    expect(screen.getByRole("link", { name: "Open Study" })).toBeTruthy();
  });

  it("shows the learning interview link when AI is available", () => {
    renderPath();
    fireEvent.click(screen.getByRole("button", { name: "30 min" }));

    expect(screen.getByRole("link", { name: "Start learning interview" })).toBeTruthy();
    expect(screen.queryByRole("link", { name: /for guided practice/ })).toBeNull();
    expect(screen.getByRole("link", { name: "Open Study" })).toBeTruthy();
    expect(
      screen.getByText(
        "Study opens with this topic ready. Nothing is created until you choose to start. Interview practice needs a Gemini API key and current AI consent.",
      ),
    ).toBeTruthy();
  });

  it("keeps checklist state in memory without storage or history writes", () => {
    const localSet = vi.spyOn(Storage.prototype, "setItem");
    const historyPush = vi.spyOn(window.history, "pushState");
    const historyReplace = vi.spyOn(window.history, "replaceState");

    renderPath();
    fireEvent.click(screen.getByRole("checkbox", { name: "Know the target" }));
    fireEvent.click(screen.getByRole("button", { name: "30 min" }));
    fireEvent.click(screen.getByRole("checkbox", { name: "Prove it" }));
    fireEvent.click(screen.getByRole("button", { name: "10 min" }));
    fireEvent.click(screen.getByRole("checkbox", { name: "Know the target" }));

    expect(localSet).not.toHaveBeenCalled();
    expect(historyPush).not.toHaveBeenCalled();
    expect(historyReplace).not.toHaveBeenCalled();
  });
});

describe("GuidedPath solid action (R42)", () => {
  const solid = () =>
    screen
      .queryAllByRole("link")
      .filter((link) => link.classList.contains("bg-primary"))
      .map((link) => link.textContent);
  const check = (name: string) => fireEvent.click(screen.getByRole("checkbox", { name }));

  it("moves the one solid link along the steps, then shows none", () => {
    renderPath();
    fireEvent.click(screen.getByRole("button", { name: "30 min" }));

    expect(solid()).toEqual(["Read target expectation"]);
    check("Know the target");
    expect(solid()).toEqual(["Open Prep Bank question"]);
    expect(screen.getByRole("link", { name: "Curated resources" }).className).toContain("tap-link");
    check("Learn");
    expect(solid()).toEqual(["Open glossary for this competency"]);
    check("Check terms");
    expect(solid()).toEqual(["Practice Prep Bank question"]);
    check("Recall and practice");
    expect(solid()).toEqual(["Start learning interview"]);
    check("Prove it");
    expect(solid()).toEqual([]);
  });

  it("takes the first link of Recall practice, and Study when AI is off", () => {
    renderPath({
      view: hub({ prepQuestions: [] }),
      aiBlocked: true,
      blockers: { needsKey: true, needsConsent: false },
    });
    fireEvent.click(screen.getByRole("button", { name: "30 min" }));
    check("Know the target");
    expect(solid()).toEqual(["Open Prep Bank"]);
    check("Learn");
    check("Check terms");
    expect(solid()).toEqual(["Open Interview Drill: Diagnosing an N+1 query"]);
    check("Recall and practice");
    expect(solid()).toEqual(["Open Study"]);
  });
});
