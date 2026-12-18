// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import type { LearningPlanView } from "@/lib/progress/types";

import { SaveLearningPlanButton } from "./save-learning-plan-button";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

beforeEach(() => {
  apiFetchMock.mockReset();
});

afterEach(cleanup);

describe("SaveLearningPlanButton", () => {
  it("saves suggested priorities and links to the progress plan", async () => {
    let resolveSave: (value: LearningPlanView) => void = () => undefined;
    const pending = new Promise<LearningPlanView>((resolve) => {
      resolveSave = resolve;
    });
    apiFetchMock.mockReturnValue(pending);

    render(<SaveLearningPlanButton careerProfileKey="dotnet-backend-engineer" />);
    fireEvent.click(screen.getByRole("button", { name: "Save suggested priorities" }));

    expect(await screen.findByRole("button", { name: "Saving…" })).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/learning-plan/sync?careerProfileKey=dotnet-backend-engineer",
      { method: "POST" },
    );
    resolveSave({} as LearningPlanView);
    const status = await screen.findByRole("status");
    expect(status.textContent).toContain("Saved to your learning plan");
    const link = screen.getByRole("link", { name: "Open learning plan" });
    expect(link.getAttribute("href")).toBe("/progress?profile=dotnet-backend-engineer");
  });

  it("shows the save error alert", async () => {
    apiFetchMock.mockRejectedValue(new Error("offline"));
    render(<SaveLearningPlanButton careerProfileKey="dotnet-backend-engineer" />);

    fireEvent.click(screen.getByRole("button", { name: "Save suggested priorities" }));

    await waitFor(() =>
      expect(screen.getByRole("alert").textContent).toContain(
        "Couldn't save the learning plan. Try again.",
      ),
    );
  });
});
