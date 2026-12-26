// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type { JobDescriptionDetail as Detail } from "@/lib/documents/types";

import { JobDescriptionDetail } from "./job-description-detail";

const push = vi.fn();

vi.mock("next/navigation", () => ({ useRouter: () => ({ push, refresh: vi.fn() }) }));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn(), getBootstrap: vi.fn(async () => ({ budget: { remainingPhp: 500 } })) }));

const apiFetchMock = vi.mocked(apiFetch);

const detail: Detail = {
  id: "job-1",
  title: "Backend Engineer",
  company: "Acme",
  status: "active",
  latestVersion: {
    id: "version-1",
    versionNumber: 1,
    text: "Build APIs",
    analysis: null,
    analysisStatus: "pending",
    analysisEdited: false,
    used: false,
    updatedAt: "2026-12-12T00:00:00Z",
  },
};

const completed: Detail = {
  ...detail,
  latestVersion: {
    ...detail.latestVersion,
    analysisStatus: "completed",
    analysis: {
      title: "Backend Engineer",
      company: "Acme",
      summary: "Build APIs",
      seniority: "senior",
      requiredSkills: [{ name: "C#", skillKey: null }],
      niceToHaveSkills: [],
      responsibilities: [],
    },
  },
};

const catalogue = [{ key: "efcore", displayName: "Entity Framework Core" }];

beforeEach(() => {
  apiFetchMock.mockReset();
  push.mockReset();
});

afterEach(cleanup);

