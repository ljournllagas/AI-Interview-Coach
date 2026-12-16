// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { formatManilaDate } from "@/lib/dates";
import type { SkillProgressView } from "@/lib/progress/types";

import { SkillCatalogue } from "./skill-catalogue";

const { refreshMock } = vi.hoisted(() => ({ refreshMock: vi.fn() }));

vi.mock("next/navigation", () => ({ useRouter: () => ({ refresh: refreshMock }) }));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

function skill(overrides: Partial<SkillProgressView> = {}): SkillProgressView {
  return {
    id: "skill-1",
    skillKey: "async-await",
    displayName: "Async/await",
    category: "C# and .NET runtime",
    competencies: [{ key: "dotnet.async-concurrency", displayName: "Async and concurrency" }],
    proficiency: "intermediate",
    source: "ai",
    confidence: "medium",
    evidenceCount: 4,
    qualifyingCount: 3,
    lastAssessedAt: "2026-12-12T00:30:00Z",
    manualExplanation: null,
    history: [
      {
        id: "ai-1",
        source: "ai",
        proficiency: "intermediate",
        confidence: "medium",
        evidence: "Explained async deadlocks clearly.",
        explanation: null,
        assessedAt: "2026-12-12T00:30:00Z",
        interviewId: "interview-1",
        turnId: "turn-1",
        competencyKey: "dotnet.async-concurrency",
      },
      {
        id: "manual-1",
        source: "manual",
        proficiency: "advanced",
        confidence: null,
        evidence: null,
        explanation: "Reviewed production code.",
        assessedAt: "2026-12-11T00:30:00Z",
        interviewId: null,
        turnId: null,
        competencyKey: null,
      },
    ],
    ...overrides,
  };
}

beforeEach(() => {
  apiFetchMock.mockReset();
  refreshMock.mockReset();
});

afterEach(cleanup);

describe("SkillCatalogue", () => {
  it("is_collapsed_by_default_and_shows_proficiency_counts_and_history", () => {
    render(
      <SkillCatalogue
        careerProfileKey="dotnet-backend-engineer"
        skills={[
          skill(),
          skill({
            id: "skill-2",
            skillKey: "linq",
            displayName: "LINQ",
            proficiency: null,
            source: null,
            confidence: null,
            evidenceCount: 0,
            qualifyingCount: 0,
            lastAssessedAt: null,
            history: [],
          }),
        ]}
      />,
    );

    expect(screen.getByText("Skill catalogue").closest("details")?.hasAttribute("open")).toBe(
      false,
    );
    const firstSkill = within(screen.getByText("Async/await").closest("li")!);
    expect(firstSkill.getByText("Intermediate", { selector: "span" })).toBeTruthy();
    expect(firstSkill.getByText("Source: AI · Confidence: Medium")).toBeTruthy();
    expect(firstSkill.getByText("Evidence: 4 · Qualifying: 3")).toBeTruthy();
    expect(
      firstSkill.getByText(`Last assessed: ${formatManilaDate("2026-12-12T00:30:00Z")}`),
    ).toBeTruthy();
    expect(firstSkill.getByText("History (2)")).toBeTruthy();
    expect(firstSkill.getByText("Explained async deadlocks clearly.")).toBeTruthy();
    expect(firstSkill.getByText("Reviewed production code.")).toBeTruthy();
    expect(firstSkill.getByRole("link", { name: "View interview" }).getAttribute("href")).toBe(
      "/interviews/interview-1",
    );
    const secondSkill = within(screen.getByText("LINQ").closest("li")!);
    expect(secondSkill.getByText("Not yet assessed")).toBeTruthy();
    expect(secondSkill.getByText("Last assessed: Never")).toBeTruthy();
  });

  it("validates_the_manual_proficiency_form_before_calling_the_api", async () => {
    render(<SkillCatalogue careerProfileKey="dotnet-backend-engineer" skills={[skill()]} />);

    const form = screen.getByRole("form", { name: "Manual proficiency for Async/await" });
    fireEvent.click(within(form).getByRole("button", { name: "Save proficiency" }));

    expect(await within(form).findByText("Choose a proficiency level.")).toBeTruthy();
    expect(within(form).getByText("Explain this change in 1 to 500 characters.")).toBeTruthy();
    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it("saves_a_manual_level_with_the_profile_key_and_refreshes", async () => {
    apiFetchMock.mockResolvedValue(skill({ proficiency: "advanced", source: "manual" }));

    render(<SkillCatalogue careerProfileKey="dotnet-backend-engineer" skills={[skill()]} />);

    const form = screen.getByRole("form", { name: "Manual proficiency for Async/await" });
    fireEvent.change(within(form).getByLabelText("Proficiency"), {
      target: { value: "advanced" },
    });
    fireEvent.change(within(form).getByLabelText("Explanation"), {
      target: { value: "  Reviewed production code.  " },
    });
    fireEvent.click(within(form).getByRole("button", { name: "Save proficiency" }));

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(
        "/api/v1/progress/skills/skill-1/manual-level",
        expect.objectContaining({
          method: "PUT",
          body: JSON.stringify({
            careerProfileKey: "dotnet-backend-engineer",
            proficiency: "advanced",
            explanation: "Reviewed production code.",
          }),
        }),
      ),
    );
    expect(await within(form).findByText("Saved")).toBeTruthy();
    expect(refreshMock).toHaveBeenCalledTimes(1);
  });

  it("shows_server_field_errors_and_generic_failures", async () => {
    apiFetchMock
      .mockRejectedValueOnce(
        new ApiError(400, "Validation failed.", undefined, {
          explanation: ["Explain this change in 1 to 500 characters."],
        }),
      )
      .mockRejectedValueOnce(new Error("offline"));

    render(<SkillCatalogue careerProfileKey="dotnet-backend-engineer" skills={[skill()]} />);

    const form = screen.getByRole("form", { name: "Manual proficiency for Async/await" });
    fireEvent.change(within(form).getByLabelText("Proficiency"), {
      target: { value: "expert" },
    });
    fireEvent.change(within(form).getByLabelText("Explanation"), {
      target: { value: "Strong evidence." },
    });
    fireEvent.click(within(form).getByRole("button", { name: "Save proficiency" }));

    expect(
      await within(form).findByText("Explain this change in 1 to 500 characters."),
    ).toBeTruthy();
    expect(refreshMock).not.toHaveBeenCalled();

    fireEvent.click(within(form).getByRole("button", { name: "Save proficiency" }));

    expect(
      await within(form).findByText("Couldn't save the proficiency level. Try again."),
    ).toBeTruthy();
    expect(refreshMock).not.toHaveBeenCalled();
  });
});
