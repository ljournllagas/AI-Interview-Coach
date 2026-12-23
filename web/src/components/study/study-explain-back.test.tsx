// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { formatManilaDate } from "@/lib/dates";
import type {
  StudyCitation,
  StudyExplainBackAttemptView,
  StudyExplainBackPromptView,
} from "@/lib/study/types";

import { StudyExplainBack } from "./study-explain-back";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

function prompt(
  overrides: Partial<StudyExplainBackPromptView> = {},
): StudyExplainBackPromptView {
  return {
    id: "e1",
    prompt: "Explain why retries can create duplicates.",
    keyPoints: ["Retries can send a message again.", "Use idempotency keys."],
    modelAnswer: "A broker can retry a delivery, so one message can arrive twice.",
    citations: [{ kind: "resource", sourceId: "res-1", label: "Queue guide" }],
    ...overrides,
  };
}

function attemptView(
  overrides: Partial<StudyExplainBackAttemptView> = {},
): StudyExplainBackAttemptView {
  return {
    id: "attempt-1",
    promptId: "e1",
    explanation: "It retries safely.",
    checkedKeyPointIndexes: [0],
    checkedCount: 1,
    keyPointCount: 2,
    createdAt: "2026-12-20T09:00:00Z",
    ...overrides,
  };
}

function deferred<T>() {
  let resolve!: (value: T) => void;
  let reject!: (reason?: unknown) => void;
  const promise = new Promise<T>((res, rej) => {
    resolve = res;
    reject = rej;
  });
  return { promise, resolve, reject };
}

function hasLoneSurrogate(value: string): boolean {
  for (let index = 0; index < value.length; index += 1) {
    const code = value.charCodeAt(index);
    if (code >= 0xd800 && code <= 0xdbff) {
      const next = value.charCodeAt(index + 1);
      if (!(next >= 0xdc00 && next <= 0xdfff)) return true;
      index += 1;
    } else if (code >= 0xdc00 && code <= 0xdfff) {
      return true;
    }
  }
  return false;
}

async function settleHistory() {
  await waitFor(() => {
    expect(screen.queryByText("Loading past attempts…")).toBeNull();
  });
}

beforeEach(() => {
  apiFetchMock.mockReset();
});

afterEach(cleanup);

