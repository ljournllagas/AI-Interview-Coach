// @vitest-environment jsdom
import { cleanup, createEvent, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { StrictMode } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AiAccessProvider } from "@/components/ai/ai-access-provider";
import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { requestFirstLesson } from "@/lib/study/first-lesson";
import type { StudyWorkspaceView } from "@/lib/study/types";

import { StudyWorkspace } from "./study-workspace";

const { pushMock, refreshMock } = vi.hoisted(() => ({
  pushMock: vi.fn(),
  refreshMock: vi.fn(),
}));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push: pushMock, refresh: refreshMock }),
}));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

function workspace(overrides: Partial<StudyWorkspaceView> = {}): StudyWorkspaceView {
  return {
    id: "ws-1",
    topic: "Distributed systems",
    missionMarkdown: "Lead reliable services.",
    notesMarkdown: "Review queues.",
    careerProfileKey: "dotnet-backend-engineer",
    careerProfileDisplayName: ".NET Backend Engineer",
    competencyKey: "dotnet.async-concurrency",
    competencyDisplayName: "Async and concurrency",
    resources: [
      {
        id: "res-1",
        kind: "knowledge",
        title: "Queue guide",
        url: "https://example.com/queues",
        notes: "## Delivery\nAt-least-once allows duplicates.",
        createdAt: "2026-12-19T00:00:00Z",
        updatedAt: "2026-12-19T00:00:00Z",
      },
    ],
    lessons: [
      {
        id: "lesson-1",
        studyWorkspaceId: "ws-1",
        lessonNumber: 1,
        title: "Delivery semantics",
        missionTie: "Ties delivery to reliable messaging.",
        oneWin: "Explain duplicate delivery.",
        bodyMarkdown: "Use **idempotency keys**.\n\n| Pattern | Use |\n| - | - |\n| Outbox | Publish |",
        primaryResourceId: "res-1",
        primaryResourceTitle: "Queue guide",
        citations: [{ kind: "resource", sourceId: "res-1", label: "Queue guide" }],
        followUpReminder: "Review tomorrow.",
        quiz: [
          { id: "q1", prompt: "What does at-least-once allow?", options: ["Duplicates", "No delivery", "Exactly once"] },
          { id: "q2", prompt: "Which key deduplicates?", options: ["Timestamp", "Idempotency key", "Session id"] },
        ],
        completedAt: null,
        attemptCount: 0,
        latestAttempt: null,
        promptVersion: "study-lesson-1",
        modelId: "test-reasoning",
        createdAt: "2026-12-19T00:00:00Z",
        updatedAt: "2026-12-19T00:00:00Z",
      },
    ],
    referenceDocs: [
      {
        id: "ref-1",
        studyWorkspaceId: "ws-1",
        title: "Queue reference",
        bodyMarkdown: "Reference notes.",
        citations: [{ kind: "app_evidence", sourceId: "app-evidence:learning-records", label: "Learning records" }],
        promptVersion: "study-reference-1",
        modelId: "test-reasoning",
        createdAt: "2026-12-19T00:00:00Z",
        updatedAt: "2026-12-19T00:00:00Z",
      },
    ],
    learningRecords: [
      {
        id: "rec-1",
        studyWorkspaceId: "ws-1",
        title: "My takeaway",
        bodyMarkdown: "Queues trade latency for resilience.",
        createdAt: "2026-12-19T00:00:00Z",
        updatedAt: "2026-12-19T00:00:00Z",
      },
    ],
    createdAt: "2026-12-19T00:00:00Z",
    updatedAt: "2026-12-19T00:00:00Z",
    ...overrides,
  };
}

beforeEach(() => {
  apiFetchMock.mockReset();
  pushMock.mockReset();
  refreshMock.mockReset();
  Object.defineProperty(HTMLElement.prototype, "scrollIntoView", {
    value: vi.fn(),
    configurable: true,
    writable: true,
  });
});

afterEach(() => {
  cleanup();
  window.history.replaceState(null, "", "/");
});

function detailsFor(summaryText: string): HTMLDetailsElement {
  const details = screen.getByText(summaryText).closest("details");
  if (!details) throw new Error(`No details for ${summaryText}`);
  return details as HTMLDetailsElement;
}

