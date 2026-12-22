// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import type { JobDescriptionDetail as Detail } from "@/lib/documents/types";

import { JobDescriptionDetail } from "./job-description-detail";

const { panelProps } = vi.hoisted(() => ({
  panelProps: [] as Array<Record<string, unknown>>,
}));

const push = vi.fn();

vi.mock("next/navigation", () => ({ useRouter: () => ({ push, refresh: vi.fn() }) }));
vi.mock("@/lib/api/client", () => ({
  apiFetch: vi.fn(),
  invalidateBootstrap: vi.fn(),
  getBootstrap: vi.fn(async () => ({ budget: { remainingPhp: 500 } })),
}));
vi.mock("@/components/prep-briefs/prep-brief-panel", () => ({
  PrepBriefPanel: (props: Record<string, unknown>) => {
    panelProps.push(props);
    return (
      <div data-testid="prep-brief-panel">
        {`${String(props.jobTitle)}|${String(props.jobCompany)}|${String(props.jobVersionId)}|${String(props.jobAnalysisUpdatedAt)}|${String(props.jobAnalysisStatus)}|${String(props.textDirty)}`}
      </div>
    );
  },
}));

const apiFetchMock = vi.mocked(apiFetch);

const detail: Detail = {
  id: "job-1",
  title: "Backend Engineer",
  company: "Acme",
  status: "active",
  latestVersion: {
    id: "version-1",
    versionNumber: 2,
    text: "Build APIs",
    analysis: {
      title: "Backend Engineer",
      company: "Acme",
      summary: "Build APIs",
      seniority: "senior",
      requiredSkills: [{ name: "C#", skillKey: "csharp" }],
      niceToHaveSkills: [],
      responsibilities: ["Design APIs"],
    },
    analysisStatus: "completed",
    analysisEdited: false,
    used: false,
    updatedAt: "2026-12-16T00:00:00Z",
  },
};

beforeEach(() => {
  apiFetchMock.mockReset();
  push.mockReset();
  panelProps.length = 0;
});

afterEach(cleanup);

describe("JobDescriptionDetail prep brief wiring", () => {
  it("passes_job_inputs_and_updates_title_and_dirty_state_live", async () => {
    apiFetchMock.mockResolvedValueOnce({ ...detail, title: "Staff Engineer" });
    render(
      <JobDescriptionDetail
        initial={detail}
        catalogue={[]}
        aiConsentState="current"
        profiles={[{ key: "dotnet-backend-engineer", displayName: ".NET Backend Engineer" }]}
        resumes={[
          {
            resumeId: "resume-1",
            displayName: "Backend CV",
            versionId: "resume-version-1",
            versionNumber: 2,
            analysisStatus: "completed",
          },
        ]}
        primaryCareerProfileKey="dotnet-backend-engineer"
      />,
    );

    expect(screen.getByTestId("prep-brief-panel").textContent).toBe(
      "Backend Engineer|Acme|version-1|2026-12-16T00:00:00Z|completed|false",
    );
    const initial = panelProps.at(-1)!;
    expect(initial.profiles).toEqual([
      { key: "dotnet-backend-engineer", displayName: ".NET Backend Engineer" },
    ]);
    expect(initial.resumes).toEqual([
      {
        resumeId: "resume-1",
        displayName: "Backend CV",
        versionId: "resume-version-1",
        versionNumber: 2,
        analysisStatus: "completed",
      },
    ]);
    expect(initial.primaryCareerProfileKey).toBe("dotnet-backend-engineer");
    const panel = screen.getByTestId("prep-brief-panel");
    const dangerZone = screen.getByText("Danger zone");
    expect(panel.compareDocumentPosition(dangerZone) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Edit title" }));
    const nameInput = screen.getByLabelText("Name") as HTMLTextAreaElement;
    fireEvent.change(nameInput, { target: { value: "Staff Engineer" } });
    fireEvent.blur(nameInput);
    await waitFor(() =>
      expect(screen.getByTestId("prep-brief-panel").textContent).toContain("Staff Engineer|Acme|"),
    );

    fireEvent.change(screen.getByLabelText("Job description text"), {
      target: { value: "Unsaved text" },
    });
    expect(screen.getByTestId("prep-brief-panel").textContent).toContain("|true");
  });
});
