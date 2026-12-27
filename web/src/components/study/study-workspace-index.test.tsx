// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { takeFirstLessonRequest } from "@/lib/study/first-lesson";
import type { StudyWorkspaceView } from "@/lib/study/types";

import { StudyWorkspaceIndex } from "./study-workspace-index";

const { pushMock } = vi.hoisted(() => ({ pushMock: vi.fn() }));

vi.mock("next/navigation", () => ({ useRouter: () => ({ push: pushMock }) }));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

const profiles = [{ key: "dotnet-backend-engineer", displayName: ".NET Backend Engineer" }];
const competenciesByProfile = {
  "dotnet-backend-engineer": [
    { key: "dotnet.async-concurrency", displayName: "Async and concurrency" },
    { key: "dotnet.other-competency", displayName: "Other competency" },
  ],
};
const suggestedTopics = [
  { competencyKey: "dotnet.async-concurrency", displayName: "Async and concurrency" },
  { competencyKey: "dotnet.other-competency", displayName: "Other competency" },
];

beforeEach(() => {
  apiFetchMock.mockReset();
  pushMock.mockReset();
  window.sessionStorage.clear();
});

afterEach(cleanup);

describe("StudyWorkspaceIndex", () => {
  it("creates a pre-seeded workspace with no topic when a competency is selected", async () => {
    apiFetchMock.mockResolvedValue({ id: "ws-new" } as StudyWorkspaceView);

    render(
      <StudyWorkspaceIndex
        workspaces={[]}
        profiles={profiles}
        competenciesByProfile={competenciesByProfile}
        initialProfileKey="dotnet-backend-engineer"
        initialCompetencyKey="dotnet.async-concurrency"
      />,
    );

    expect(
      (screen.getByLabelText("Topic") as HTMLInputElement).placeholder,
    ).toBe("Async and concurrency (default)");
    expect(screen.getByText("Optional: leave blank to use the selected competency name.")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Create workspace" }));

    await waitFor(() => expect(pushMock).toHaveBeenCalledWith("/study/ws-new"));
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/study-workspaces", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        topic: "",
        missionMarkdown: "",
        notesMarkdown: "",
        careerProfileKey: "dotnet-backend-engineer",
        competencyKey: "dotnet.async-concurrency",
      }),
    });
  });

  const topicList = (lessonsReady: boolean) =>
    render(
      <StudyWorkspaceIndex
        workspaces={[]}
        profiles={profiles}
        competenciesByProfile={competenciesByProfile}
        initialProfileKey={null}
        initialCompetencyKey={null}
        defaultProfileKey="dotnet-backend-engineer"
        suggestedTopics={suggestedTopics}
        lessonsReady={lessonsReady}
      />,
    );

  it("creates the workspace and asks for its first lesson with one press on a topic", async () => {
    apiFetchMock.mockResolvedValue({ id: "ws-new" } as StudyWorkspaceView);
    topicList(true);

    const topic = screen.getByRole("button", { name: "Async and concurrency" });
    fireEvent.click(topic);
    fireEvent.click(topic);
    fireEvent.click(screen.getByRole("button", { name: "Other competency" }));

    expect(screen.getByRole("status").textContent).toBe("Opening your lesson.");
    await waitFor(() => expect(pushMock).toHaveBeenCalledWith("/study/ws-new"));
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/study-workspaces", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        topic: "",
        missionMarkdown: "",
        notesMarkdown: "",
        careerProfileKey: "dotnet-backend-engineer",
        competencyKey: "dotnet.async-concurrency",
      }),
    });
    expect(takeFirstLessonRequest("ws-new")).toBe(true);
    expect(takeFirstLessonRequest("ws-new")).toBe(false);
  });

  it("says so and lets the learner try again when the workspace can't be created", async () => {
    apiFetchMock.mockRejectedValue(new Error("offline"));
    topicList(true);

    fireEvent.click(screen.getByRole("button", { name: "Async and concurrency" }));

    expect((await screen.findByRole("alert")).textContent).toBeTruthy();
    expect(pushMock).not.toHaveBeenCalled();
    expect(takeFirstLessonRequest("ws-new")).toBe(false);
    expect(
      (screen.getByRole("button", { name: "Async and concurrency" }) as HTMLButtonElement).disabled,
    ).toBe(false);
  });

  it("links topics to their guided path when a lesson can't be written now", () => {
    topicList(false);

    expect(screen.getByRole("heading", { name: "Start with a guided path" })).toBeTruthy();
    expect(screen.getByRole("link", { name: "Other competency" }).getAttribute("href")).toBe(
      "/career-profiles/dotnet-backend-engineer/competencies/dotnet.other-competency",
    );
    expect(screen.queryByRole("button", { name: "Other competency" })).toBeNull();
  });

  it("requires a topic when no competency is selected", async () => {
    render(
      <StudyWorkspaceIndex
        workspaces={[]}
        profiles={profiles}
        competenciesByProfile={competenciesByProfile}
        initialProfileKey={null}
        initialCompetencyKey={null}
        defaultProfileKey="dotnet-backend-engineer"
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "New study workspace" }));
    expect(screen.getByText("Required unless you choose a competency.")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Create workspace" }));

    expect(screen.getByRole("alert").textContent).toBe("Enter a topic or choose a competency.");
    expect(apiFetchMock).not.toHaveBeenCalled();
  });
});