describe("StudyWorkspace", () => {
  it("links the workspace to its competency hub when profile and competency keys exist", () => {
    render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );

    const hubLink = screen.getByRole("link", {
      name: "Open competency hub for Async and concurrency",
    });
    expect(hubLink.getAttribute("href")).toBe(
      "/career-profiles/dotnet-backend-engineer/competencies/dotnet.async-concurrency",
    );
    expect(hubLink.textContent).toBe("Open competency hub");
    expect(hubLink.className).toContain("min-h-11");
    expect(hubLink.className).toContain("w-fit");

    cleanup();
    render(
      <StudyWorkspace
        initial={workspace({
          careerProfileKey: null,
          careerProfileDisplayName: null,
          competencyKey: null,
          competencyDisplayName: null,
        })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );
    expect(screen.queryByRole("link", { name: /Open competency hub/ })).toBeNull();
  });

  it("puts the workspace header items in one wrapping row below Back to Study and the delete dialog in an end-of-page danger zone", () => {
    const { container } = render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );

    const back = screen.getByRole("link", { name: "Back to Study" });
    const profile = screen.getByText("Linked to .NET Backend Engineer");
    const hub = screen.getByRole("link", {
      name: "Open competency hub for Async and concurrency",
    });
    const rename = screen.getByRole("button", { name: "Rename workspace" });
    const row = hub.parentElement as HTMLElement;

    expect(row.className).toContain("sm:flex-row");
    expect(row.className).toContain("sm:flex-wrap");
    expect(row.contains(profile)).toBe(true);
    expect(row.contains(rename)).toBe(true);
    expect(row.contains(back)).toBe(false);
    expect(back.compareDocumentPosition(row) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();

    const dangerTrigger = screen.getByRole("button", { name: "Delete this workspace" });
    const dangerZone = screen.getByText("Danger zone").closest("div") as HTMLElement;
    expect(dangerZone.className).toContain("border-danger/30");
    expect(dangerZone.className).toContain("print:hidden");
    expect(dangerZone.contains(dangerTrigger)).toBe(true);
    expect(dangerZone.className).not.toContain("sticky");
    expect(dangerZone.className).not.toContain("max-w-[820px]");
    const notes = container.querySelector("#study-notes") as HTMLElement;
    expect(
      notes.compareDocumentPosition(dangerZone) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(row.contains(dangerTrigger)).toBe(false);
  });

  it("names the primary source once when it is the only citation and keeps both lines otherwise", () => {
    const base = workspace().lessons[0];
    const { container } = render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );
    const lessonLi = container.querySelector("#study-lesson-lesson-1") as HTMLElement;
    expect(within(lessonLi).getByText("Source: Queue guide")).toBeTruthy();
    expect(within(lessonLi).queryByText(/Primary source:/)).toBeNull();
    expect(within(lessonLi).queryByText("Sources")).toBeNull();
    expect(within(lessonLi).getAllByText(/Queue guide/)).toHaveLength(1);

    cleanup();
    const multi = render(
      <StudyWorkspace
        initial={workspace({
          lessons: [
            {
              ...base,
              citations: [
                { kind: "resource", sourceId: "res-1", label: "Queue guide" },
                { kind: "app_evidence", sourceId: "app:1", label: "Learning records" },
              ],
            },
          ],
        })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );
    const multiLesson = multi.container.querySelector("#study-lesson-lesson-1") as HTMLElement;
    expect(within(multiLesson).getByText("Primary source: Queue guide")).toBeTruthy();
    expect(within(multiLesson).getByText("Sources")).toBeTruthy();
    expect(within(multiLesson).getByText("Learning records")).toBeTruthy();
  });

  it("keeps_disclosures_closed_by_default_and_lets_users_toggle_them", () => {
    render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );

    const resources = detailsFor("Show resources (1)");
    const reference = detailsFor("Show reference documents (1)");
    const records = detailsFor("Show learning records (1)");
    expect(resources.open).toBe(false);
    expect(reference.open).toBe(false);
    expect(records.open).toBe(false);

    fireEvent.click(screen.getByText("Show resources (1)"));
    expect(detailsFor("Show resources (1)").open).toBe(true);
    fireEvent.click(screen.getByText("Show resources (1)"));
    expect(detailsFor("Show resources (1)").open).toBe(false);

    fireEvent.click(screen.getByText("Show reference documents (1)"));
    expect(detailsFor("Show reference documents (1)").open).toBe(true);
    fireEvent.click(screen.getByText("Show reference documents (1)"));
    expect(detailsFor("Show reference documents (1)").open).toBe(false);

    fireEvent.click(screen.getByText("Show learning records (1)"));
    expect(detailsFor("Show learning records (1)").open).toBe(true);
    fireEvent.click(screen.getByText("Show learning records (1)"));
    expect(detailsFor("Show learning records (1)").open).toBe(false);
  });

  it("opens_and_focuses_resource_reference_and_record_focus_targets", () => {
    const cases = [
      {
        focus: { resourceId: "res-1" },
        summary: "Show resources (1)",
        targetId: "study-resource-res-1",
      },
      {
        focus: { referenceId: "ref-1" },
        summary: "Show reference documents (1)",
        targetId: "study-reference-ref-1",
      },
      {
        focus: { recordId: "rec-1" },
        summary: "Show learning records (1)",
        targetId: "study-record-rec-1",
      },
    ];

    for (const item of cases) {
      render(
        <StudyWorkspace
          initial={workspace()}
          aiConsentState="current"
          budgetExhausted={false}
          initialFocus={item.focus}
        />,
      );

      expect(detailsFor(item.summary).open).toBe(true);
      const target = document.getElementById(item.targetId);
      expect(target).toBeTruthy();
      expect(target?.getAttribute("tabindex")).toBe("-1");
      expect(target?.className).toContain("scroll-mt-16");
      expect(target?.className).toContain("focus-visible:ring-2");
      expect(document.activeElement).toBe(target);
      expect(HTMLElement.prototype.scrollIntoView).toHaveBeenCalledWith({ block: "start" });
      cleanup();
    }
  });

  it("ignores_unknown_blank_and_stale_focus_ids", () => {
    render(
      <StudyWorkspace
        initial={workspace()}
        aiConsentState="current"
        budgetExhausted={false}
        initialFocus={{ resourceId: "missing", referenceId: "   ", recordId: "" }}
      />,
    );

    expect(detailsFor("Show resources (1)").open).toBe(false);
    expect(detailsFor("Show reference documents (1)").open).toBe(false);
    expect(detailsFor("Show learning records (1)").open).toBe(false);
    expect(document.activeElement?.id).not.toBe("study-resource-missing");
    expect(HTMLElement.prototype.scrollIntoView).not.toHaveBeenCalledWith({ block: "start" });
  });

  it("prioritizes_resource_then_reference_then_record_when_multiple_focus_ids_match", () => {
    render(
      <StudyWorkspace
        initial={workspace()}
        aiConsentState="current"
        budgetExhausted={false}
        initialFocus={{ resourceId: "res-1", referenceId: "ref-1", recordId: "rec-1" }}
      />,
    );

    expect(detailsFor("Show resources (1)").open).toBe(true);
    expect(detailsFor("Show reference documents (1)").open).toBe(true);
    expect(detailsFor("Show learning records (1)").open).toBe(true);
    expect(document.activeElement?.id).toBe("study-resource-res-1");
    cleanup();

    render(
      <StudyWorkspace
        initial={workspace()}
        aiConsentState="current"
        budgetExhausted={false}
        initialFocus={{ referenceId: "ref-1", recordId: "rec-1" }}
      />,
    );

    expect(document.activeElement?.id).toBe("study-reference-ref-1");
  });

  it("resyncs_focus_on_prop_change_without_remount_and_keeps_user_opened_sections", () => {
    const base = workspace();
    const withExtras = workspace({
      resources: [base.resources[0], { ...base.resources[0], id: "res-2", title: "Second guide" }],
      referenceDocs: [
        base.referenceDocs[0],
        { ...base.referenceDocs[0], id: "ref-2", title: "Second reference" },
      ],
    });
    const { rerender } = render(
      <StudyWorkspace initial={withExtras} aiConsentState="current" budgetExhausted={false} />,
    );

    fireEvent.click(screen.getByText("Show resources (2)"));
    expect(detailsFor("Show resources (2)").open).toBe(true);

    rerender(
      <StudyWorkspace
        initial={withExtras}
        aiConsentState="current"
        budgetExhausted={false}
        initialFocus={{ referenceId: "ref-1" }}
      />,
    );
    expect(detailsFor("Show reference documents (2)").open).toBe(true);
    expect(detailsFor("Show resources (2)").open).toBe(true);
    expect(document.activeElement?.id).toBe("study-reference-ref-1");

    rerender(
      <StudyWorkspace
        initial={withExtras}
        aiConsentState="current"
        budgetExhausted={false}
        initialFocus={{ referenceId: "ref-2" }}
      />,
    );
    expect(detailsFor("Show reference documents (2)").open).toBe(true);
    expect(document.activeElement?.id).toBe("study-reference-ref-2");

    fireEvent.click(screen.getByText("Show learning records (1)"));
    rerender(
      <StudyWorkspace
        initial={withExtras}
        aiConsentState="current"
        budgetExhausted={false}
        initialFocus={{}}
      />,
    );
    expect(detailsFor("Show learning records (1)").open).toBe(true);
    expect(detailsFor("Show reference documents (2)").open).toBe(true);
    expect(detailsFor("Show resources (2)").open).toBe(true);

    rerender(
      <StudyWorkspace
        initial={withExtras}
        aiConsentState="current"
        budgetExhausted={false}
        initialFocus={{ resourceId: "missing" }}
      />,
    );
    expect(document.activeElement?.id).not.toBe("study-resource-missing");
  });

  it("renders every workspace section with markdown, citations and no internal provenance", () => {
    const { container } = render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );

    expect(screen.getByRole("navigation", { name: "Workspace sections" })).toBeTruthy();
    fireEvent.click(screen.getByText("Show resources (1)"));
    fireEvent.click(screen.getByText("Show reference documents (1)"));
    fireEvent.click(screen.getByText("Show learning records (1)"));
    expect(screen.getByRole("heading", { name: "Mission" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Resources" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Lessons" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Reference" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Learning records" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Notes" })).toBeTruthy();
    expect(screen.getByText("Knowledge")).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Lesson 1: Delivery semantics" })).toBeTruthy();
    expect(screen.getByText("One win").tagName).toBe("P");
    expect(screen.getByText("Retrieval quiz").tagName).toBe("P");
    expect(screen.getByText("Source: Queue guide")).toBeTruthy();
    expect(screen.getByText("Follow-up: Review tomorrow.")).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Queue reference" })).toBeTruthy();
    expect(screen.getByText("Queues trade latency for resilience.")).toBeTruthy();
    expect(container.querySelector("table")).toBeTruthy();
    expect(container.textContent).not.toContain("study-lesson-1");
    expect(container.textContent).not.toContain("test-reasoning");
    expect(container.textContent).not.toContain("knowledge");
  });

  it("renders lesson Markdown code blocks with escaped code", () => {
    const { container } = render(
      <StudyWorkspace
        initial={workspace({
          lessons: [
            {
              ...workspace().lessons[0],
              bodyMarkdown: [
                "**Summary.** Two samples follow.",
                "",
                "```csharp",
                'Console.WriteLine("<script>window.__xss = 1</script>");',
                "```",
                "",
                "```python",
                'print("<img src=x onerror=window.__xss=1>")',
                "```",
              ].join("\n"),
            },
          ],
        })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );

    expect(container.querySelector('pre[data-code-block="csharp"] code')?.textContent).toContain(
      'Console.WriteLine("<script>window.__xss = 1</script>");',
    );
    expect(container.querySelector('pre[data-code-block="python"] code')?.textContent).toContain(
      'print("<img src=x onerror=window.__xss=1>")',
    );
    expect(container.querySelector("script")).toBeNull();
    expect(container.querySelector("img")).toBeNull();
  });

  it("keeps the workspace section count pill at the 12px floor", () => {
    render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );

    const nav = screen.getByRole("navigation", { name: "Workspace sections" });
    const spans = [...nav.querySelectorAll("span")];
    expect(spans.some((span) => span.className.includes("text-[11px]"))).toBe(false);
    expect(spans.some((span) => span.className.includes("text-xs"))).toBe(true);
  });

  it("fades the edge of the section row that hides more links", () => {
    render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );

    const nav = screen.getByRole("navigation", { name: "Workspace sections" });
    const row = nav.querySelector("[data-scroll-cue]") as HTMLElement;
    // jsdom has no layout: the row fits, so nothing fades.
    expect(row.getAttribute("data-scroll-cue")).toBe("none");
    expect(row.className).toContain("overflow-x-auto");
    expect(nav.className).toContain("sticky");
    const edges = () =>
      [...nav.querySelectorAll("[data-scroll-edge]")].map((edge) =>
        edge.getAttribute("data-scroll-edge"),
      );
    expect(edges()).toEqual([]);

    let scrollLeft = 0;
    Object.defineProperty(row, "scrollWidth", { configurable: true, get: () => 700 });
    Object.defineProperty(row, "clientWidth", { configurable: true, get: () => 390 });
    Object.defineProperty(row, "scrollLeft", { configurable: true, get: () => scrollLeft });
    fireEvent.scroll(row);
    expect(row.getAttribute("data-scroll-cue")).toBe("right");
    expect(row.className).toContain("mask-image:linear-gradient(to_right");
    // A chevron marks the hidden edge too; it is decorative and never takes a click.
    expect(edges()).toEqual(["right"]);
    const right = nav.querySelector('[data-scroll-edge="right"]') as HTMLElement;
    expect(right.getAttribute("aria-hidden")).toBe("true");
    expect(right.className).toContain("pointer-events-none");
    expect(right.className).toContain("from-background");
    expect(right.querySelector("svg")).not.toBeNull();

    scrollLeft = 150;
    fireEvent.scroll(row);
    expect(row.getAttribute("data-scroll-cue")).toBe("both");
    expect(edges()).toEqual(["left", "right"]);

    scrollLeft = 310;
    fireEvent.scroll(row);
    expect(row.getAttribute("data-scroll-cue")).toBe("left");
    expect(edges()).toEqual(["left"]);
  });

  it("shows the key's billing tier once, next to the lesson generator", () => {
    render(
      <AiAccessProvider
        initialAiAccess={{
          keyState: "active",
          keySource: "personal",
          maskedKey: "••••••••1234",
          tier: "free",
          limitedMode: false,
          aiAvailable: true,
        }}
        initialAiConsentState="current"
      >
        <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />
      </AiAccessProvider>,
    );

    const notices = screen.getAllByText("Gemini key is on the free tier");
    // One notice per page, with the first AI action group; Reference does not repeat it.
    expect(notices.map((notice) => notice.closest("section[id]")?.id)).toEqual([
      "study-lessons",
    ]);
    expect(
      within(document.getElementById("study-reference") as HTMLElement).queryByText(
        /Gemini key/,
      ),
    ).toBeNull();
    // Nothing sits between the section row and the Mission card any more.
    const mission = document.getElementById("study-mission") as HTMLElement;
    for (const notice of notices) {
      expect(
        mission.compareDocumentPosition(notice) & Node.DOCUMENT_POSITION_FOLLOWING,
      ).toBeTruthy();
    }
  });

  it("keeps a non-skipping heading outline from sections through lesson prose", () => {
    const base = workspace();
    const withHeadings = workspace({
      lessons: [
        {
          ...base.lessons[0],
          bodyMarkdown:
            "## Start with the command count\n\nIntro.\n\n### A smaller step\n\nDetails.",
        },
      ],
      referenceDocs: [
        {
          ...base.referenceDocs[0],
          bodyMarkdown: "## Delivery checklist\n\nKeep it short.",
        },
      ],
    });

    const { container } = render(
      <StudyWorkspace initial={withHeadings} aiConsentState="current" budgetExhausted={false} />,
    );

    expect(
      screen.getByRole("heading", { level: 4, name: "Start with the command count" }),
    ).toBeTruthy();
    expect(screen.getByRole("heading", { level: 5, name: "A smaller step" })).toBeTruthy();
    expect(screen.getByRole("heading", { level: 2, name: "Mission" })).toBeTruthy();
    expect(screen.getByRole("heading", { level: 3, name: "Lesson 1: Delivery semantics" })).toBeTruthy();
    expect(screen.getByText("One win").tagName).toBe("P");
    expect(screen.getByText("Retrieval quiz").tagName).toBe("P");

    const levels = [...container.querySelectorAll("h1,h2,h3,h4,h5,h6")].map((heading) =>
      Number(heading.tagName.slice(1)),
    );
    for (let index = 1; index < levels.length; index += 1) {
      expect(levels[index] - levels[index - 1]).toBeLessThanOrEqual(1);
    }
  });

  it("explains limited-mode study honestly and points at Interview Drills", () => {
    render(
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
        <StudyWorkspace
          initial={workspace({ resources: [], lessons: [], referenceDocs: [], learningRecords: [] })}
          aiConsentState="current"
          budgetExhausted={false}
        />
      </AiAccessProvider>,
    );

    expect(
      screen.getByText(
        /Resources, notes and learning records work without a key\. Lessons, retrieval quizzes and references need a Gemini key\./,
      ).textContent,
    ).toMatch(/^Resources, notes and learning records work without a key\./);
    expect(
      screen.getAllByText(
        /Resources, notes and learning records work without a key\. Lessons, retrieval quizzes and references need a Gemini key\./,
      ),
    ).toHaveLength(1);
    expect(screen.queryByText("Needs a Gemini key.")).toBeNull();
    expect(
      screen.getByRole("link", { name: "Open Interview Drills" }).getAttribute("href"),
    ).toBe("/drills?profile=dotnet-backend-engineer");
    const keyCta = within(screen.getByRole("status")).getByRole("link", {
      name: "Add Gemini API key",
    });
    expect(keyCta.getAttribute("href")).toBe("/settings#gemini-key");
    expect(keyCta.className.split(/\s+/)).not.toContain("bg-primary");
    expect(screen.queryByRole("button", { name: "Generate lesson" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Generate reference" })).toBeNull();
    expect(screen.getByRole("status").textContent).toContain(
      "AI features need your own Gemini API key.",
    );
    expect(screen.getByRole("status").textContent).not.toContain("You're in limited mode");
  });

  it("puts resources first and open only when AI is off", () => {
    const sectionIds = () =>
      Array.from(document.querySelectorAll("section[id^='study-']")).map((section) => section.id);
    const resourcesOpen = () =>
      (document.querySelector("#study-resources details") as HTMLDetailsElement).open;
    const { unmount } = render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );
    expect(sectionIds().slice(0, 3)).toEqual(["study-mission", "study-lessons", "study-resources"]);
    expect(resourcesOpen()).toBe(false);
    unmount();

    render(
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
        <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />
      </AiAccessProvider>,
    );
    expect(sectionIds().slice(0, 3)).toEqual(["study-resources", "study-mission", "study-lessons"]);
    expect(resourcesOpen()).toBe(true);
    const nav = screen.getByRole("navigation", { name: "Workspace sections" });
    expect(within(nav).getAllByRole("link")[0].getAttribute("href")).toBe("#study-resources");
  });

  it("names AI consent when only consent blocks study generation", () => {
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
        initialAiConsentState="outdated"
      >
        <StudyWorkspace
          initial={workspace({ resources: [], lessons: [], referenceDocs: [], learningRecords: [] })}
          aiConsentState="outdated"
          budgetExhausted={false}
        />
      </AiAccessProvider>,
    );

    expect(
      screen.getByText(
        /Resources, notes and learning records work without a key\. Lessons, retrieval quizzes and references need AI consent\./,
      ),
    ).toBeTruthy();
    expect(screen.getByRole("status").textContent).toContain("AI privacy notice");
    expect(screen.queryByText("Needs AI consent.")).toBeNull();
    expect(screen.queryByText(/Needs a Gemini key\./)).toBeNull();
    expect(screen.queryByRole("button", { name: "Generate lesson" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Generate reference" })).toBeNull();
  });

  it("disables generation without resources, consent or budget and links the visible reason", () => {
    render(
      <StudyWorkspace
        initial={workspace({ resources: [] })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );
    expect(
      screen.getByText("Add at least one resource before generating a lesson."),
    ).toBeTruthy();
    const noResourceLesson = screen.getByRole("button", {
      name: "Generate next lesson",
    }) as HTMLButtonElement;
    expect(noResourceLesson.disabled).toBe(true);
    expect(
      document.getElementById(noResourceLesson.getAttribute("aria-describedby") ?? "")?.textContent,
    ).toContain("Add at least one resource before generating a lesson.");
    const noResourceReference = screen.getByRole("button", {
      name: "Generate reference",
    }) as HTMLButtonElement;
    expect(noResourceReference.disabled).toBe(true);
    expect(
      document.getElementById(noResourceReference.getAttribute("aria-describedby") ?? "")
        ?.textContent,
    ).toContain("Add at least one resource before generating a reference.");

    cleanup();
    render(<StudyWorkspace initial={workspace()} aiConsentState="outdated" budgetExhausted={false} />);
    expect(
      screen.getAllByText(/AI consent is not current/).length,
    ).toBeGreaterThanOrEqual(1);
    const consentLink = screen.getAllByRole("link", { name: "Review AI consent" })[0];
    expect(consentLink.getAttribute("href")).toBe("/settings#privacy");
    const consentLesson = screen.getByRole("button", {
      name: "Generate next lesson",
    }) as HTMLButtonElement;
    expect(consentLesson.disabled).toBe(true);
    expect(
      document.getElementById(consentLesson.getAttribute("aria-describedby") ?? "")?.textContent,
    ).toContain("AI consent is not current.");
    const consentReference = screen.getByRole("button", {
      name: "Generate reference",
    }) as HTMLButtonElement;
    expect(
      document.getElementById(consentReference.getAttribute("aria-describedby") ?? "")
        ?.textContent,
    ).toContain("AI consent is not current.");

    cleanup();
    render(<StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted />);
    expect(screen.getAllByText(/Monthly AI budget is used up/).length).toBeGreaterThanOrEqual(1);
    const budgetLesson = screen.getByRole("button", {
      name: "Generate next lesson",
    }) as HTMLButtonElement;
    expect(budgetLesson.disabled).toBe(true);
    expect(
      document.getElementById(budgetLesson.getAttribute("aria-describedby") ?? "")?.textContent,
    ).toContain("Monthly AI budget is used up.");
  });

  describe("first lesson from a topic button", () => {
    const generateCalls = () =>
      apiFetchMock.mock.calls.filter(([path]) => String(path).endsWith("/lessons/generate"));
    const settle = () => new Promise((resolve) => setTimeout(resolve, 20));

    afterEach(() => window.sessionStorage.clear());

    it("writes the lesson once, without another press, and opens it", async () => {
      requestFirstLesson("ws-1");
      apiFetchMock.mockResolvedValueOnce(workspace().lessons[0]).mockResolvedValueOnce(workspace());
      render(
        <StrictMode>
          <StudyWorkspace
            initial={workspace({ lessons: [] })}
            aiConsentState="current"
            budgetExhausted={false}
          />
        </StrictMode>,
      );

      const heading = await screen.findByRole("heading", { name: "Lesson 1: Delivery semantics" });
      expect((heading.closest("details") as HTMLDetailsElement).open).toBe(true);
      await settle();
      expect(generateCalls()).toHaveLength(1);
    });

    it.each([
      ["nothing asked for it", null, workspace({ lessons: [] })],
      ["another workspace asked for it", "ws-2", workspace({ lessons: [] })],
      ["the workspace has a lesson", "ws-1", workspace()],
    ])("writes nothing when %s", async (_reason, requestedId, initial) => {
      if (requestedId) requestFirstLesson(requestedId);
      render(<StudyWorkspace initial={initial} aiConsentState="current" budgetExhausted={false} />);
      await settle();
      expect(generateCalls()).toHaveLength(0);
    });

    it("writes nothing when the budget is used up", async () => {
      requestFirstLesson("ws-1");
      render(
        <StudyWorkspace initial={workspace({ lessons: [] })} aiConsentState="current" budgetExhausted />,
      );
      await settle();
      expect(generateCalls()).toHaveLength(0);
    });
  });

  it("generates a lesson explicitly with busy state and reloads the workspace", async () => {
    let resolvePost: (value: unknown) => void = () => undefined;
    const postPromise = new Promise((resolve) => {
      resolvePost = resolve;
    });
    const created = workspace({
      lessons: [
        ...workspace().lessons,
        {
          ...workspace().lessons[0],
          id: "lesson-2",
          lessonNumber: 2,
          title: "Idempotency in practice",
        },
      ],
    });
    apiFetchMock.mockReturnValueOnce(postPromise);
    apiFetchMock.mockResolvedValueOnce(created);

    render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Generate next lesson" }));
    const busy = await screen.findByRole("button", { name: "Generating." });
    expect((busy as HTMLButtonElement).disabled).toBe(true);
    expect(busy.getAttribute("aria-busy")).toBe("true");
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/study-workspaces/ws-1/lessons/generate", {
      method: "POST",
    });

    resolvePost({});
    expect(
      await screen.findByRole("heading", { name: "Lesson 2: Idempotency in practice" }),
    ).toBeTruthy();
    expect(
      (
        screen
          .getByRole("heading", { name: "Lesson 2: Idempotency in practice" })
          .closest("details") as HTMLDetailsElement
      ).open,
    ).toBe(true);
    await waitFor(() =>
      expect(document.activeElement?.id).toBe("study-lesson-lesson-2"),
    );
    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/study-workspaces/ws-1"),
    );
  });

  it("saves mission markdown through the workspace endpoint", async () => {
    const updated = workspace({ missionMarkdown: "New mission markdown." });
    apiFetchMock.mockResolvedValueOnce(updated);
    render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );

    const mission = within(screen.getByRole("region", { name: "Mission" }));
    fireEvent.click(mission.getByRole("button", { name: "Edit mission" }));
    fireEvent.change(mission.getByLabelText("Mission"), {
      target: { value: "New mission markdown." },
    });
    fireEvent.click(mission.getByRole("button", { name: "Save" }));

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/study-workspaces/ws-1", {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          topic: "Distributed systems",
          missionMarkdown: "New mission markdown.",
          notesMarkdown: "Review queues.",
        }),
      }),
    );
    await waitFor(() =>
      expect(mission.getAllByText("New mission markdown.").length).toBeGreaterThan(0),
    );
  });

  it("adds and deletes learning records", async () => {
    const newRecord = {
      id: "rec-2",
      studyWorkspaceId: "ws-1",
      title: "Second note",
      bodyMarkdown: "New insight.",
      createdAt: "2026-12-19T01:00:00Z",
      updatedAt: "2026-12-19T01:00:00Z",
    };
    const withRecord = workspace({ learningRecords: [...workspace().learningRecords, newRecord] });
    const withoutRecord = workspace();
    apiFetchMock
      .mockResolvedValueOnce(newRecord)
      .mockResolvedValueOnce(withRecord)
      .mockResolvedValueOnce(undefined)
      .mockResolvedValueOnce(withoutRecord);

    render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );
    const recordsSection = within(screen.getByRole("region", { name: "Learning records" }));
    fireEvent.click(recordsSection.getByRole("button", { name: "Add learning record" }));
    fireEvent.change(recordsSection.getByLabelText("Record title"), {
      target: { value: "Second note" },
    });
    fireEvent.change(recordsSection.getByLabelText("New learning record body"), {
      target: { value: "New insight." },
    });
    fireEvent.click(recordsSection.getByRole("button", { name: "Add record" }));

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/study-workspaces/ws-1/learning-records", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ title: "Second note", bodyMarkdown: "New insight." }),
      }),
    );
    expect(await recordsSection.findByText("New insight.")).toBeTruthy();
    fireEvent.click(recordsSection.getByText("Show learning records (2)"));

    const deleteTrigger = recordsSection.getAllByRole("button", { name: "Delete record" })[0];
    expect(deleteTrigger.className).toContain("border-danger/40");
    expect(deleteTrigger.className.split(/\s+/)).toContain("bg-surface");
    fireEvent.click(deleteTrigger);
    expect(apiFetchMock).toHaveBeenCalledTimes(2);
    const confirmDelete = recordsSection.getByRole("button", { name: "Confirm delete record" });
    expect(confirmDelete.className.split(/\s+/)).toContain("bg-danger");
    fireEvent.click(confirmDelete);
    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(
        "/api/v1/study-workspaces/ws-1/learning-records/rec-1",
        { method: "DELETE" },
      ),
    );
    await waitFor(() => expect(recordsSection.queryByText("New insight.")).toBeNull());
  });

  it("renders explain-back prompts before the retrieval quiz for new lessons", async () => {
    apiFetchMock.mockResolvedValueOnce([]);
    const lesson = {
      ...workspace().lessons[0],
      attemptCount: 1,
      latestAttempt: {
        id: "a1",
        correctCount: 1,
        totalCount: 2,
        createdAt: "2026-12-20T00:00:00Z",
        missedQuestionIds: ["q2"],
      },
      explainBack: [
        {
          id: "e1",
          prompt: "Explain why retries can create duplicates.",
          keyPoints: ["Retries can resend a message.", "Use idempotency keys."],
          modelAnswer: "A broker can retry a delivery, so one message can arrive twice.",
          citations: [{ kind: "resource", sourceId: "res-1", label: "Queue guide" }],
        },
      ],
    };
    render(
      <StudyWorkspace
        initial={workspace({ lessons: [lesson] })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );
    await waitFor(() =>
      expect(screen.queryByText("Loading past attempts…")).toBeNull(),
    );

    const explainBack = screen.getByRole("region", { name: "Explain it back" });
    const quizLabel = screen.getByText("Retrieval quiz");
    const historyToggle = screen.getByRole("button", { name: "Show attempt history (1)" });
    expect(within(explainBack).getByText("Prompt 1")).toBeTruthy();
    expect(within(explainBack).getByText("Explain why retries can create duplicates.")).toBeTruthy();
    expect(
      within(explainBack).getByRole("textbox", { name: "Your explanation for Lesson 1, prompt 1" }),
    ).toBeTruthy();
    const missionTie = screen.getByText("Ties delivery to reliable messaging.");
    expect(
      missionTie.compareDocumentPosition(explainBack) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(
      explainBack.compareDocumentPosition(quizLabel) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    const lessonCard = explainBack.closest("li") as HTMLElement;
    expect(lessonCard.className).toContain("p-2");
    expect(lessonCard.className).toContain("sm:p-5");
    const explanationWrapper = explainBack.parentElement as HTMLElement;
    expect(explanationWrapper.className).toContain("p-2");
    expect(explanationWrapper.className).toContain("sm:p-3.5");
    expect(
      quizLabel.compareDocumentPosition(historyToggle) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    const markComplete = within(lessonCard).getByRole("button", {
      name: "Mark lesson complete",
    });
    expect(
      historyToggle.compareDocumentPosition(markComplete) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/study-lessons/lesson-1/explain-back-attempts",
    );
  });

  it("keeps legacy lessons without explain-back prompts unchanged", () => {
    render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );

    expect(screen.queryByRole("region", { name: "Explain it back" })).toBeNull();
    expect(screen.queryByText("Prompt 1")).toBeNull();
    expect(screen.queryByRole("textbox", { name: "Your explanation for Lesson 1, prompt 1" })).toBeNull();
    expect(screen.getByText("Retrieval quiz")).toBeTruthy();
  });

  it("saves an explain-back answer as a learning record and reloads the workspace", async () => {
    const lesson = {
      ...workspace().lessons[0],
      explainBack: [
        {
          id: "e1",
          prompt: "Explain why retries can create duplicates.",
          keyPoints: ["Retries can resend a message.", "Use idempotency keys."],
          modelAnswer: "A broker can retry a delivery, so one message can arrive twice.",
          citations: [{ kind: "resource", sourceId: "res-1", label: "Queue guide" }],
        },
      ],
    };
    const base = workspace({ lessons: [lesson] });
    const savedRecord = {
      id: "rec-2",
      studyWorkspaceId: "ws-1",
      title: "Explain it back: Explain why retries can create duplicates.",
      bodyMarkdown: "My answer.",
      createdAt: "2026-12-19T01:00:00Z",
      updatedAt: "2026-12-19T01:00:00Z",
    };
    const reloaded = workspace({
      lessons: [lesson],
      learningRecords: [...base.learningRecords, savedRecord],
    });
    apiFetchMock
      .mockResolvedValueOnce([])
      .mockResolvedValueOnce(savedRecord)
      .mockResolvedValueOnce(reloaded);

    render(<StudyWorkspace initial={base} aiConsentState="current" budgetExhausted={false} />);
    await waitFor(() =>
      expect(screen.queryByText("Loading past attempts…")).toBeNull(),
    );
    fireEvent.change(screen.getByRole("textbox", { name: "Your explanation for Lesson 1, prompt 1" }), {
      target: { value: "  My answer.  " },
    });
    fireEvent.click(screen.getByRole("button", { name: "Save as learning record for Lesson 1, prompt 1" }));

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenNthCalledWith(
        2,
        "/api/v1/study-workspaces/ws-1/learning-records",
        {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({
            title: "Explain it back: Explain why retries can create duplicates.",
            bodyMarkdown: "My answer.",
          }),
        },
      ),
    );
    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenNthCalledWith(3, "/api/v1/study-workspaces/ws-1"),
    );
    expect(await screen.findByText("Saved as learning record.")).toBeTruthy();
    expect(screen.getByText("Show learning records (2)")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/study-lessons/lesson-1/explain-back-attempts",
    );
  });

  it("renders attempt history for a lesson with attempts and loads it only when opened", async () => {
    const lesson = workspace().lessons[0];
    const withAttempts = workspace({
      lessons: [
        {
          ...lesson,
          attemptCount: 2,
          latestAttempt: {
            id: "a2",
            correctCount: 1,
            totalCount: 2,
            createdAt: "2026-12-20T00:00:00Z",
            missedQuestionIds: ["q2"],
          },
        },
      ],
    });
    apiFetchMock.mockResolvedValueOnce([
      {
        id: "a2",
        studyLessonId: "lesson-1",
        correctCount: 1,
        totalCount: 2,
        results: [
          {
            questionId: "q1",
            selectedOptionIndex: 0,
            correctOptionIndex: 0,
            correct: true,
            explanation: "Retries can duplicate.",
          },
        ],
        missedQuestionIds: ["q2"],
        createdAt: "2026-12-20T00:00:00Z",
      },
    ]);
    render(
      <StudyWorkspace
        initial={withAttempts}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );

    expect(screen.getByText("Quiz attempts: 2 · Latest: 1/2")).toBeTruthy();
    const toggle = screen.getByRole("button", { name: "Show attempt history (2)" });
    expect(apiFetchMock).not.toHaveBeenCalled();

    fireEvent.click(toggle);
    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/study-lessons/lesson-1/quiz-attempts"),
    );
    expect(await screen.findByText(/Attempt 1: 1\/2/)).toBeTruthy();
  });

  it("opens only the first incomplete lesson and closes every lesson when all are complete", () => {
    const base = workspace().lessons[0];
    const firstCompleted = {
      ...base,
      id: "lesson-1",
      title: "First done",
      completedAt: "2026-12-20T00:00:00Z",
      lessonNumber: 1,
    };
    const secondIncomplete = {
      ...base,
      id: "lesson-2",
      title: "Second open",
      completedAt: null,
      lessonNumber: 2,
    };
    const thirdIncomplete = {
      ...base,
      id: "lesson-3",
      title: "Third closed",
      completedAt: null,
      lessonNumber: 3,
    };
    const { unmount } = render(
      <StudyWorkspace
        initial={workspace({ lessons: [thirdIncomplete, firstCompleted, secondIncomplete] })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );

    const detailsFor = (title: string) =>
      screen.getByRole("heading", { name: title }).closest("details") as HTMLDetailsElement;
    expect(detailsFor("Lesson 1: First done").open).toBe(false);
    expect(detailsFor("Lesson 2: Second open").open).toBe(true);
    expect(detailsFor("Lesson 3: Third closed").open).toBe(false);
    unmount();

    render(
      <StudyWorkspace
        initial={workspace({
          lessons: [
            { ...firstCompleted, id: "lesson-1" },
            { ...secondIncomplete, id: "lesson-2", completedAt: "2026-12-21T00:00:00Z" },
          ],
        })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );
    expect(
      (screen.getByRole("heading", { name: "Lesson 1: First done" }).closest("details") as HTMLDetailsElement)
        .open,
    ).toBe(false);
    expect(
      (
        screen
          .getByRole("heading", { name: "Lesson 2: Second open" })
          .closest("details") as HTMLDetailsElement
      ).open,
    ).toBe(false);
  });

  it("shows lesson title, completion and quiz status in the lesson disclosure header", () => {
    const lesson = workspace().lessons[0];
    render(
      <StudyWorkspace
        initial={workspace({
          lessons: [
            {
              ...lesson,
              attemptCount: 2,
              latestAttempt: {
                id: "a2",
                correctCount: 1,
                totalCount: 2,
                createdAt: "2026-12-21T00:00:00Z",
                missedQuestionIds: ["q2"],
              },
            },
          ],
        })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );

    const details = screen
      .getByRole("heading", { name: "Lesson 1: Delivery semantics" })
      .closest("details") as HTMLDetailsElement;
    const summary = details.querySelector("summary") as HTMLElement;
    expect(summary.textContent).toContain("Lesson 1: Delivery semantics");
    expect(summary.textContent).toContain("Not completed");
    expect(summary.textContent).toContain("Latest quiz: 1/2");
  });

  it("opens a closed lesson from the lesson outline before focusing it", () => {
    const base = workspace().lessons[0];
    render(
      <StudyWorkspace
        initial={workspace({
          lessons: [
            { ...base, id: "lesson-1", lessonNumber: 1, title: "First lesson" },
            { ...base, id: "lesson-2", lessonNumber: 2, title: "Second lesson" },
            { ...base, id: "lesson-3", lessonNumber: 3, title: "Third lesson" },
            { ...base, id: "lesson-4", lessonNumber: 4, title: "Fourth lesson" },
          ],
        })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );

    const secondDetails = screen
      .getByRole("heading", { name: "Lesson 2: Second lesson" })
      .closest("details") as HTMLDetailsElement;
    expect(secondDetails.open).toBe(false);
    const outline = screen.getByRole("navigation", { name: "Lesson outline" });
    const link = within(outline).getByRole("link", { name: "Lesson 2: Second lesson" });
    const clickEvent = createEvent.click(link);
    fireEvent(link, clickEvent);
    expect(clickEvent.defaultPrevented).toBe(false);

    expect(secondDetails.open).toBe(true);
    const target = document.getElementById("study-lesson-lesson-2");
    expect(document.activeElement).toBe(target);
    expect(HTMLElement.prototype.scrollIntoView).toHaveBeenCalledWith({ block: "start" });
  });

  it("opens the lesson targeted by a hash link before focusing it", () => {
    const base = workspace().lessons[0];
    window.history.replaceState(null, "", "/study/ws-1#study-lesson-lesson-2");
    render(
      <StudyWorkspace
        initial={workspace({
          lessons: [
            { ...base, id: "lesson-1", lessonNumber: 1, title: "First lesson" },
            { ...base, id: "lesson-2", lessonNumber: 2, title: "Second lesson" },
          ],
        })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );

    const secondDetails = screen
      .getByRole("heading", { name: "Lesson 2: Second lesson" })
      .closest("details") as HTMLDetailsElement;
    expect(secondDetails.open).toBe(true);
    expect(document.activeElement?.id).toBe("study-lesson-lesson-2");
    expect(HTMLElement.prototype.scrollIntoView).toHaveBeenCalledWith({ block: "start" });
  });

  it("opens a lesson when a lesson hash changes on the page", async () => {
    const base = workspace().lessons[0];
    render(
      <StudyWorkspace
        initial={workspace({
          lessons: [
            { ...base, id: "lesson-1", lessonNumber: 1, title: "First lesson" },
            { ...base, id: "lesson-2", lessonNumber: 2, title: "Second lesson" },
          ],
        })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );

    const secondDetails = screen
      .getByRole("heading", { name: "Lesson 2: Second lesson" })
      .closest("details") as HTMLDetailsElement;
    expect(secondDetails.open).toBe(false);

    window.history.replaceState(null, "", "/study/ws-1#study-lesson-lesson-2");
    window.dispatchEvent(new HashChangeEvent("hashchange"));

    await waitFor(() => expect(secondDetails.open).toBe(true));
    expect(document.activeElement?.id).toBe("study-lesson-lesson-2");
  });

  it("keeps lesson disclosures closed by default", () => {
    render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );

    const lesson = screen
      .getByRole("heading", { name: "Lesson 1: Delivery semantics" })
      .closest("li") as HTMLElement;
    const explainSummary = within(lesson)
      .getAllByText("Need another explanation?")
      .find((element) => element.tagName === "SUMMARY") as HTMLElement;
    const explainDetails = explainSummary.closest("details") as HTMLDetailsElement;
    expect(explainDetails.open).toBe(false);
    expect(explainSummary.querySelector(".lucide-chevron-right")).toBeTruthy();
    fireEvent.click(explainSummary);
    expect(explainDetails.open).toBe(true);
  });

  it("keeps unsaved explain-back text and quiz answers when a lesson closes and reopens", async () => {
    apiFetchMock.mockResolvedValueOnce([]);
    const lesson = {
      ...workspace().lessons[0],
      explainBack: [
        {
          id: "e1",
          prompt: "Explain why retries can create duplicates.",
          keyPoints: ["Retries can resend a message.", "Use idempotency keys."],
          modelAnswer: "A broker can retry a delivery, so one message can arrive twice.",
          citations: [],
        },
      ],
    };
    render(
      <StudyWorkspace
        initial={workspace({ lessons: [lesson] })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );
    await waitFor(() => expect(screen.queryByText("Loading past attempts.")).toBeNull());

    const details = screen
      .getByRole("heading", { name: "Lesson 1: Delivery semantics" })
      .closest("details") as HTMLDetailsElement;
    const summary = details.querySelector("summary") as HTMLElement;
    const textarea = screen.getByRole("textbox", {
      name: "Your explanation for Lesson 1, prompt 1",
    }) as HTMLTextAreaElement;
    fireEvent.change(textarea, { target: { value: "My unsaved explanation." } });
    fireEvent.click(screen.getByLabelText("Duplicates"));

    fireEvent.click(summary);
    expect(details.open).toBe(false);
    fireEvent.click(summary);
    expect(details.open).toBe(true);
    expect(
      (screen.getByRole("textbox", { name: "Your explanation for Lesson 1, prompt 1" }) as HTMLTextAreaElement)
        .value,
    ).toBe("My unsaved explanation.");
    expect((screen.getByLabelText("Duplicates") as HTMLInputElement).checked).toBe(true);
  });

  it("shows a lesson outline with completion, quiz summary and synchronous jump focus", () => {
    const base = workspace().lessons[0];
    render(
      <StudyWorkspace
        initial={workspace({
          lessons: [
            base,
            { ...base, id: "lesson-2", lessonNumber: 2, title: "Second lesson" },
            { ...base, id: "lesson-3", lessonNumber: 3, title: "Third lesson" },
            { ...base, id: "lesson-4", lessonNumber: 4, title: "Fourth lesson" },
          ],
        })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );

    const outline = screen.getByRole("navigation", { name: "Lesson outline" });
    expect(within(outline).getByText("Lesson outline")).toBeTruthy();
    const link = within(outline).getByRole("link", { name: "Lesson 1: Delivery semantics" });
    expect(link.tagName).toBe("A");
    expect(link.getAttribute("href")).toBe("#study-lesson-lesson-1");
    expect(link.className).toContain("min-h-11");
    expect(link.className).toContain("min-w-0");
    expect(link.className).toContain("break-words");
    expect(link.className).toContain("focus-visible:ring-2");
    expect(within(outline).getAllByText("Not completed")).toHaveLength(4);
    expect(within(outline).getAllByText("Quiz not attempted")).toHaveLength(4);

    const target = document.getElementById("study-lesson-lesson-1")!;
    expect(target.tagName).toBe("LI");
    expect(target.tabIndex).toBe(-1);
    expect(target.className).toContain("scroll-mt-16");
    expect(target.className).toContain("focus-visible:ring-2");
    fireEvent.click(link);
    expect(document.activeElement).toBe(target);
  });

  it("summarizes completion and quiz results in the lesson outline", () => {
    const lesson = workspace().lessons[0];
    const extraLessons = [
      { ...lesson, id: "lesson-2", lessonNumber: 2, title: "Second lesson" },
      { ...lesson, id: "lesson-3", lessonNumber: 3, title: "Third lesson" },
      { ...lesson, id: "lesson-4", lessonNumber: 4, title: "Fourth lesson" },
    ];
    render(
      <StudyWorkspace
        initial={workspace({
          lessons: [
            {
              ...lesson,
              completedAt: "2026-12-21T00:00:00Z",
              attemptCount: 2,
              latestAttempt: {
                id: "a2",
                correctCount: 1,
                totalCount: 2,
                createdAt: "2026-12-21T00:00:00Z",
                missedQuestionIds: ["q2"],
              },
            },
            ...extraLessons,
          ],
        })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );
    const outline = screen.getByRole("navigation", { name: "Lesson outline" });
    expect(within(outline).getAllByText("Completed")).toHaveLength(1);
    expect(within(outline).getAllByText("Not completed")).toHaveLength(3);
    expect(within(outline).getByText("Latest quiz: 1/2")).toBeTruthy();

    cleanup();
    render(
      <StudyWorkspace
        initial={workspace({
          lessons: [
            { ...lesson, attemptCount: 2, latestAttempt: null },
            ...extraLessons,
          ],
        })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );
    const attemptedOutline = screen.getByRole("navigation", { name: "Lesson outline" });
    expect(within(attemptedOutline).getAllByText("Not completed")).toHaveLength(4);
    expect(within(attemptedOutline).getByText("Quiz attempts: 2")).toBeTruthy();
  });

  it("omits the lesson outline when the workspace has no lessons", () => {
    render(
      <StudyWorkspace
        initial={workspace({ lessons: [] })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );
    expect(screen.queryByRole("navigation", { name: "Lesson outline" })).toBeNull();
  });

  it("shows the lesson outline only for four or more lessons", () => {
    const base = workspace().lessons[0];
    const lessons = [1, 2, 3].map((number) => ({
      ...base,
      id: `lesson-${number}`,
      lessonNumber: number,
      title: `Lesson number ${number}`,
    }));
    const { unmount } = render(
      <StudyWorkspace
        initial={workspace({ lessons })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );
    expect(screen.queryByRole("navigation", { name: "Lesson outline" })).toBeNull();
    unmount();

    render(
      <StudyWorkspace
        initial={workspace({
          lessons: [...lessons, { ...base, id: "lesson-4", lessonNumber: 4, title: "Lesson 4" }],
        })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );
    expect(screen.getByRole("navigation", { name: "Lesson outline" })).toBeTruthy();
  });

  it("places lessons before lesson generation controls and keeps next lesson outline until all complete", () => {
    const base = workspace().lessons[0];
    const { unmount } = render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );

    const lessonHeading = screen.getByRole("heading", { name: "Lesson 1: Delivery semantics" });
    const generateNext = screen.getByRole("button", { name: "Generate next lesson" });
    const styleSelect = screen.getByLabelText("Lesson style");
    expect(
      lessonHeading.compareDocumentPosition(generateNext) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(
      lessonHeading.compareDocumentPosition(styleSelect) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(generateNext.classList.contains("bg-primary")).toBe(false);
    expect(generateNext.classList.contains("border-border-control")).toBe(true);
    unmount();

    render(
      <StudyWorkspace
        initial={workspace({
          lessons: [{ ...base, completedAt: "2026-12-21T00:00:00Z" }],
        })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );
    const completeNext = screen.getByRole("button", { name: "Generate next lesson" });
    expect(completeNext.classList.contains("bg-primary")).toBe(true);
  });

  it("keeps generation controls first and primary when there is no lesson yet", () => {
    render(
      <StudyWorkspace
        initial={workspace({ lessons: [] })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );

    const generate = screen.getByRole("button", { name: "Generate lesson" });
    const resourceCount = workspace().resources.length;
    const empty = screen.getByText(
      resourceCount === 1
        ? "No lessons yet. Generate your first lesson from this resource."
        : `No lessons yet. Generate your first lesson from these ${resourceCount} resources.`,
    );
    expect(screen.queryByText(/Add a resource, then generate/)).toBeNull();
    expect(generate.compareDocumentPosition(empty) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(generate.classList.contains("bg-primary")).toBe(true);
    expect(screen.queryByRole("navigation", { name: "Lesson outline" })).toBeNull();
  });

  it("asks_for_a_resource_first_when_there_are_no_lessons_and_no_resources", () => {
    render(
      <StudyWorkspace
        initial={workspace({ lessons: [], resources: [] })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );

    expect(
      screen.getByText("No lessons yet. Add a resource, then generate your first lesson."),
    ).toBeTruthy();
  });

  it("updates the lesson outline after completing a lesson and reloading quiz attempts", async () => {
    const lesson = workspace().lessons[0];
    const extraLessons = [
      { ...lesson, id: "lesson-2", lessonNumber: 2, title: "Second lesson" },
      { ...lesson, id: "lesson-3", lessonNumber: 3, title: "Third lesson" },
      { ...lesson, id: "lesson-4", lessonNumber: 4, title: "Fourth lesson" },
    ];
    const completedLesson = { ...lesson, completedAt: "2026-12-21T00:00:00Z" };
    const attempt = {
      id: "attempt-1",
      studyLessonId: "lesson-1",
      correctCount: 1,
      totalCount: 2,
      results: [
        {
          questionId: "q1",
          selectedOptionIndex: 0,
          correctOptionIndex: 0,
          correct: true,
          explanation: "Good.",
        },
        {
          questionId: "q2",
          selectedOptionIndex: 1,
          correctOptionIndex: 0,
          correct: false,
          explanation: "Use idempotency keys.",
        },
      ],
      missedQuestionIds: ["q2"],
      createdAt: "2026-12-21T00:00:00Z",
    };
    const withAttempt = workspace({
      lessons: [
        {
          ...lesson,
          attemptCount: 1,
          latestAttempt: {
            id: "attempt-1",
            correctCount: 1,
            totalCount: 2,
            createdAt: "2026-12-21T00:00:00Z",
            missedQuestionIds: ["q2"],
          },
        },
        ...extraLessons,
      ],
    });
    apiFetchMock
      .mockResolvedValueOnce(completedLesson)
      .mockResolvedValueOnce(attempt)
      .mockResolvedValueOnce(withAttempt);
    render(
      <StudyWorkspace
        initial={workspace({ lessons: [lesson, ...extraLessons] })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );

    const lessonDetails = screen
      .getByRole("heading", { name: "Lesson 1: Delivery semantics" })
      .closest("details") as HTMLDetailsElement;
    const firstLesson = lessonDetails.closest("li") as HTMLElement;
    expect(lessonDetails.open).toBe(true);
    fireEvent.click(
      within(firstLesson).getByRole("button", { name: "Mark lesson complete" }),
    );
    await waitFor(() => {
      const outline = screen.getByRole("navigation", { name: "Lesson outline" });
      expect(within(outline).getAllByText("Completed")).toHaveLength(1);
    });
    expect(lessonDetails.open).toBe(true);

    fireEvent.click(within(firstLesson).getByLabelText("Duplicates"));
    fireEvent.click(within(firstLesson).getByLabelText("Timestamp"));
    fireEvent.click(within(firstLesson).getByRole("button", { name: "Finish quiz" }));
    await waitFor(() => {
      const outline = screen.getByRole("navigation", { name: "Lesson outline" });
      expect(within(outline).getByText("Latest quiz: 1/2")).toBeTruthy();
    });
  });

  it("renders lesson style and focus controls and disables them for every blocked reason", () => {
    render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );

    const styleSelect = screen.getByLabelText("Lesson style") as HTMLSelectElement;
    const focusInput = screen.getByLabelText(
      "Focus on a sub-topic (optional)",
    ) as HTMLInputElement;
    expect(Array.from(styleSelect.options).map((option) => option.textContent)).toEqual([
      "Standard",
      "Simpler explanation",
      "Deeper dive",
      "More examples",
      "Shorter lesson",
    ]);
    expect(Array.from(styleSelect.options).map((option) => option.value)).toEqual([
      "",
      "simpler",
      "deeper",
      "more-examples",
      "shorter",
    ]);
    expect(focusInput.getAttribute("maxlength")).toBe("200");
    expect(screen.getByText(/guides only this lesson/i)).toBeTruthy();
    expect(screen.getByText(/must be covered by your saved resources/i)).toBeTruthy();

    cleanup();
    render(
      <StudyWorkspace
        initial={workspace({ resources: [] })}
        aiConsentState="current"
        budgetExhausted={false}
      />,
    );
    expectControlsDisabled("Add at least one resource before generating a lesson.");

    cleanup();
    render(
      <StudyWorkspace initial={workspace()} aiConsentState="outdated" budgetExhausted={false} />,
    );
    expectControlsDisabled("AI consent is not current.");

    cleanup();
    render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted />,
    );
    expectControlsDisabled("Monthly AI budget is used up.");

    cleanup();
    render(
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
        <StudyWorkspace
          initial={workspace()}
          aiConsentState="current"
          budgetExhausted={false}
        />
      </AiAccessProvider>,
    );
    expect(screen.queryByLabelText("Lesson style")).toBeNull();
    expect(screen.queryByRole("button", { name: /^Generate/ })).toBeNull();
  });

  function expectControlsDisabled(reason: string) {
    for (const label of ["Lesson style", "Focus on a sub-topic (optional)"]) {
      const control = screen.getByLabelText(label) as HTMLInputElement | HTMLSelectElement;
      expect(control.disabled).toBe(true);
      expect(control.getAttribute("aria-describedby")).toBe("study-lesson-disabled-reason");
      expect(
        document.getElementById(control.getAttribute("aria-describedby") ?? "")?.textContent,
      ).toContain(reason);
    }
  }

  it("sends lesson style and trimmed focus when chosen and resets after success", async () => {
    let resolvePost: (value: unknown) => void = () => undefined;
    const postPromise = new Promise((resolve) => {
      resolvePost = resolve;
    });
    apiFetchMock.mockReturnValueOnce(postPromise).mockResolvedValueOnce(workspace());
    render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );

    const styleSelect = screen.getByLabelText("Lesson style") as HTMLSelectElement;
    const focusInput = screen.getByLabelText(
      "Focus on a sub-topic (optional)",
    ) as HTMLInputElement;
    fireEvent.change(styleSelect, { target: { value: "deeper" } });
    fireEvent.change(focusInput, { target: { value: "  retries  " } });
    fireEvent.click(screen.getByRole("button", { name: "Generate next lesson" }));

    expect(styleSelect.disabled).toBe(true);
    expect(focusInput.disabled).toBe(true);
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/study-workspaces/ws-1/lessons/generate", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ style: "deeper", focus: "retries" }),
    });

    resolvePost({});
    await waitFor(() => {
      expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/study-workspaces/ws-1");
      expect(styleSelect.value).toBe("");
      expect(focusInput.value).toBe("");
    });
  });

  it("keeps chosen lesson options and shows an alert when generation fails", async () => {
    apiFetchMock.mockRejectedValueOnce(
      new ApiError(502, "The AI provider is temporarily unavailable.", "AI_PROVIDER_TEMPORARILY_UNAVAILABLE"),
    );
    render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );

    const styleSelect = screen.getByLabelText("Lesson style") as HTMLSelectElement;
    const focusInput = screen.getByLabelText(
      "Focus on a sub-topic (optional)",
    ) as HTMLInputElement;
    fireEvent.change(styleSelect, { target: { value: "shorter" } });
    fireEvent.change(focusInput, { target: { value: "retries" } });
    fireEvent.click(screen.getByRole("button", { name: "Generate next lesson" }));

    expect((await screen.findByRole("alert")).textContent).toContain(
      "The AI provider is temporarily unavailable.",
    );
    expect(styleSelect.value).toBe("shorter");
    expect(focusInput.value).toBe("retries");
  });

  it("renames the workspace inline, restores focus and sends the new topic with later saves", async () => {
    apiFetchMock.mockResolvedValueOnce(workspace({ topic: "Reliable systems" }));
    render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );

    const trigger = screen.getByRole("button", { name: "Rename workspace" });
    fireEvent.click(trigger);
    const input = screen.getByLabelText("Workspace topic") as HTMLInputElement;
    expect(input.value).toBe("Distributed systems");
    expect(input.getAttribute("maxlength")).toBe("200");
    expect(document.activeElement).toBe(input);

    fireEvent.change(input, { target: { value: "   " } });
    fireEvent.click(screen.getByRole("button", { name: "Save topic" }));
    expect(screen.getByRole("alert").textContent).toBe("Enter a topic.");
    expect(apiFetchMock).not.toHaveBeenCalled();

    fireEvent.change(input, { target: { value: "  Reliable systems  " } });
    fireEvent.click(screen.getByRole("button", { name: "Save topic" }));
    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/study-workspaces/ws-1", {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          topic: "Reliable systems",
          missionMarkdown: "Lead reliable services.",
          notesMarkdown: "Review queues.",
        }),
      }),
    );
    await waitFor(() => expect(screen.queryByLabelText("Workspace topic")).toBeNull());
    expect(refreshMock).toHaveBeenCalledTimes(1);
    await waitFor(() =>
      expect(document.activeElement).toBe(screen.getByRole("button", { name: "Rename workspace" })),
    );

    fireEvent.click(screen.getByRole("button", { name: "Rename workspace" }));
    expect((screen.getByLabelText("Workspace topic") as HTMLInputElement).value).toBe(
      "Reliable systems",
    );
    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));
    await waitFor(() => expect(screen.queryByLabelText("Workspace topic")).toBeNull());
    await waitFor(() =>
      expect(document.activeElement).toBe(screen.getByRole("button", { name: "Rename workspace" })),
    );

    fireEvent.click(screen.getByRole("button", { name: "Rename workspace" }));
    fireEvent.keyDown(screen.getByLabelText("Workspace topic"), { key: "Escape" });
    expect(screen.queryByLabelText("Workspace topic")).toBeNull();
    await waitFor(() =>
      expect(document.activeElement).toBe(screen.getByRole("button", { name: "Rename workspace" })),
    );

    apiFetchMock.mockResolvedValueOnce(
      workspace({ topic: "Reliable systems", missionMarkdown: "New mission markdown." }),
    );
    const mission = within(screen.getByRole("region", { name: "Mission" }));
    fireEvent.click(mission.getByRole("button", { name: "Edit mission" }));
    fireEvent.change(mission.getByLabelText("Mission"), {
      target: { value: "New mission markdown." },
    });
    fireEvent.click(mission.getByRole("button", { name: "Save" }));
    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/study-workspaces/ws-1", {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          topic: "Reliable systems",
          missionMarkdown: "New mission markdown.",
          notesMarkdown: "Review queues.",
        }),
      }),
    );
  });

  it("keeps the rename form open with an alert when saving fails", async () => {
    apiFetchMock.mockRejectedValueOnce(new Error("network down"));
    render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Rename workspace" }));
    const input = screen.getByLabelText("Workspace topic") as HTMLInputElement;
    fireEvent.change(input, { target: { value: "Reliable systems" } });
    fireEvent.click(screen.getByRole("button", { name: "Save topic" }));

    const alert = await screen.findByRole("alert");
    expect(alert.textContent).toBe("Couldn't rename the workspace. Try again.");
    expect(screen.getByLabelText("Workspace topic")).toBe(input);
    expect(input.value).toBe("Reliable systems");
    expect(refreshMock).not.toHaveBeenCalled();
  });

  it("opens the shared delete dialog, cancels with focus restore and deletes to the study list", async () => {
    apiFetchMock.mockResolvedValueOnce(undefined);
    render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );

    const trigger = screen.getByRole("button", { name: "Delete this workspace" });
    expect(trigger.className).toContain("border-danger/40");
    expect(trigger.className.split(/\s+/)).toContain("bg-surface");
    expect(trigger.className.split(/\s+/)).not.toContain("bg-danger");

    trigger.focus();
    fireEvent.click(trigger);
    let dialog = screen.getByRole("dialog");
    expect(within(dialog).getByText('Delete "Distributed systems"?')).toBeTruthy();
    expect(
      within(dialog).getByText(
        "This deletes the workspace and its resources, lessons, references, learning records and quiz attempts. This cannot be undone.",
      ),
    ).toBeTruthy();
    fireEvent.click(within(dialog).getByRole("button", { name: "Cancel" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    await waitFor(() => expect(document.activeElement).toBe(trigger));

    fireEvent.click(trigger);
    dialog = screen.getByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "Delete workspace" }));
    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/study-workspaces/ws-1", {
        method: "DELETE",
      }),
    );
    await waitFor(() => expect(pushMock).toHaveBeenCalledWith("/study"));
    expect(refreshMock).not.toHaveBeenCalled();
  });

  it("places grounded explainers after lesson and reference Markdown without calling AI on render", async () => {
    const { container } = render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );
    fireEvent.click(screen.getByText("Show reference documents (1)"));

    const lessonLi = screen
      .getByRole("heading", { name: "Lesson 1: Delivery semantics" })
      .closest("li") as HTMLElement;
    const lessonExplainer = lessonLi.querySelector(
      'section[aria-label="Explain this"]',
    ) as HTMLElement;
    expect(lessonExplainer).not.toBeNull();
    expect(lessonLi.textContent).toContain(
      "Uses your Gemini API key and monthly AI budget. The selected content and your chosen explanation type are sent to Gemini only when you choose one. Explanations are not saved.",
    );
    const body = within(lessonLi).getByText("idempotency keys");
    const footer = within(lessonLi).getByText(/Source:/);
    expect(body.compareDocumentPosition(lessonExplainer) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(lessonExplainer.compareDocumentPosition(footer) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();

    const referenceLi = container.querySelector("#study-reference-ref-1") as HTMLElement;
    const referenceExplainer = referenceLi.querySelector(
      'section[aria-label="Explain this"]',
    ) as HTMLElement;
    expect(referenceExplainer).not.toBeNull();
    const referenceBody = within(referenceLi).getByText("Reference notes.");
    const citationContainer = within(referenceLi).getByText("Sources").closest("div") as HTMLElement;
    expect(referenceBody.compareDocumentPosition(referenceExplainer) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(referenceExplainer.compareDocumentPosition(citationContainer) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(container.querySelectorAll('section[aria-label="Explain this"]')).toHaveLength(2);
    expect(apiFetchMock).not.toHaveBeenCalled();

    apiFetchMock.mockResolvedValueOnce({
      mode: "simpler",
      explanation: "Lesson explanation.",
      citations: [
        { kind: "lesson", sourceId: "lesson:lesson-1", label: "Lesson 1: Delivery semantics" },
      ],
    });
    fireEvent.click(
      screen.getByRole("button", {
        name: "Explain this simply for Lesson 1: Delivery semantics",
      }),
    );
    expect(await screen.findByText("Lesson explanation.")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/explainer/study-lessons/lesson-1", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ mode: "simpler" }),
    });
    expect(
      within(
        screen.getByRole("list", { name: "Citations for Lesson 1: Delivery semantics" }),
      ).getByText("Lesson 1: Delivery semantics"),
    ).toBeTruthy();

    apiFetchMock.mockResolvedValueOnce({
      mode: "why",
      explanation: "Reference explanation.",
      citations: [
        { kind: "reference", sourceId: "reference:ref-1", label: "Reference: Queue reference" },
      ],
    });
    fireEvent.click(
      screen.getByRole("button", {
        name: "Why does this matter? for Reference: Queue reference",
      }),
    );
    expect(await screen.findByText("Reference explanation.")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/explainer/study-reference-docs/ref-1", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ mode: "why" }),
    });
  });

  it("sends the selected lesson section index and clears results when the section changes", async () => {
    const view = workspace({
      lessons: [
        {
          ...workspace().lessons[0],
          bodyMarkdown: "## First\nOne.\n\n## Second\nTwo.",
        },
      ],
    });
    render(<StudyWorkspace initial={view} aiConsentState="current" budgetExhausted={false} />);

    const select = screen.getByLabelText("Lesson section") as HTMLSelectElement;
    expect(Array.from(select.options).map((option) => option.textContent)).toEqual([
      "Whole lesson",
      "First",
      "Second",
    ]);
    expect(apiFetchMock).not.toHaveBeenCalled();
    fireEvent.change(select, { target: { value: "1" } });
    expect(apiFetchMock).not.toHaveBeenCalled();

    apiFetchMock.mockResolvedValueOnce({
      mode: "simpler",
      explanation: "Section explanation.",
      citations: [
        { kind: "lesson", sourceId: "lesson:lesson-1", label: "Lesson 1: Delivery semantics" },
      ],
    });
    fireEvent.click(
      screen.getByRole("button", {
        name: "Explain this simply for Lesson 1: Delivery semantics",
      }),
    );
    expect(await screen.findByText("Section explanation.")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/explainer/study-lessons/lesson-1", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ mode: "simpler", sectionIndex: 1 }),
    });

    fireEvent.change(select, { target: { value: "" } });
    expect(screen.queryByText("Section explanation.")).toBeNull();
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
  });

  it("shows the limited-mode explainer notice and keeps content readable without AI calls", () => {
    const { container } = render(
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
        <StudyWorkspace
          initial={workspace()}
          aiConsentState="current"
          budgetExhausted={false}
        />
      </AiAccessProvider>,
    );

    const studyNotice = container.querySelector('[data-feature="study"]') as HTMLElement;
    expect(studyNotice).toBeTruthy();
    expect(studyNotice.textContent).toContain("AI features need your own Gemini API key.");
    expect(studyNotice.textContent).not.toContain("You're in limited mode");
    expect(
      within(studyNotice).getByRole("link", { name: "Add Gemini API key" }).getAttribute("href"),
    ).toBe("/settings#gemini-key");

    const notices = container.querySelectorAll('[data-feature="explainer"]');
    expect(notices).toHaveLength(2);
    for (const notice of notices) {
      expect(notice.textContent).toContain("AI features need your own Gemini API key");
      expect(
        within(notice as HTMLElement).getByRole("link", { name: "Add Gemini API key" }).getAttribute("href"),
      ).toBe("/settings#gemini-key");
    }

    for (const name of [
      "Explain this simply for Lesson 1: Delivery semantics",
      "Explain this simply for Reference: Queue reference",
    ]) {
      const button = screen.getByRole("button", { name }) as HTMLButtonElement;
      expect(button.disabled).toBe(true);
      fireEvent.click(button);
    }

    expect(apiFetchMock).not.toHaveBeenCalled();
    expect(screen.getByText("idempotency keys")).toBeTruthy();
    expect(container.textContent).toContain("Reference notes.");
  });

  it("keeps the delete dialog open with an alert when deletion fails", async () => {
    apiFetchMock.mockRejectedValueOnce(
      new ApiError(409, "This workspace cannot be deleted right now.", "STUDY_WORKSPACE_BUSY"),
    );
    render(
      <StudyWorkspace initial={workspace()} aiConsentState="current" budgetExhausted={false} />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Delete this workspace" }));
    const dialog = screen.getByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "Delete workspace" }));

    expect((await within(dialog).findByRole("alert")).textContent).toContain(
      "This workspace cannot be deleted right now.",
    );
    expect(screen.getByRole("dialog")).toBeTruthy();
    expect(pushMock).not.toHaveBeenCalled();
    expect(refreshMock).not.toHaveBeenCalled();
  });
});
