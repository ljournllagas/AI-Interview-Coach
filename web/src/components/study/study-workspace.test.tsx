// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AiAccessProvider } from "@/components/ai/ai-access-provider";
import { apiFetch } from "@/lib/api/client";
import type { StudyWorkspaceView } from "@/lib/study/types";

import { StudyWorkspace } from "./study-workspace";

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
});

afterEach(cleanup);

describe("StudyWorkspace", () => {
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
    expect(screen.getByText("Primary source: Queue guide")).toBeTruthy();
    expect(screen.getAllByText("Queue guide").length).toBeGreaterThanOrEqual(2);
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
    expect(screen.getAllByText("Needs a Gemini key.")).toHaveLength(2);
    expect(
      screen.getByRole("link", { name: "Open Interview Drills" }).getAttribute("href"),
    ).toBe("/drills?profile=dotnet-backend-engineer");
    const keyCta = screen.getByRole("link", { name: "Add Gemini API key" });
    expect(keyCta.className).toContain("bg-surface");
    expect(keyCta.className.split(/\s+/)).not.toContain("bg-primary");
    const generateLesson = screen.getByRole("button", {
      name: "Generate lesson",
    }) as HTMLButtonElement;
    expect(generateLesson.disabled).toBe(true);
    const lessonReason = document.getElementById(
      generateLesson.getAttribute("aria-describedby") ?? "",
    );
    expect(lessonReason?.textContent).toBe("Needs a Gemini key.");
    const generateReference = screen.getByRole("button", {
      name: "Generate reference",
    }) as HTMLButtonElement;
    expect(generateReference.disabled).toBe(true);
    const referenceReason = document.getElementById(
      generateReference.getAttribute("aria-describedby") ?? "",
    );
    expect(referenceReason?.textContent).toBe("Needs a Gemini key.");
    expect(screen.getByRole("status").textContent).toContain("key-free Study tools");
    expect(screen.getByRole("status").textContent).not.toContain("everything else");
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
});