describe("StudyExplainBack", () => {
  it("renders nothing for null, empty or malformed prompts", () => {
    const cases: Array<StudyExplainBackPromptView[] | null | undefined> = [
      undefined,
      null,
      [],
      [{ ...prompt(), keyPoints: ["Only one point"] }],
      [{ ...prompt(), id: "  " }],
      [{ ...prompt(), prompt: " " }],
      [{ ...prompt(), modelAnswer: "" }],
      [{ ...prompt(), keyPoints: null as unknown as string[] }],
      ["bad" as unknown as StudyExplainBackPromptView],
    ];

    for (const prompts of cases) {
      const { container, unmount } = render(
        <StudyExplainBack
          lessonId="lesson-1"
          lessonNumber={1}
          workspaceId="ws-1"
          prompts={prompts}
        />,
      );
      expect(container.innerHTML).toBe("");
      unmount();
    }
    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it("filters invalid entries before capping at two valid prompts", async () => {
    apiFetchMock.mockResolvedValueOnce([]);
    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[
          prompt({ id: "bad", prompt: "Invalid prompt", keyPoints: ["Only one"] }),
          prompt({ id: "e1", prompt: "First valid prompt" }),
          prompt({ id: "e2", prompt: "Second valid prompt" }),
          prompt({ id: "e3", prompt: "Third valid prompt" }),
        ]}
      />,
    );
    await settleHistory();

    expect(screen.getByText("Prompt 1")).toBeTruthy();
    expect(screen.getByText("First valid prompt")).toBeTruthy();
    expect(screen.getByText("Prompt 2")).toBeTruthy();
    expect(screen.getByText("Second valid prompt")).toBeTruthy();
    expect(screen.queryByText("Prompt 3")).toBeNull();
    expect(screen.queryByText("Third valid prompt")).toBeNull();
    expect(screen.queryByText("Invalid prompt")).toBeNull();
    expect(screen.getAllByRole("textbox")).toHaveLength(2);
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
  });

  it("sanitizes malformed nested key points and citations without throwing", async () => {
    apiFetchMock.mockResolvedValueOnce([]);
    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[
          prompt({
            keyPoints: [null, " A ", "B", ""] as unknown as string[],
            citations: [
              null,
              { kind: "resource", sourceId: " s ", label: " L " },
              { kind: "", sourceId: "s", label: "L" },
            ] as unknown as StudyCitation[],
          }),
        ]}
      />,
    );
    await settleHistory();

    fireEvent.click(screen.getByRole("button", { name: "Reveal key points for Lesson 1, prompt 1" }));

    const keyPointsRegion = screen.getByRole("region", { name: "Key points for Lesson 1, prompt 1" });
    expect(within(keyPointsRegion).getAllByRole("checkbox")).toHaveLength(2);
    expect(within(keyPointsRegion).getByLabelText("A")).toBeTruthy();
    expect(within(keyPointsRegion).getByLabelText("B")).toBeTruthy();
    const citations = screen.getByRole("list", { name: "Citations for Lesson 1, prompt 1" });
    expect(within(citations).getAllByRole("listitem")).toHaveLength(1);
    expect(within(citations).getByText("L")).toBeTruthy();
  });

  it("defaults non-array citations to an empty list without hiding the prompt", async () => {
    apiFetchMock.mockResolvedValueOnce([]);
    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[
          prompt({
            citations: "nope" as unknown as StudyCitation[],
          }),
        ]}
      />,
    );
    await settleHistory();

    expect(screen.getByText("Prompt 1")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points for Lesson 1, prompt 1" }));
    expect(screen.queryByText("Citations")).toBeNull();
    expect(screen.queryByRole("list", { name: "Citations for Lesson 1, prompt 1" })).toBeNull();
  });

  it("renders labels, hides reveal content until clicked and hides it again", async () => {
    apiFetchMock.mockResolvedValueOnce([]);
    const item = prompt();
    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[item]}
      />,
    );
    await settleHistory();

    const region = screen.getByRole("region", { name: "Explain it back" });
    expect(within(region).getByText("Explain it back")).toBeTruthy();
    expect(
      within(region).getByText(
        "Write 2 to 3 sentences from memory, then reveal the key points and compare your answer.",
      ),
    ).toBeTruthy();
    expect(within(region).getByText("Prompt 1")).toBeTruthy();
    const promptBox = within(region).getByText("Prompt 1").parentElement as HTMLElement;
    for (const token of [
      "rounded-none",
      "border-0",
      "bg-transparent",
      "p-0",
      "sm:rounded-tile",
      "sm:border",
      "sm:bg-background/50",
      "sm:p-3",
    ]) {
      expect(promptBox.className).toContain(token);
    }
    expect(within(region).getByText(item.prompt)).toBeTruthy();
    expect(within(region).getByText("Your explanation")).toBeTruthy();
    const textarea = within(region).getByRole("textbox", {
      name: "Your explanation for Lesson 1, prompt 1",
    });
    expect((textarea as HTMLTextAreaElement).maxLength).toBe(2000);
    expect(textarea.getAttribute("rows")).toBe("3");
    expect(textarea.className).toContain("field-textarea");

    const reveal = within(region).getByRole("button", {
      name: "Reveal key points for Lesson 1, prompt 1",
    });
    expect(reveal.getAttribute("aria-expanded")).toBe("false");
    expect(screen.queryByText("Key points")).toBeNull();
    expect(screen.queryByText("Reference answer")).toBeNull();
    expect(screen.queryByText(item.modelAnswer)).toBeNull();
    expect(screen.queryByText("Queue guide")).toBeNull();

    fireEvent.click(reveal);

    const hide = within(region).getByRole("button", { name: "Hide key points for Lesson 1, prompt 1" });
    expect(hide.getAttribute("aria-expanded")).toBe("true");
    expect(hide.getAttribute("aria-controls")).toBeTruthy();
    expect(document.getElementById(hide.getAttribute("aria-controls")!)).toBeTruthy();
    expect(screen.getByText("Key points")).toBeTruthy();
    expect(screen.getByText("Reference answer")).toBeTruthy();
    expect(screen.getByText(item.modelAnswer)).toBeTruthy();
    expect(screen.getByText("Citations")).toBeTruthy();
    const citations = screen.getByRole("list", { name: "Citations for Lesson 1, prompt 1" });
    expect(within(citations).getByText("Queue guide")).toBeTruthy();
    const checkboxes = screen.getAllByRole("checkbox");
    expect(checkboxes).toHaveLength(2);
    expect(screen.getByLabelText(item.keyPoints[0])).toBeTruthy();
    expect(screen.getByLabelText(item.keyPoints[1])).toBeTruthy();
    for (const checkbox of checkboxes) {
      const label = checkbox.closest("label");
      expect(label?.className).toContain("min-h-11");
      expect(label?.className).toContain("min-w-11");
      expect(checkbox.className).toContain("focus-visible:");
    }

    fireEvent.click(hide);

    expect(screen.queryByText("Key points")).toBeNull();
    expect(screen.queryByText("Reference answer")).toBeNull();
    expect(screen.queryByText(item.modelAnswer)).toBeNull();
    expect(screen.queryByText("Queue guide")).toBeNull();
    expect(
      screen.getByRole("button", { name: "Reveal key points for Lesson 1, prompt 1" }).getAttribute(
        "aria-expanded",
      ),
    ).toBe("false");
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/study-lessons/lesson-1/explain-back-attempts",
    );
  });

  it("tracks key-point checks independently per prompt", async () => {
    apiFetchMock.mockResolvedValueOnce([]);
    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[
          prompt({
            id: "e1",
            prompt: "First prompt",
            keyPoints: ["First A", "First B", "First C"],
          }),
          prompt({
            id: "e2",
            prompt: "Second prompt",
            keyPoints: ["Second A", "Second B", "Second C"],
          }),
        ]}
      />,
    );
    await settleHistory();

    fireEvent.click(screen.getByRole("button", { name: "Reveal key points for Lesson 1, prompt 1" }));
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points for Lesson 1, prompt 2" }));

    const firstRegion = screen.getByRole("region", { name: "Key points for Lesson 1, prompt 1" });
    const secondRegion = screen.getByRole("region", { name: "Key points for Lesson 1, prompt 2" });
    expect(within(firstRegion).getByText("0 of 3 key points checked")).toBeTruthy();
    expect(within(secondRegion).getByText("0 of 3 key points checked")).toBeTruthy();

    fireEvent.click(within(firstRegion).getByLabelText("First B"));
    expect(within(firstRegion).getByText("1 of 3 key points checked")).toBeTruthy();
    expect((within(firstRegion).getByLabelText("First B") as HTMLInputElement).checked).toBe(true);
    expect(within(firstRegion).getByLabelText("First A")).toHaveProperty("checked", false);
    expect(within(secondRegion).getByText("0 of 3 key points checked")).toBeTruthy();

    fireEvent.click(within(secondRegion).getByLabelText("Second A"));
    fireEvent.click(within(secondRegion).getByLabelText("Second C"));
    expect(within(secondRegion).getByText("2 of 3 key points checked")).toBeTruthy();
    expect(within(firstRegion).getByText("1 of 3 key points checked")).toBeTruthy();

    fireEvent.click(within(firstRegion).getByLabelText("First B"));
    expect(within(firstRegion).getByText("0 of 3 key points checked")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
  });

  it("saves the trimmed answer as a learning record and resets saved state on edit", async () => {
    const onSaved = vi.fn();
    const pending = deferred<unknown>();
    apiFetchMock.mockResolvedValueOnce([]).mockReturnValueOnce(pending.promise as never);
    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[prompt()]}
        onSaved={onSaved}
      />,
    );
    await settleHistory();

    const save = screen.getByRole("button", {
      name: "Save as learning record for Lesson 1, prompt 1",
    }) as HTMLButtonElement;
    expect(save.disabled).toBe(true);
    const textarea = screen.getByRole("textbox", { name: "Your explanation for Lesson 1, prompt 1" });
    fireEvent.change(textarea, { target: { value: "   " } });
    expect(save.disabled).toBe(true);

    fireEvent.change(textarea, { target: { value: "  My answer.  " } });
    expect(save.disabled).toBe(false);
    expect(save.textContent).toBe("Save as learning record");

    fireEvent.click(save);

    expect(apiFetchMock).toHaveBeenCalledTimes(2);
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
    );
    expect(save.disabled).toBe(true);
    expect(save.textContent).toBe("Saving…");

    pending.resolve({ id: "record-1" });
    await waitFor(() => expect(save.textContent).toBe("Saved as learning record"));
    expect(save.disabled).toBe(true);
    expect(screen.getByRole("status").textContent).toBe("Saved as learning record.");
    expect(onSaved).toHaveBeenCalledTimes(1);

    fireEvent.change(textarea, { target: { value: "Different answer." } });
    expect(screen.queryByRole("status")).toBeNull();
    expect(save.textContent).toBe("Save as learning record");
    expect(save.disabled).toBe(false);
    expect(onSaved).toHaveBeenCalledTimes(1);
  });

  it("clips long titles to at most 200 UTF-16 code units without lone surrogates", async () => {
    apiFetchMock.mockResolvedValueOnce([]).mockResolvedValueOnce({ id: "record-1" });
    const longPrompt = `${"a".repeat(181)}\u{1F600}tail`;
    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[prompt({ prompt: longPrompt })]}
      />,
    );
    await settleHistory();

    fireEvent.change(screen.getByRole("textbox", { name: "Your explanation for Lesson 1, prompt 1" }), {
      target: { value: "Answer" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Save as learning record for Lesson 1, prompt 1" }));

    await waitFor(() => expect(apiFetchMock).toHaveBeenCalledTimes(2));
    const [, init] = apiFetchMock.mock.calls[1];
    const body = JSON.parse(String(init?.body)) as { title: string; bodyMarkdown: string };
    expect(body.title.length).toBeLessThanOrEqual(200);
    expect(body.title.endsWith("…")).toBe(true);
    expect(hasLoneSurrogate(body.title)).toBe(false);
    expect(body.title).toBe(`Explain it back: ${"a".repeat(181)}…`);
    expect(body.bodyMarkdown).toBe("Answer");
  });

  it("shows an error, keeps the answer and does not call onSaved when saving fails", async () => {
    const onSaved = vi.fn();
    apiFetchMock.mockResolvedValueOnce([]).mockRejectedValueOnce(new Error("network down"));
    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[prompt()]}
        onSaved={onSaved}
      />,
    );
    await settleHistory();

    const textarea = screen.getByRole("textbox", { name: "Your explanation for Lesson 1, prompt 1" });
    fireEvent.change(textarea, { target: { value: "Keep this answer." } });
    const save = screen.getByRole("button", {
      name: "Save as learning record for Lesson 1, prompt 1",
    }) as HTMLButtonElement;
    fireEvent.click(save);

    await waitFor(() =>
      expect(screen.getByRole("alert").textContent).toBe(
        "Couldn't save the learning record. Try again.",
      ),
    );
    expect((textarea as HTMLTextAreaElement).value).toBe("Keep this answer.");
    expect(onSaved).not.toHaveBeenCalled();
    expect(screen.queryByRole("status")).toBeNull();
    expect(save.disabled).toBe(false);
    expect(save.textContent).toBe("Save as learning record");
  });

  it("ignores responses that arrive after unmount", async () => {
    const onSaved = vi.fn();
    const pending = deferred<unknown>();
    apiFetchMock.mockResolvedValueOnce([]).mockReturnValueOnce(pending.promise as never);
    const { unmount } = render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[prompt()]}
        onSaved={onSaved}
      />,
    );
    await settleHistory();

    fireEvent.change(screen.getByRole("textbox", { name: "Your explanation for Lesson 1, prompt 1" }), {
      target: { value: "Answer" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Save as learning record for Lesson 1, prompt 1" }));
    unmount();

    pending.resolve({ id: "record-1" });
    await Promise.resolve();
    await Promise.resolve();
    expect(onSaved).not.toHaveBeenCalled();
  });

  it("keeps save state independent across prompts and only calls learning records", async () => {
    const onSaved = vi.fn();
    const firstSave = deferred<unknown>();
    const secondSave = deferred<unknown>();
    apiFetchMock
      .mockResolvedValueOnce([])
      .mockReturnValueOnce(firstSave.promise as never)
      .mockReturnValueOnce(secondSave.promise as never);
    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws 1"
        prompts={[
          prompt({ id: "e1", prompt: "First prompt" }),
          prompt({ id: "e2", prompt: "Second prompt" }),
        ]}
        onSaved={onSaved}
      />,
    );
    await settleHistory();

    const firstTextarea = screen.getByRole("textbox", { name: "Your explanation for Lesson 1, prompt 1" });
    const secondTextarea = screen.getByRole("textbox", { name: "Your explanation for Lesson 1, prompt 2" });
    const firstSaveButton = screen.getByRole("button", {
      name: "Save as learning record for Lesson 1, prompt 1",
    }) as HTMLButtonElement;
    const secondSaveButton = screen.getByRole("button", {
      name: "Save as learning record for Lesson 1, prompt 2",
    }) as HTMLButtonElement;

    fireEvent.change(firstTextarea, { target: { value: "First answer" } });
    fireEvent.click(firstSaveButton);
    expect(firstSaveButton.textContent).toBe("Saving…");
    expect(secondSaveButton.disabled).toBe(true);
    expect(secondSaveButton.textContent).toBe("Save as learning record");

    firstSave.resolve({ id: "record-1" });
    await waitFor(() => expect(firstSaveButton.textContent).toBe("Saved as learning record"));
    expect(screen.getAllByRole("status")).toHaveLength(1);
    expect(onSaved).toHaveBeenCalledTimes(1);

    fireEvent.change(secondTextarea, { target: { value: "Second answer" } });
    fireEvent.click(secondSaveButton);
    expect(secondSaveButton.textContent).toBe("Saving…");
    expect(firstSaveButton.textContent).toBe("Saved as learning record");
    secondSave.resolve({ id: "record-2" });
    await waitFor(() => expect(secondSaveButton.textContent).toBe("Saved as learning record"));
    expect(screen.getAllByRole("status")).toHaveLength(2);
    expect(onSaved).toHaveBeenCalledTimes(2);

    expect(apiFetchMock).toHaveBeenCalledTimes(3);
    const postCalls = apiFetchMock.mock.calls.filter(([, init]) => init?.method === "POST");
    expect(postCalls).toHaveLength(2);
    expect(postCalls[0][0]).toBe(
      "/api/v1/study-workspaces/ws%201/learning-records",
    );
    expect(postCalls[1][0]).toBe(
      "/api/v1/study-workspaces/ws%201/learning-records",
    );
    expect(
      postCalls.every(([url]) =>
        /^\/api\/v1\/study-workspaces\/[^/]+\/learning-records$/.test(String(url)),
      ),
    ).toBe(true);
    expect(postCalls.some(([url]) => /quiz-|attempts|review/.test(String(url)))).toBe(
      false,
    );
  });

  it("includes the lesson number in accessible names so prompts stay unique across lessons", async () => {
    apiFetchMock.mockResolvedValue([]);
    render(
      <>
        <StudyExplainBack
          lessonId="lesson-1"
          lessonNumber={1}
          workspaceId="ws-1"
          prompts={[prompt()]}
        />
        <StudyExplainBack
          lessonId="lesson-1"
          lessonNumber={2}
          workspaceId="ws-1"
          prompts={[prompt({ id: "e2" })]}
        />
      </>,
    );
    await waitFor(() => expect(apiFetchMock).toHaveBeenCalledTimes(2));
    await waitFor(() => {
      expect(screen.queryAllByText("Loading past attempts…")).toHaveLength(0);
    });

    expect(
      screen.getByRole("textbox", { name: "Your explanation for Lesson 1, prompt 1" }),
    ).toBeTruthy();
    expect(
      screen.getByRole("textbox", { name: "Your explanation for Lesson 2, prompt 1" }),
    ).toBeTruthy();
  });

  it("loads_history_once_and_groups_by_prompt", async () => {
    apiFetchMock.mockResolvedValueOnce([
      attemptView({ id: "a1", promptId: "e1", explanation: "First e1", createdAt: "2026-12-20T09:00:00Z" }),
      attemptView({ id: "a2", promptId: "e1", explanation: "Second e1", createdAt: "2026-12-19T09:00:00Z" }),
      attemptView({ id: "a3", promptId: "e2", explanation: "First e2", createdAt: "2026-12-18T09:00:00Z" }),
      attemptView({ id: "a4", promptId: "e9", explanation: "Ignored prompt", createdAt: "2026-12-17T09:00:00Z" }),
    ]);
    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[prompt({ id: "e1" }), prompt({ id: "e2", prompt: "Second prompt" })]}
      />,
    );

    await waitFor(() => expect(apiFetchMock).toHaveBeenCalledTimes(1));
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/study-lessons/lesson-1/explain-back-attempts",
    );
    expect(
      await screen.findByRole("button", { name: "Past attempts (2) for Lesson 1, prompt 1" }),
    ).toBeTruthy();
    expect(
      screen.getByRole("button", { name: "Past attempts (1) for Lesson 1, prompt 2" }),
    ).toBeTruthy();
    expect(screen.queryByText("Ignored prompt")).toBeNull();

    cleanup();
    apiFetchMock.mockReset();
    apiFetchMock.mockResolvedValueOnce({ not: "an array" });
    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[prompt()]}
      />,
    );
    await waitFor(() => expect(apiFetchMock).toHaveBeenCalledTimes(1));
    await settleHistory();
    expect(screen.queryByRole("button", { name: /Past attempts/ })).toBeNull();
    expect(screen.getByText("Prompt 1")).toBeTruthy();
  });

  it("shows_loading_status_then_history", async () => {
    const pending = deferred<unknown>();
    apiFetchMock.mockReturnValueOnce(pending.promise as never);
    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[prompt()]}
      />,
    );

    expect(screen.getByRole("status").textContent).toBe("Loading past attempts…");
    pending.resolve([attemptView({ id: "a1", promptId: "e1" })]);
    await waitFor(() =>
      expect(
        screen.getByRole("button", { name: "Past attempts (1) for Lesson 1, prompt 1" }),
      ).toBeTruthy(),
    );
    expect(screen.queryByRole("status")).toBeNull();
  });

  it("ignores_late_response_for_previous_lesson", async () => {
    const first = deferred<unknown>();
    const second = deferred<unknown>();
    apiFetchMock.mockImplementation((url) => {
      const text = String(url);
      if (text.includes("lesson-1")) return first.promise as never;
      if (text.includes("lesson-2")) return second.promise as never;
      return Promise.resolve([]) as never;
    });
    const { rerender } = render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[prompt()]}
      />,
    );
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/study-lessons/lesson-1/explain-back-attempts",
    );

    rerender(
      <StudyExplainBack
        lessonId="lesson-2"
        lessonNumber={2}
        workspaceId="ws-1"
        prompts={[prompt()]}
      />,
    );
    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(
        "/api/v1/study-lessons/lesson-2/explain-back-attempts",
      ),
    );
    second.resolve([
      attemptView({ id: "b1", promptId: "e1", explanation: "Lesson two attempt" }),
    ]);
    await waitFor(() =>
      expect(
        screen.getByRole("button", { name: "Past attempts (1) for Lesson 2, prompt 1" }),
      ).toBeTruthy(),
    );
    first.resolve([
      attemptView({ id: "a1", promptId: "e1", explanation: "Lesson one attempt" }),
    ]);
    await Promise.resolve();
    await Promise.resolve();
    expect(screen.queryByRole("button", { name: /Lesson 1, prompt 1/ })).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Past attempts (1) for Lesson 2, prompt 1" }));
    expect(screen.getByText("Lesson two attempt")).toBeTruthy();
    expect(screen.queryByText("Lesson one attempt")).toBeNull();
  });

  it("save_attempt_visible_only_while_revealed_and_disabled_rules", async () => {
    apiFetchMock.mockResolvedValueOnce([]);
    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[prompt()]}
      />,
    );
    await settleHistory();

    expect(screen.queryByRole("button", { name: "Save attempt for Lesson 1, prompt 1" })).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points for Lesson 1, prompt 1" }));
    const save = screen.getByRole("button", {
      name: "Save attempt for Lesson 1, prompt 1",
    }) as HTMLButtonElement;
    expect(save.className).toContain("min-h-11");
    expect(save.disabled).toBe(true);
    const textarea = screen.getByRole("textbox", { name: "Your explanation for Lesson 1, prompt 1" });
    fireEvent.change(textarea, { target: { value: "   " } });
    expect(save.disabled).toBe(true);
    fireEvent.change(textarea, { target: { value: "My explanation" } });
    expect(save.disabled).toBe(false);
    fireEvent.click(screen.getByRole("button", { name: "Hide key points for Lesson 1, prompt 1" }));
    expect(screen.queryByRole("button", { name: "Save attempt for Lesson 1, prompt 1" })).toBeNull();
  });

  it("saves_attempt_with_checked_indexes_and_prepends_history", async () => {
    const onSaved = vi.fn();
    const savedAttempt = attemptView({
      id: "attempt-1",
      promptId: "e1",
      explanation: "It keeps results",
      checkedKeyPointIndexes: [0, 1],
      checkedCount: 2,
      keyPointCount: 2,
      createdAt: "2026-12-20T10:00:00Z",
    });
    apiFetchMock.mockResolvedValueOnce([]).mockResolvedValueOnce(savedAttempt);
    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[prompt()]}
        onSaved={onSaved}
      />,
    );
    await settleHistory();

    const textarea = screen.getByRole("textbox", { name: "Your explanation for Lesson 1, prompt 1" });
    fireEvent.change(textarea, { target: { value: "  It keeps results  " } });
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points for Lesson 1, prompt 1" }));
    const keyPointsRegion = screen.getByRole("region", { name: "Key points for Lesson 1, prompt 1" });
    const boxes = within(keyPointsRegion).getAllByRole("checkbox");
    fireEvent.click(boxes[1]);
    fireEvent.click(boxes[0]);
    const save = screen.getByRole("button", {
      name: "Save attempt for Lesson 1, prompt 1",
    }) as HTMLButtonElement;
    fireEvent.click(save);

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(
        "/api/v1/study-lessons/lesson-1/explain-back-attempts",
        {
          method: "POST",
          headers: { "Content-Type": "application/json" },
          body: JSON.stringify({
            promptId: "e1",
            explanation: "It keeps results",
            checkedKeyPointIndexes: [0, 1],
          }),
        },
      ),
    );
    await waitFor(() => expect(screen.getByText("Attempt saved.")).toBeTruthy());
    expect(onSaved).not.toHaveBeenCalled();
    expect(
      screen.getByRole("button", { name: "Past attempts (1) for Lesson 1, prompt 1" }),
    ).toBeTruthy();
    expect((textarea as HTMLTextAreaElement).value).toBe("  It keeps results  ");
    expect((boxes[0] as HTMLInputElement).checked).toBe(true);
    expect((boxes[1] as HTMLInputElement).checked).toBe(true);
    expect(save.disabled).toBe(true);

    fireEvent.click(boxes[1]);
    expect(screen.queryByText("Attempt saved.")).toBeNull();
    expect(save.disabled).toBe(false);
  });

  it("late_list_merges_with_saved_attempt", async () => {
    const listPending = deferred<unknown>();
    const savedAttempt = attemptView({
      id: "saved-1",
      promptId: "e1",
      explanation: "Saved attempt",
      checkedCount: 2,
      keyPointCount: 2,
      createdAt: "2026-12-21T09:00:00Z",
    });
    apiFetchMock.mockImplementation((_url, init) => {
      if (init?.method === "POST") return Promise.resolve(savedAttempt) as never;
      return listPending.promise as never;
    });
    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[prompt()]}
      />,
    );
    expect(screen.getByRole("status").textContent).toBe("Loading past attempts…");

    fireEvent.change(screen.getByRole("textbox", { name: "Your explanation for Lesson 1, prompt 1" }), {
      target: { value: "Saved attempt" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points for Lesson 1, prompt 1" }));
    fireEvent.click(screen.getByRole("button", { name: "Save attempt for Lesson 1, prompt 1" }));
    await waitFor(() => expect(screen.getByText("Attempt saved.")).toBeTruthy());
    expect(
      screen.getByRole("button", { name: "Past attempts (1) for Lesson 1, prompt 1" }),
    ).toBeTruthy();

    const olderAttempt = attemptView({
      id: "server-1",
      promptId: "e1",
      explanation: "Server attempt",
      createdAt: "2026-12-20T09:00:00Z",
    });
    const olderRows = Array.from({ length: 9 }, (_, index) =>
      attemptView({
        id: `older-${index}`,
        promptId: "e1",
        explanation: `Older ${index}`,
        createdAt: `2026-12-${String(10 + index).padStart(2, "0")}T09:00:00Z`,
      }),
    );
    listPending.resolve([olderAttempt, ...olderRows]);

    await waitFor(() =>
      expect(
        screen.getByRole("button", { name: "Past attempts (10) for Lesson 1, prompt 1" }),
      ).toBeTruthy(),
    );
    fireEvent.click(screen.getByRole("button", { name: "Past attempts (10) for Lesson 1, prompt 1" }));
    const list = screen.getByRole("list", {
      name: "Past attempts list for Lesson 1, prompt 1",
    });
    const items = within(list).getAllByRole("listitem");
    expect(items).toHaveLength(10);
    expect(items[0].textContent).toContain("Saved attempt");
    expect(items[1].textContent).toContain("Server attempt");
    expect(screen.queryByText("Older 0")).toBeNull();
  });

  it("save_failure_shows_alert_and_allows_retry", async () => {
    const retried = attemptView({ id: "retry-1", promptId: "e1", explanation: "Retry works" });
    apiFetchMock
      .mockResolvedValueOnce([])
      .mockRejectedValueOnce(new Error("network down"))
      .mockResolvedValueOnce(retried);
    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[prompt()]}
      />,
    );
    await settleHistory();

    fireEvent.change(screen.getByRole("textbox", { name: "Your explanation for Lesson 1, prompt 1" }), {
      target: { value: "Retry works" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points for Lesson 1, prompt 1" }));
    const save = screen.getByRole("button", {
      name: "Save attempt for Lesson 1, prompt 1",
    }) as HTMLButtonElement;
    fireEvent.click(save);

    await waitFor(() =>
      expect(screen.getByRole("alert").textContent).toBe(
        "Couldn't save your attempt. Try again.",
      ),
    );
    expect(save.disabled).toBe(false);
    fireEvent.click(save);
    await waitFor(() => expect(screen.getByText("Attempt saved.")).toBeTruthy());
    expect(screen.queryByRole("alert")).toBeNull();
    expect(
      screen.getByRole("button", { name: "Past attempts (1) for Lesson 1, prompt 1" }),
    ).toBeTruthy();
  });

  it("history_toggle_lists_attempts_with_copy", async () => {
    const saved = attemptView({
      id: "a1",
      promptId: "e1",
      explanation: "My saved explanation.",
      checkedCount: 2,
      keyPointCount: 3,
      createdAt: "2026-12-20T09:00:00Z",
    });
    apiFetchMock.mockResolvedValueOnce([saved]);
    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={3}
        workspaceId="ws-1"
        prompts={[prompt()]}
      />,
    );

    const toggle = await screen.findByRole("button", {
      name: "Past attempts (1) for Lesson 3, prompt 1",
    });
    expect(toggle.textContent).toBe("Past attempts (1)");
    expect(toggle.getAttribute("aria-expanded")).toBe("false");
    fireEvent.click(toggle);
    expect(toggle.getAttribute("aria-expanded")).toBe("true");
    expect(screen.getByText(formatManilaDate(saved.createdAt))).toBeTruthy();
    expect(screen.getByText("2 of 3 key points checked")).toBeTruthy();
    expect(screen.getByText("My saved explanation.")).toBeTruthy();
    expect(screen.getByText("Self-checked practice. This is not a mastery score.")).toBeTruthy();
  });

  it("load_failure_shows_retry", async () => {
    const saved = attemptView({
      id: "saved-1",
      promptId: "e1",
      explanation: "Saved while offline",
      checkedCount: 1,
      keyPointCount: 2,
      createdAt: "2026-12-21T09:00:00Z",
    });
    const server = attemptView({
      id: "server-1",
      promptId: "e1",
      explanation: "Server attempt",
      checkedCount: 1,
      keyPointCount: 2,
      createdAt: "2026-12-20T09:00:00Z",
    });
    apiFetchMock
      .mockRejectedValueOnce(new Error("network down"))
      .mockResolvedValueOnce(saved)
      .mockResolvedValueOnce([server]);
    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={3}
        workspaceId="ws-1"
        prompts={[prompt()]}
      />,
    );

    await waitFor(() =>
      expect(screen.getByRole("alert").textContent).toBe("Couldn't load past attempts."),
    );
    const retry = screen.getByRole("button", {
      name: "Retry loading past attempts for Lesson 3",
    });
    expect(retry.textContent).toBe("Retry");

    fireEvent.change(screen.getByRole("textbox", { name: "Your explanation for Lesson 3, prompt 1" }), {
      target: { value: "Saved while offline" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points for Lesson 3, prompt 1" }));
    fireEvent.click(screen.getByRole("button", { name: "Save attempt for Lesson 3, prompt 1" }));
    await waitFor(() => expect(screen.getByText("Attempt saved.")).toBeTruthy());
    expect(
      screen.getByRole("button", { name: "Past attempts (1) for Lesson 3, prompt 1" }),
    ).toBeTruthy();

    fireEvent.click(retry);
    await waitFor(() =>
      expect(
        screen.getByRole("button", { name: "Past attempts (2) for Lesson 3, prompt 1" }),
      ).toBeTruthy(),
    );
    expect(screen.queryByRole("alert")).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Past attempts (2) for Lesson 3, prompt 1" }));
    const list = screen.getByRole("list", {
      name: "Past attempts list for Lesson 3, prompt 1",
    });
    const items = within(list).getAllByRole("listitem");
    expect(items).toHaveLength(2);
    expect(items[0].textContent).toContain("Saved while offline");
    expect(items[1].textContent).toContain("Server attempt");
  });

  it("remount_shows_saved_history", async () => {
    const saved = attemptView({
      id: "saved-1",
      promptId: "e1",
      explanation: "Persisted explanation",
      checkedCount: 1,
      keyPointCount: 2,
      createdAt: "2026-12-21T09:00:00Z",
    });
    apiFetchMock
      .mockResolvedValueOnce([])
      .mockResolvedValueOnce(saved)
      .mockResolvedValueOnce([saved]);
    const { unmount } = render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[prompt()]}
      />,
    );
    await settleHistory();

    fireEvent.change(screen.getByRole("textbox", { name: "Your explanation for Lesson 1, prompt 1" }), {
      target: { value: "Persisted explanation" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points for Lesson 1, prompt 1" }));
    fireEvent.click(screen.getByRole("button", { name: "Save attempt for Lesson 1, prompt 1" }));
    await waitFor(() => expect(screen.getByText("Attempt saved.")).toBeTruthy());
    unmount();

    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[prompt()]}
      />,
    );
    const toggle = await screen.findByRole("button", {
      name: "Past attempts (1) for Lesson 1, prompt 1",
    });
    fireEvent.click(toggle);
    expect(screen.getByText("Persisted explanation")).toBeTruthy();
    expect(screen.queryByText("Attempt saved.")).toBeNull();
  });

  it("puts reveal and save learning record in one wrapping row below the textarea with revealed content below", async () => {
    apiFetchMock.mockResolvedValueOnce([]).mockResolvedValueOnce({ id: "record-1" });
    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[prompt()]}
      />,
    );
    await settleHistory();

    const textarea = screen.getByRole("textbox", {
      name: "Your explanation for Lesson 1, prompt 1",
    });
    const reveal = screen.getByRole("button", {
      name: "Reveal key points for Lesson 1, prompt 1",
    });
    const save = screen.getByRole("button", {
      name: "Save as learning record for Lesson 1, prompt 1",
    }) as HTMLButtonElement;
    const row = reveal.parentElement as HTMLElement;
    expect(save.parentElement).toBe(row);
    expect(row.className).toContain("flex-col");
    expect(row.className).toContain("sm:flex-row");
    expect(row.className).toContain("sm:flex-wrap");
    expect(row.className).not.toContain("w-full");
    expect(reveal.className).not.toContain("w-full");
    expect(save.className).not.toContain("w-full");
    expect(
      textarea.compareDocumentPosition(row) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(
      reveal.compareDocumentPosition(save) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(save.disabled).toBe(true);

    fireEvent.change(textarea, { target: { value: "My answer." } });
    expect(save.disabled).toBe(false);
    fireEvent.click(reveal);
    expect(reveal.getAttribute("aria-expanded")).toBe("true");
    expect(reveal.getAttribute("aria-controls")).toBeTruthy();
    const keyPoints = screen.getByRole("region", { name: "Key points for Lesson 1, prompt 1" });
    expect(
      row.compareDocumentPosition(keyPoints) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();

    fireEvent.click(save);
    const savedStatus = await screen.findByText("Saved as learning record.");
    expect(row.nextElementSibling).toBe(savedStatus.closest("p"));
  });

  it("learning_record_save_unchanged", async () => {
    apiFetchMock
      .mockResolvedValueOnce([])
      .mockResolvedValueOnce({ id: "record-1" });
    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[prompt()]}
      />,
    );
    await settleHistory();

    fireEvent.change(screen.getByRole("textbox", { name: "Your explanation for Lesson 1, prompt 1" }), {
      target: { value: "  My answer.  " },
    });
    fireEvent.click(screen.getByRole("button", { name: "Save as learning record for Lesson 1, prompt 1" }));
    await waitFor(() =>
      expect(screen.getByText("Saved as learning record.")).toBeTruthy(),
    );
    const postCalls = apiFetchMock.mock.calls.filter(([, init]) => init?.method === "POST");
    expect(postCalls).toHaveLength(1);
    expect(postCalls[0][0]).toBe("/api/v1/study-workspaces/ws-1/learning-records");
    expect(postCalls.some(([url]) => String(url).includes("explain-back-attempts"))).toBe(false);
  });

  it("renders backticked recall prompts as inline code and strips delimiters from saved titles", async () => {
    apiFetchMock.mockResolvedValueOnce([]).mockResolvedValueOnce({ id: "record-1" });
    render(
      <StudyExplainBack
        lessonId="lesson-1"
        lessonNumber={1}
        workspaceId="ws-1"
        prompts={[prompt({ prompt: "Explain why `List<T>` and `IEnumerable` differ." })]}
      />,
    );
    await settleHistory();

    const region = screen.getByRole("region", { name: "Explain it back" });
    expect(region.textContent).toContain("Explain why List<T> and IEnumerable differ.");
    expect(region.textContent).not.toContain("`");
    expect([...region.querySelectorAll("code")].map((node) => node.textContent)).toEqual([
      "List<T>",
      "IEnumerable",
    ]);

    fireEvent.change(
      within(region).getByRole("textbox", { name: "Your explanation for Lesson 1, prompt 1" }),
      { target: { value: "Answer." } },
    );
    fireEvent.click(
      within(region).getByRole("button", {
        name: "Save as learning record for Lesson 1, prompt 1",
      }),
    );
    await waitFor(() => expect(apiFetchMock).toHaveBeenCalledTimes(2));
    const [, init] = apiFetchMock.mock.calls[1];
    const body = JSON.parse(String(init?.body)) as { title: string; bodyMarkdown: string };
    expect(body.title).toBe("Explain it back: Explain why List<T> and IEnumerable differ.");
  });
});
