// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { UnsavedChangesGuard } from "@/components/app-shell/unsaved-changes-guard";
import { apiFetch } from "@/lib/api/client";
import type { ResumeAnalysis, ResumeDetail as Detail } from "@/lib/documents/types";
import { hasUnsavedChanges } from "@/lib/use-unsaved-changes";

import { ResumeDetail } from "./resume-detail";

const push = vi.fn();

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push, refresh: vi.fn() }),
  usePathname: () => "/resumes/resume-1",
}));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn(), getBootstrap: vi.fn(async () => ({ budget: { remainingPhp: 500 } })) }));

const apiFetchMock = vi.mocked(apiFetch);

const analysis: ResumeAnalysis = {
  summary: "Backend engineer",
  senioritySignal: "senior",
  yearsOfExperience: 5,
  skills: [],
  roles: [
    {
      title: "Developer",
      company: "Acme",
      startDate: "2020",
      endDate: null,
      highlights: [],
    },
  ],
};

const completed: Detail = {
  id: "resume-1",
  displayName: "My resume",
  status: "active",
  latestVersion: {
    id: "version-1",
    versionNumber: 1,
    originalFileName: "cv.pdf",
    contentType: "application/pdf",
    fileSizeBytes: 100,
    extractionStatus: "completed",
    extractionError: null,
    extractedText: "Old text",
    analysis,
    analysisStatus: "completed",
    analysisEdited: false,
    used: false,
    updatedAt: "2026-12-12T00:00:00Z",
  },
};

function failed(error: string): Detail {
  return {
    ...completed,
    latestVersion: {
      ...completed.latestVersion,
      extractionStatus: "failed",
      extractionError: error,
      extractedText: null,
      analysis: null,
      analysisStatus: "pending",
    },
  };
}

beforeEach(() => {
  apiFetchMock.mockReset();
  push.mockReset();
});

afterEach(cleanup);

