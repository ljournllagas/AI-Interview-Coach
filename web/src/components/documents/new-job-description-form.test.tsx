// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";

import { NewJobDescriptionForm } from "./new-job-description-form";

const push = vi.fn();

vi.mock("next/navigation", () => ({ useRouter: () => ({ push, refresh: vi.fn() }) }));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

const detail = {
  id: "job-9",
  title: null,
  company: null,
  status: "active",
  latestVersion: {
    id: "version-1",
    versionNumber: 1,
    text: "Text",
    analysis: null,
    analysisStatus: "pending",
    analysisEdited: false,
    used: false,
    updatedAt: "2026-12-12T00:00:00Z",
  },
};

beforeEach(() => {
  apiFetchMock.mockReset();
  push.mockReset();
  sessionStorage.clear();
});

afterEach(cleanup);

describe("NewJobDescriptionForm", () => {
  it("names_a_saved_record_through_the_update_it_lands_with", async () => {
    apiFetchMock.mockResolvedValue(detail);

    render(<NewJobDescriptionForm account="ada@example.com" />);
    fireEvent.change(screen.getByLabelText("Name"), {
      target: { value: "Senior .NET Engineer" },
    });
    fireEvent.change(screen.getByLabelText("Job description text"), {
      target: { value: "We need a .NET engineer" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Save & analyse" }));

    await waitFor(() => expect(push).toHaveBeenCalledWith("/job-descriptions/job-9"));
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/job-descriptions/job-9",
      expect.objectContaining({
        method: "PUT",
        body: JSON.stringify({ title: "Senior .NET Engineer" }),
      }),
    );
  });

  it("shows_character_count_and_posts_text_then_navigates", async () => {
    apiFetchMock.mockResolvedValue(detail);
    const text = "We need a .NET engineer";

    render(<NewJobDescriptionForm account="ada@example.com" />);
    fireEvent.change(screen.getByLabelText("Job description text"), { target: { value: text } });

    expect(screen.getByText(`${text.length} / 50,000`)).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Save & analyse" }));

    await waitFor(() => expect(push).toHaveBeenCalledWith("/job-descriptions/job-9"));
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/job-descriptions",
      expect.objectContaining({ method: "POST", body: JSON.stringify({ text }) }),
    );
  });

  it("keeps_the_caret_on_the_field_when_the_api_rejects_the_text", async () => {
    apiFetchMock.mockRejectedValue(
      new ApiError(422, "Invalid", undefined, { text: ["Paste between 1 and 50,000 characters."] }),
    );

    render(<NewJobDescriptionForm account="ada@example.com" />);
    const field = screen.getByLabelText("Job description text") as HTMLTextAreaElement;
    fireEvent.change(field, { target: { value: "x" } });

    fireEvent.click(screen.getByRole("button", { name: "Save & analyse" }));

    await waitFor(() => expect(screen.getByRole("alert").textContent).toContain("Paste between"));
    expect(document.activeElement).toBe(field);
  });

  it("busy_button_disabled_while_submitting", async () => {
    apiFetchMock.mockImplementation(() => new Promise<never>(() => {}));

    render(<NewJobDescriptionForm account="ada@example.com" />);
    fireEvent.change(screen.getByLabelText("Job description text"), { target: { value: "Text" } });
    fireEvent.click(screen.getByRole("button", { name: "Save & analyse" }));

    const button = await screen.findByRole("button", { name: "Saving…" });
    expect((button as HTMLButtonElement).disabled).toBe(true);

    fireEvent.click(button);
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
  });

  it("names_the_consent_step_when_ai_features_are_off", () => {
    render(<NewJobDescriptionForm account="ada@example.com" aiConsentCurrent={false} />);

    expect(screen.getByText(/uses your AI budget/)).toBeTruthy();
    expect(screen.getByRole("button", { name: "Save & set up AI consent" })).toBeTruthy();
  });

  it("keeps_pasted_text_in_a_draft_when_the_form_is_left", () => {
    const first = render(<NewJobDescriptionForm account="ada@example.com" />);
    fireEvent.change(screen.getByLabelText("Job description text"), {
      target: { value: "Pasted text that must survive" },
    });
    first.unmount();

    render(<NewJobDescriptionForm account="ada@example.com" />);

    expect(
      (screen.getByLabelText("Job description text") as HTMLTextAreaElement).value,
    ).toBe("Pasted text that must survive");
  });

  it("does_not_show_the_draft_of_another_account", () => {
    const first = render(<NewJobDescriptionForm account="ada@example.com" />);
    fireEvent.change(screen.getByLabelText("Job description text"), {
      target: { value: "Text of the first account" },
    });
    first.unmount();

    render(<NewJobDescriptionForm account="grace@example.com" />);

    expect((screen.getByLabelText("Job description text") as HTMLTextAreaElement).value).toBe("");
  });

  it("shows_server_validation_message", async () => {
    apiFetchMock.mockRejectedValue(
      new ApiError(400, "One or more validation errors occurred.", undefined, {
        text: ["Paste between 1 and 50,000 characters."],
      }),
    );

    render(<NewJobDescriptionForm account="ada@example.com" />);
    fireEvent.click(screen.getByRole("button", { name: "Save & analyse" }));

    await waitFor(() =>
      expect(screen.getByText("Paste between 1 and 50,000 characters.")).toBeTruthy(),
    );
    expect(push).not.toHaveBeenCalled();

    const field = screen.getByLabelText("Job description text");
    expect(field.getAttribute("aria-invalid")).toBe("true");
    expect(field.getAttribute("aria-required")).toBe("true");
    expect(field.getAttribute("aria-describedby")).toBe("job-description-text-error");
    expect(document.getElementById("job-description-text-error")?.getAttribute("role")).toBe(
      "alert",
    );
  });

  it("marks_the_job_description_as_required_before_any_submit", () => {
    render(<NewJobDescriptionForm account="ada@example.com" />);

    expect(screen.getByText("Required")).toBeTruthy();
    expect(screen.getByLabelText("Job description text").getAttribute("aria-required")).toBe(
      "true",
    );
  });
});

