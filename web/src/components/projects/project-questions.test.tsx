// @vitest-environment jsdom
import { readFileSync } from "node:fs";
import { resolve } from "node:path";

import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import type { Project } from "@/lib/projects/types";
import { hasUnsavedChanges } from "@/lib/use-unsaved-changes";

import { ProjectGuide } from "./project-guide";
import { ProjectQuestions } from "./project-questions";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));
const refresh = vi.fn();
vi.mock("next/navigation", () => ({ useRouter: () => ({ refresh }) }));

const apiFetchMock = vi.mocked(apiFetch);

const project = JSON.parse(
  readFileSync(resolve(process.cwd(), "../content/projects/dotnet-backend-engineer.json"), "utf8").replace(
    /^\uFEFF/,
    "",
  ),
) as Project;

const locked = "These open when step 5 is done. You need something to talk about first.";
const help = "Say it out loud first. You can write notes here. Only you can see them.";
const first = project.questions[0];
const restored = "Restored your unsaved notes. They are not saved yet.";
const changed =
  "Restored your unsaved notes. The saved note changed after you typed them. Save notes replaces it with the text in the box.";

const questions = (
  open: boolean,
  initialAnswers: Record<string, string> = {},
  accountKey: string | null = "account-a",
) => (
  <ProjectQuestions project={project} accountKey={accountKey} open={open} initialAnswers={initialAnswers} />
);
const box = () => screen.getByRole("textbox", { name: first.text }) as HTMLTextAreaElement;
const item = () => within(screen.getByRole("heading", { name: first.text }).closest("li")!);
const type = (value: string) => fireEvent.change(box(), { target: { value } });
const save = () => fireEvent.click(item().getByRole("button", { name: "Save notes" }));

beforeEach(() => {
  sessionStorage.clear();
  refresh.mockReset();
  apiFetchMock.mockReset();
  apiFetchMock.mockResolvedValue({});
});

afterEach(cleanup);