describe("ResumeDetail", () => {
  it.each([
    ["NO_TEXT", "We couldn't find any text in this file. Scanned PDFs aren't supported."],
    ["TOO_LONG", "This resume is too long (over 50 pages or 50,000 characters of text)."],
    ["UNREADABLE", "We couldn't read this file."],
  ])("failed_extraction_shows_R8_message_and_upload_new_file (%s)", (code, message) => {
    render(<ResumeDetail initial={failed(code)} catalogue={[]} aiConsentState="current" />);

    expect(screen.getByText(message)).toBeTruthy();
    expect(screen.getByLabelText("Upload a new file")).toBeTruthy();
  });

  it("failed_extraction_shows_no_analysis_panel", () => {
    render(<ResumeDetail initial={failed("NO_TEXT")} catalogue={[]} aiConsentState="current" />);

    expect(screen.queryByLabelText("Summary")).toBeNull();
    expect(screen.queryByRole("button", { name: "Retry" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Re-analyse" })).toBeNull();
  });

  it("completed_extraction_text_is_editable_and_saves", async () => {
    apiFetchMock.mockResolvedValue({
      ...completed,
      latestVersion: { ...completed.latestVersion, extractedText: "New text" },
    });

    render(<ResumeDetail initial={completed} catalogue={[]} aiConsentState="current" />);

    const textarea = screen.getByLabelText("Resume text") as HTMLTextAreaElement;
    expect(textarea.value).toBe("Old text");

    fireEvent.change(textarea, { target: { value: "New text" } });
    fireEvent.click(screen.getByRole("button", { name: "Save extracted text" }));

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(
        "/api/v1/resumes/resume-1/versions/version-1/extracted-text",
        expect.objectContaining({ method: "PUT", body: JSON.stringify({ text: "New text" }) }),
      ),
    );
    await waitFor(() =>
      expect((screen.getByLabelText("Resume text") as HTMLTextAreaElement).value).toBe("New text"),
    );
  });

  it("dirty_extracted_text_triggers_leave_confirmation_on_in_app_navigation", async () => {
    render(
      <>
        <UnsavedChangesGuard />
        <ResumeDetail initial={completed} catalogue={[]} aiConsentState="current" />
      </>,
    );
    expect(hasUnsavedChanges()).toBe(false);

    fireEvent.change(screen.getByLabelText("Resume text"), { target: { value: "Unsaved edit" } });
    expect(hasUnsavedChanges()).toBe(true);

    fireEvent.click(screen.getByRole("link", { name: "← Resume" }));
    expect(await screen.findByText("Leave without saving?")).toBeTruthy();
  });

  it("renders a visible H1 for the resume name and supports Escape cancel and Enter save", async () => {
    const onSaveResponse = { ...completed, displayName: "Renamed resume" };
    apiFetchMock.mockResolvedValue(onSaveResponse);
    render(<ResumeDetail initial={completed} catalogue={[]} aiConsentState="current" />);

    const heading = screen.getByRole("heading", { level: 1, name: "Resume: My resume" });
    expect(heading.className).not.toContain("sr-only");
    expect(heading.textContent).toBe("Resume: My resume");
    expect(screen.getAllByRole("heading", { level: 1 })).toHaveLength(1);

    fireEvent.click(screen.getByRole("button", { name: "Edit title" }));
    const field = screen.getByRole("textbox", { name: "Name" });
    expect(document.activeElement).toBe(field);
    fireEvent.change(field, { target: { value: "Discarded" } });
    fireEvent.keyDown(field, { key: "Escape" });
    expect(screen.getByRole("heading", { level: 1, name: "Resume: My resume" })).toBeTruthy();
    expect(document.activeElement).toBe(screen.getByRole("button", { name: "Edit title" }));
    expect(apiFetchMock).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: "Edit title" }));
    const secondField = screen.getByRole("textbox", { name: "Name" });
    fireEvent.change(secondField, { target: { value: "  Renamed resume  " } });
    fireEvent.keyDown(secondField, { key: "Enter" });
    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(
        "/api/v1/resumes/resume-1",
        expect.objectContaining({
          method: "PUT",
          body: JSON.stringify({ displayName: "Renamed resume" }),
        }),
      ),
    );
    expect(
      await screen.findByRole("heading", { level: 1, name: "Resume: Renamed resume" }),
    ).toBeTruthy();
  });

  it("offers_upload_new_version", () => {
    render(<ResumeDetail initial={completed} catalogue={[]} aiConsentState="current" />);

    expect(screen.getByLabelText("Upload new version")).toBeTruthy();
  });

  it("resume_form_edits_years_and_roles", async () => {
    apiFetchMock.mockResolvedValue(completed);

    render(<ResumeDetail initial={completed} catalogue={[]} aiConsentState="current" />);

    fireEvent.change(screen.getByLabelText("Years of experience"), { target: { value: "" } });

    for (let index = 0; index < 5; index += 1) {
      fireEvent.click(screen.getByRole("button", { name: "Add highlight" }));
    }

    expect(screen.queryByRole("button", { name: "Add highlight" })).toBeNull();
    expect(screen.getAllByLabelText(/^Highlight \d+$/)).toHaveLength(5);

    fireEvent.click(screen.getByRole("button", { name: "Save analysis" }));

    await waitFor(() =>
      expect(
        JSON.parse(String(apiFetchMock.mock.calls.at(-1)?.[1]?.body)).yearsOfExperience,
      ).toBeNull(),
    );
    expect(
      JSON.parse(String(apiFetchMock.mock.calls.at(-1)?.[1]?.body)).roles[0].highlights,
    ).toHaveLength(5);
  });

  it("deletes_the_resume_after_confirmation_and_returns_to_the_list", async () => {
    apiFetchMock.mockResolvedValue(undefined);

    render(<ResumeDetail initial={completed} catalogue={[]} aiConsentState="current" />);

    fireEvent.click(screen.getByRole("button", { name: "Delete this resume" }));
    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText("Delete this resume?")).toBeTruthy();
    fireEvent.click(within(dialog).getByRole("button", { name: "Delete resume" }));

    await waitFor(() => expect(push).toHaveBeenCalledWith("/resumes"));
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/resumes/resume-1", { method: "DELETE" });
  });
});