describe("JobDescriptionDetail", () => {
  it("edits_title_inline", async () => {
    apiFetchMock.mockResolvedValue({ ...detail, title: "Staff Engineer" });

    render(<JobDescriptionDetail initial={detail} catalogue={[]} aiConsentState="current" />);

    const heading = screen.getByRole("heading", {
      level: 1,
      name: "Job description: Backend Engineer",
    });
    expect(heading.className).not.toContain("sr-only");
    expect(screen.getAllByRole("heading", { level: 1 })).toHaveLength(1);
    expect(screen.queryByLabelText("Name")).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Edit title" }));
    const input = screen.getByLabelText("Name") as HTMLTextAreaElement;
    expect(input.value).toBe("Backend Engineer");
    expect(document.activeElement).toBe(input);

    fireEvent.change(input, { target: { value: "Staff Engineer" } });
    fireEvent.blur(input);

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(
        "/api/v1/job-descriptions/job-1",
        expect.objectContaining({ method: "PUT", body: JSON.stringify({ title: "Staff Engineer" }) }),
      ),
    );
    expect(
      await screen.findByRole("heading", { level: 1, name: "Job description: Staff Engineer" }),
    ).toBeTruthy();
  });

  it("saves_text_and_shows_new_version_number", async () => {
    apiFetchMock.mockResolvedValue({
      ...detail,
      latestVersion: { ...detail.latestVersion, versionNumber: 2, text: "Build better APIs" },
    });

    render(<JobDescriptionDetail initial={detail} catalogue={[]} aiConsentState="current" />);

    expect(screen.getByText("Version 1")).toBeTruthy();

    fireEvent.change(screen.getByLabelText("Job description text"), {
      target: { value: "Build better APIs" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Save description text" }));

    await waitFor(() => expect(screen.getByText("Version 2")).toBeTruthy());
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/job-descriptions/job-1",
      expect.objectContaining({ method: "PUT", body: JSON.stringify({ text: "Build better APIs" }) }),
    );
  });

  it("archive_then_restore", async () => {
    apiFetchMock.mockResolvedValueOnce({ ...detail, status: "archived" });

    render(<JobDescriptionDetail initial={detail} catalogue={[]} aiConsentState="current" />);
    fireEvent.click(screen.getByRole("button", { name: "Archive" }));

    await waitFor(() => expect(screen.getByRole("button", { name: "Restore" })).toBeTruthy());
    expect(apiFetchMock).toHaveBeenLastCalledWith(
      "/api/v1/job-descriptions/job-1/archive",
      expect.objectContaining({ method: "POST" }),
    );

    apiFetchMock.mockResolvedValueOnce({ ...detail, status: "active" });
    fireEvent.click(screen.getByRole("button", { name: "Restore" }));

    await waitFor(() => expect(screen.getByRole("button", { name: "Archive" })).toBeTruthy());
    expect(apiFetchMock).toHaveBeenLastCalledWith(
      "/api/v1/job-descriptions/job-1/restore",
      expect.objectContaining({ method: "POST" }),
    );
  });

  it("text_save_refreshes_the_analysis_form_from_the_new_server_analysis", async () => {
    apiFetchMock.mockResolvedValue({
      ...completed,
      latestVersion: {
        ...completed.latestVersion,
        updatedAt: "2026-12-12T01:00:00Z",
      },
    });

    render(<JobDescriptionDetail initial={detail} catalogue={[]} aiConsentState="current" />);

    fireEvent.change(screen.getByLabelText("Job description text"), {
      target: { value: "Build better APIs" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Save description text" }));

    const summary = (await screen.findByLabelText("Summary")) as HTMLTextAreaElement;
    expect(summary.value).toBe("Build APIs");
  });

  it("text_save_refreshes_a_stale_completed_analysis_form", async () => {
    apiFetchMock.mockResolvedValue({
      ...completed,
      latestVersion: {
        ...completed.latestVersion,
        updatedAt: "2026-12-12T01:00:00Z",
        analysis: {
          ...completed.latestVersion.analysis!,
          summary: "Fresh analysis",
        },
      },
    });

    render(<JobDescriptionDetail initial={completed} catalogue={[]} aiConsentState="current" />);
    expect((screen.getByLabelText("Summary") as HTMLTextAreaElement).value).toBe("Build APIs");

    fireEvent.change(screen.getByLabelText("Job description text"), {
      target: { value: "Build better APIs" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Save description text" }));

    await waitFor(() =>
      expect((screen.getByLabelText("Summary") as HTMLTextAreaElement).value).toBe("Fresh analysis"),
    );
  });

  it("text_save_shows_the_server_filled_title", async () => {
    apiFetchMock.mockResolvedValue({
      ...detail,
      title: "Backend Engineer",
      latestVersion: { ...detail.latestVersion, updatedAt: "2026-12-12T01:00:00Z" },
    });

    render(<JobDescriptionDetail initial={{ ...detail, title: null }} catalogue={[]} aiConsentState="current" />);
    const untitledHeading = screen.getByRole("heading", {
      level: 1,
      name: "Job description: Untitled job",
    });
    expect(untitledHeading.className).not.toContain("sr-only");
    expect(screen.queryByLabelText("Name")).toBeNull();

    fireEvent.change(screen.getByLabelText("Job description text"), {
      target: { value: "Build APIs and jobs" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Save description text" }));

    await waitFor(() =>
      expect(
        screen.getByRole("heading", { level: 1, name: "Job description: Backend Engineer" }),
      ).toBeTruthy(),
    );
  });

  it("skill_row_offers_catalogue_select", () => {
    render(<JobDescriptionDetail initial={completed} catalogue={catalogue} aiConsentState="current" />);

    const select = screen.getByLabelText("Skill 1 catalogue") as HTMLSelectElement;

    expect(Array.from(select.options).map((option) => option.text)).toEqual([
      "No catalogue skill",
      "Entity Framework Core",
    ]);
  });

  it("lists_every_analysis_field", () => {
    render(<JobDescriptionDetail initial={completed} catalogue={catalogue} aiConsentState="current" />);

    expect(screen.getByLabelText("Title")).toBeTruthy();
    expect(screen.getByLabelText("Company")).toBeTruthy();
    expect(screen.getByLabelText("Summary")).toBeTruthy();
    expect(screen.getByLabelText("Seniority")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Add responsibility" })).toBeTruthy();
  });

  it("deletes_the_document_after_confirmation_and_returns_to_the_list", async () => {
    apiFetchMock.mockResolvedValue(undefined);

    render(<JobDescriptionDetail initial={detail} catalogue={[]} aiConsentState="current" />);

    fireEvent.click(screen.getByRole("button", { name: "Delete this job description" }));
    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText("Delete this job description?")).toBeTruthy();
    expect(
      within(dialog).getByText(
        "This deletes the job description, its versions and its interview dates. The records of those dates (result, notes, questions and answers) and the practice drills made from them, with their feedback, are deleted too. This can't be undone.",
      ),
    ).toBeTruthy();
    fireEvent.click(within(dialog).getByRole("button", { name: "Cancel" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(apiFetchMock).not.toHaveBeenCalled();
    expect(push).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: "Delete this job description" }));
    const confirmed = await screen.findByRole("dialog");
    fireEvent.click(within(confirmed).getByRole("button", { name: "Delete job description" }));

    await waitFor(() => expect(push).toHaveBeenCalledWith("/job-descriptions"));
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/job-descriptions/job-1", {
      method: "DELETE",
    });
  });

  it("renders_prep_brief_panel_after_analysis_card_with_job_inputs", async () => {
    apiFetchMock.mockRejectedValueOnce(
      new ApiError(404, "Prep brief not found.", "PREP_BRIEF_NOT_FOUND"),
    );
    render(
      <JobDescriptionDetail
        initial={completed}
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

    expect(
      await screen.findByText("No prep brief yet. Generate one for this job description."),
    ).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/job-descriptions/job-1/prep-brief?careerProfileKey=dotnet-backend-engineer&resumeVersionId=resume-version-1&optional=true",
    );
    const analysisHeading = screen.getByRole("heading", { name: "Analysis" });
    const prepHeading = screen.getByRole("heading", { name: "Prep brief" });
    expect(
      analysisHeading.compareDocumentPosition(prepHeading) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();

    fireEvent.change(screen.getByLabelText("Job description text"), {
      target: { value: "Unsaved changed text" },
    });
    expect(
      screen.getByText("Save or discard the job description text before generating a prep brief."),
    ).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
  });

  it("shows_no_profile_panel_message_without_profiles", () => {
    render(<JobDescriptionDetail initial={completed} catalogue={[]} aiConsentState="current" />);

    expect(
      screen.getByText("No active Career Profile is available to generate a prep brief."),
    ).toBeTruthy();
    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it("opens_a_legacy_analysis_shape_and_saves_the_normalized_shape", async () => {
    const legacy: Detail = {
      ...detail,
      latestVersion: {
        ...detail.latestVersion,
        analysisStatus: "completed",
        analysis: {
          summary: "Legacy summary",
          seniority: "staff",
          skills: ["ASP.NET Core", "EF Core", "PostgreSQL"],
          responsibilities: ["Design REST APIs"],
        } as unknown as Detail["latestVersion"]["analysis"],
      },
    };
    apiFetchMock.mockResolvedValueOnce({
      ...legacy,
      latestVersion: {
        ...legacy.latestVersion,
        analysis: {
          title: "Backend Engineer",
          company: "Acme",
          summary: "Updated summary",
          seniority: "unknown",
          requiredSkills: [
            { name: "ASP.NET Core", skillKey: null },
            { name: "EF Core", skillKey: null },
            { name: "PostgreSQL", skillKey: null },
          ],
          niceToHaveSkills: [],
          responsibilities: ["Design REST APIs"],
        },
      },
    });

    render(<JobDescriptionDetail initial={legacy} catalogue={[]} aiConsentState="current" />);

    expect((screen.getByLabelText("Title") as HTMLInputElement).value).toBe("Backend Engineer");
    expect((screen.getByLabelText("Company") as HTMLInputElement).value).toBe("Acme");
    expect((screen.getByLabelText("Summary") as HTMLTextAreaElement).value).toBe("Legacy summary");
    expect((screen.getByLabelText("Seniority") as HTMLSelectElement).value).toBe("unknown");
    expect((screen.getByLabelText("Required skill 1") as HTMLInputElement).value).toBe(
      "ASP.NET Core",
    );
    expect((screen.getByLabelText("Required skill 2") as HTMLInputElement).value).toBe("EF Core");
    expect((screen.getByLabelText("Required skill 3") as HTMLInputElement).value).toBe(
      "PostgreSQL",
    );
    expect((screen.getByLabelText("Responsibility 1") as HTMLInputElement).value).toBe(
      "Design REST APIs",
    );
    expect(screen.queryByText("Something went wrong")).toBeNull();

    fireEvent.change(screen.getByLabelText("Summary"), {
      target: { value: "Updated summary" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Save analysis" }));

    await waitFor(() => expect(apiFetchMock).toHaveBeenCalledTimes(1));
    const [path, init] = apiFetchMock.mock.calls[0]!;
    expect(path).toBe("/api/v1/job-descriptions/job-1/versions/version-1/analysis");
    expect(init).toMatchObject({ method: "PUT" });
    expect(JSON.parse(String(init?.body))).toEqual({
      title: "Backend Engineer",
      company: "Acme",
      summary: "Updated summary",
      seniority: "unknown",
      requiredSkills: [
        { name: "ASP.NET Core", skillKey: null },
        { name: "EF Core", skillKey: null },
        { name: "PostgreSQL", skillKey: null },
      ],
      niceToHaveSkills: [],
      responsibilities: ["Design REST APIs"],
    });
  });
});