describe("ProjectQuestions", () => {
  it("is locked until step 5 is done and keeps saved answers readable", () => {
    render(questions(false, { q1: "My saved note." }));

    expect(screen.getByText(locked)).toBeTruthy();
    expect(screen.getByRole("heading", { name: first.text })).toBeTruthy();
    expect(screen.getByText("My saved note.")).toBeTruthy();
    expect(screen.getAllByRole("listitem")).toHaveLength(1);
    expect(screen.queryByRole("textbox")).toBeNull();
    expect(screen.queryByRole("button", { name: "Save notes" })).toBeNull();
  });

  it("shows the ten questions with their help and the step that they need", () => {
    render(questions(true));

    expect(screen.getByText("Explain your project. Ten questions that an interviewer can ask.")).toBeTruthy();
    expect(screen.getAllByRole("textbox")).toHaveLength(10);
    expect(screen.getAllByText(help)).toHaveLength(10);
    for (const needed of [
      "Needs step 6: Who may lend",
      `Needs step 7: ${project.steps[6].title}`,
    ]) {
      expect(screen.getByText(needed)).toBeTruthy();
    }
    expect(screen.getAllByText(`Needs step 8: ${project.steps[7].title}`)).toHaveLength(2);
    expect(box().maxLength).toBe(2000);
  });

  it("numbers the questions, because the note about AI names question 10", () => {
    render(questions(true));

    expect(project.aiNote).toContain("question 10");
    const tenth = screen.getByRole("heading", { name: project.questions[9].text.replaceAll("`", "") });
    expect(within(tenth.closest("li")!).getByText("Question 10")).toBeTruthy();
  });

  it("saves notes and is clean after it, also with a space at the end", async () => {
    render(questions(true));
    type("text ");
    expect(hasUnsavedChanges()).toBe(true);

    save();

    await waitFor(() => expect(screen.getByText("Notes saved.")).toBeTruthy());
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/projects/dotnet-loan-desk/answers/q1",
      expect.objectContaining({ method: "PUT", body: JSON.stringify({ answer: "text" }) }),
    );
    expect(hasUnsavedChanges()).toBe(false);
    expect(box().value).toBe("text ");
  });

  it("drops the cached page after saved notes, so Back cannot bring back the old ones", async () => {
    render(questions(true));
    type("text");

    save();

    await waitFor(() => expect(refresh).toHaveBeenCalledTimes(1));
  });

  it("does not say saved for text that was typed while the save ran", async () => {
    let finish!: (value: unknown) => void;
    apiFetchMock.mockReturnValue(new Promise((resolve) => (finish = resolve)));
    render(questions(true));
    type("first");
    save();

    type("first and more");
    finish({});

    await waitFor(() => expect(refresh).toHaveBeenCalled());
    expect(screen.queryByText("Notes saved.")).toBeNull();
    expect(screen.queryByText("Saving…")).toBeNull();
    expect(hasUnsavedChanges()).toBe(true);
  });

  it("keeps an unsaved note through a new load of the page, also when the question is locked", () => {
    render(questions(true));
    type("Not saved yet.");
    cleanup();

    render(questions(false));

    expect(box().value).toBe("Not saved yet.");
    expect(hasUnsavedChanges()).toBe(true);
  });

  it("says that restored notes are not saved, until they are saved", async () => {
    render(questions(true));
    type("Mine.");
    expect(screen.queryByText(restored)).toBeNull();
    cleanup();

    render(questions(true));
    expect(item().getByText(restored)).toBeTruthy();
    save();

    await waitFor(() => expect(screen.queryByText(restored)).toBeNull());
  });

  it("shows the saved note that changed after the restored notes were typed", () => {
    render(questions(true, { q1: "Old." }));
    type("Mine.");
    cleanup();

    render(questions(true, { q1: "Newer." }));
    cleanup();
    render(questions(true, { q1: "Newer." }));

    expect(box().value).toBe("Mine.");
    expect(item().getByText(changed)).toBeTruthy();
    expect(item().getByText("Newer.")).toBeTruthy();
    expect(screen.queryByText(restored)).toBeNull();
  });

  it("does not show a kept note to another account", () => {
    render(questions(true));
    type("Mine.");
    cleanup();

    render(questions(true, {}, "account-b"));

    expect(box().value).toBe("");
  });

  it("drops the kept note after a save", async () => {
    render(questions(true));
    type("text");
    expect(sessionStorage.length).toBe(1);

    save();

    await waitFor(() => expect(sessionStorage.length).toBe(0));
  });

  it("keeps the text and says why when the save fails", async () => {
    apiFetchMock.mockRejectedValue(new Error("network"));
    render(questions(true));
    type("Do not lose me.");

    save();

    await waitFor(() =>
      expect(screen.getByRole("alert").textContent).toBe("Couldn't save your notes. Try again."),
    );
    expect(box().value).toBe("Do not lose me.");
    expect(hasUnsavedChanges()).toBe(true);
    expect(refresh).not.toHaveBeenCalled();
  });

  it("counts the points that the learner covered and saves none of them", () => {
    render(questions(true));
    expect(item().getByText("Show what a strong answer covers")).toBeTruthy();
    expect(item().getByText("Tick each point your answer covered.")).toBeTruthy();
    const points = item().getAllByRole("checkbox");

    expect(points).toHaveLength(3);
    expect(item().queryByText(/You covered/)).toBeNull();
    fireEvent.click(points[0]);
    expect(item().getByText("You covered 1 of 3.")).toBeTruthy();
    fireEvent.click(points[1]);
    fireEvent.click(points[2]);
    expect(item().getByText("You covered all three. Now say it again without your notes.")).toBeTruthy();
    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it("keeps an unsaved question open when step 5 is not done any more", () => {
    const view = render(questions(true, { q2: "Saved before." }));
    type("Not saved yet.");

    view.rerender(questions(false, { q2: "Saved before." }));

    expect(box().value).toBe("Not saved yet.");
    expect(item().getByRole("button", { name: "Save notes" })).toBeTruthy();
    expect(screen.getAllByRole("textbox")).toHaveLength(1);
  });

  it("keeps an emptied saved answer open until it is saved", async () => {
    const view = render(questions(true, { q1: "Old note." }));
    type("");

    view.rerender(questions(false, { q1: "Old note." }));
    expect(box().value).toBe("");
    save();

    await waitFor(() => expect(screen.queryByRole("textbox")).toBeNull());
    expect(screen.queryByRole("heading", { name: first.text })).toBeNull();
    expect(hasUnsavedChanges()).toBe(false);
  });
});

describe("ProjectGuide end block", () => {
  const allIds = project.steps.flatMap((step) => step.checks.map((check) => check.id));
  const end = "You built it, and you can explain it. Put the link on your CV.";
  const guide = (doneIds: string[]) => (
    <ProjectGuide
      profileKey="dotnet-backend-engineer"
      accountKey={null}
      progress={{ project, doneIds, answers: {} }}
      competencyNames={null}
    />
  );
  const copy = () => fireEvent.click(screen.getByRole("button", { name: "Copy a line for your CV" }));

  it("shows the questions as locked and no end block before step 5 is done", () => {
    render(guide([]));

    expect(screen.getByText(locked)).toBeTruthy();
    expect(screen.queryByText(end)).toBeNull();
  });

  it("copies the CV line of the content file", async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, "clipboard", { value: { writeText }, configurable: true });
    render(guide(allIds));

    expect(screen.getByText(end)).toBeTruthy();
    copy();

    await waitFor(() => expect(screen.getByText("Copied.")).toBeTruthy());
    expect(writeText).toHaveBeenCalledWith(project.cvLine);
  });

  it("shows the line when the copy fails", async () => {
    Object.defineProperty(navigator, "clipboard", {
      value: { writeText: vi.fn().mockRejectedValue(new Error("denied")) },
      configurable: true,
    });
    render(guide(allIds));

    copy();

    await waitFor(() =>
      expect(screen.getByRole("alert").textContent).toBe("Couldn't copy. Select the line and copy it."),
    );
    expect(screen.getByText(project.cvLine)).toBeTruthy();
  });
});
