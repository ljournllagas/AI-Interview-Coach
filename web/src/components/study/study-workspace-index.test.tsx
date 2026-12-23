// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import type { StudyWorkspaceView } from "@/lib/study/types";

import { StudyWorkspaceIndex } from "./study-workspace-index";

const { pushMock } = vi.hoisted(() => ({ pushMock: vi.fn() }));

vi.mock("next/navigation", () => ({ useRouter: () => ({ push: pushMock }) }));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);
const scrollIntoViewMock = vi.fn();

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
  scrollIntoViewMock.mockReset();
  Object.defineProperty(HTMLElement.prototype, "scrollIntoView", {
    value: scrollIntoViewMock,
    configurable: true,
    writable: true,
  });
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

  it("opens and focuses the form for a suggested topic without clearing a custom topic", () => {
    render(
      <StudyWorkspaceIndex
        workspaces={[]}
        profiles={profiles}
        competenciesByProfile={competenciesByProfile}
        initialProfileKey={null}
        initialCompetencyKey={null}
        defaultProfileKey="dotnet-backend-engineer"
        suggestedTopics={suggestedTopics}
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Async and concurrency" }));

    const input = screen.getByLabelText("Topic") as HTMLInputElement;
    expect(input).toBeTruthy();
    expect((screen.getByLabelText("Competency (optional)") as HTMLSelectElement).value).toBe(
      "dotnet.async-concurrency",
    );
    expect(document.activeElement).toBe(input);
    expect(scrollIntoViewMock).toHaveBeenCalledWith({ block: "start" });

    fireEvent.change(input, { target: { value: "My custom topic" } });
    fireEvent.click(screen.getByRole("button", { name: "Other competency" }));

    expect((screen.getByLabelText("Topic") as HTMLInputElement).value).toBe("My custom topic");
    expect((screen.getByLabelText("Competency (optional)") as HTMLSelectElement).value).toBe(
      "dotnet.other-competency",
    );
    expect(document.activeElement).toBe(screen.getByLabelText("Topic"));
    expect(scrollIntoViewMock).toHaveBeenCalledTimes(2);

    fireEvent.change(screen.getByLabelText("Topic"), {
      target: { value: "Async and concurrency" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Other competency" }));

    expect((screen.getByLabelText("Topic") as HTMLInputElement).value).toBe("");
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
