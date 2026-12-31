// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch, getBootstrap } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";

import { AiAccessProvider } from "@/components/ai/ai-access-provider";

import { AnalysisPanel } from "./analysis-panel";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn(), getBootstrap: vi.fn(async () => ({ budget: { remainingPhp: 500 } })) }));

const apiFetchMock = vi.mocked(apiFetch);

const path = "/api/v1/job-descriptions/job-1";

const version = {
  id: "version-1",
  analysis: { summary: "Old summary" } as unknown,
  analysisStatus: "completed" as const,
  analysisEdited: false,
};

const detail = {
  id: "job-1",
  title: "Backend Engineer",
  company: null,
  status: "active",
  latestVersion: {
    id: "version-1",
    versionNumber: 1,
    text: "Build APIs",
    analysis: { summary: "New summary" },
    analysisStatus: "completed",
    analysisEdited: false,
    used: false,
    updatedAt: "2026-12-12T00:00:00Z",
  },
};

function renderForm(analysis: unknown, onChange: (next: unknown) => void) {
  const summary = (analysis as { summary: string }).summary;

  return (
    <input
      aria-label="Summary"
      value={summary}
      onChange={(event) => onChange({ ...(analysis as object), summary: event.target.value })}
    />
  );
}

beforeEach(() => {
  apiFetchMock.mockReset();
});

afterEach(cleanup);

describe("AnalysisPanel", () => {
  it("completed_shows_the_form_with_save_and_reanalyse", () => {
    render(
      <AnalysisPanel
        documentPath={path}
        version={version}
        textAvailable
        consentCurrent={false}
        renderForm={renderForm}
        onUpdated={vi.fn()}
      />,
    );

    expect(screen.getByLabelText("Summary")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Save analysis" })).toBeTruthy();
    expect(screen.getByRole("button", { name: "Re-analyse" })).toBeTruthy();
  });

  it("marks_unsaved_edits_and_only_enables_save_when_changed", () => {
    render(
      <AnalysisPanel
        documentPath={path}
        version={version}
        textAvailable
        consentCurrent={false}
        renderForm={renderForm}
        onUpdated={vi.fn()}
      />,
    );

    expect(screen.getByRole("button", { name: "Save analysis" })).toHaveProperty("disabled", true);
    expect(screen.queryByText("Unsaved changes")).toBeNull();

    fireEvent.change(screen.getByLabelText("Summary"), { target: { value: "Edited summary" } });

    expect(screen.getByText("Unsaved changes")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Save analysis" })).toHaveProperty("disabled", false);
  });

  it("failed_names_the_cause_and_reassures_that_the_text_is_saved", async () => {
    render(
      <AnalysisPanel
        documentPath={path}
        version={{ ...version, analysisStatus: "failed" as const, analysis: null }}
        textAvailable
        consentCurrent={false}
        renderForm={renderForm}
        onUpdated={vi.fn()}
      />,
    );

    expect(await screen.findByText(/AI features are off/)).toBeTruthy();
    expect(screen.getByText("Your text is saved; only the analysis is missing.")).toBeTruthy();
    expect(screen.getByRole("link", { name: "Open AI consent settings" }).getAttribute("href")).toBe(
      "/settings#privacy",
    );
  });

  it("names_the_budget_when_consent_is_on_and_the_month_is_spent", async () => {
    vi.mocked(getBootstrap).mockResolvedValue({ budget: { remainingPhp: 0 } } as never);

    render(
      <AnalysisPanel
        documentPath={path}
        version={{ ...version, analysisStatus: "failed" as const, analysis: null }}
        textAvailable
        consentCurrent
        renderForm={renderForm}
        onUpdated={vi.fn()}
      />,
    );

    expect(await screen.findByText(/AI budget is used up/)).toBeTruthy();
    expect(screen.getByRole("link", { name: "Open AI budget settings" }).getAttribute("href")).toBe(
      "/settings#ai-budget",
    );
  });

  it("names_the_missing_key_instead_of_a_temporary_fault", () => {
    render(
      <AiAccessProvider
        initialAiAccess={{
          keyState: "missing",
          keySource: "none",
          maskedKey: null,
          tier: null,
          limitedMode: true,
          aiAvailable: false,
        }}
        initialAiConsentState="current"
      >
        <AnalysisPanel
          documentPath={path}
          version={{ ...version, analysisStatus: "failed" as const, analysis: null }}
          textAvailable
          consentCurrent
          renderForm={renderForm}
          onUpdated={vi.fn()}
        />
      </AiAccessProvider>,
    );

    expect(screen.getByText(/can.t run without a working Gemini API key/)).toBeTruthy();
    expect(screen.queryByText(/usually temporary/)).toBeNull();
  });

  it("a_retry_that_stays_failed_says_so_instead_of_going_silent", async () => {
    apiFetchMock.mockResolvedValue({
      ...detail,
      latestVersion: { ...detail.latestVersion, analysisStatus: "failed", analysis: null },
    });

    render(
      <AnalysisPanel
        documentPath={path}
        version={{ ...version, analysisStatus: "failed" as const, analysis: null }}
        textAvailable
        consentCurrent
        renderForm={renderForm}
        onUpdated={vi.fn()}
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Retry" }));

    expect((await screen.findByRole("alert")).textContent).toBe(
      "Analysis still failed. Your text is saved; try again later.",
    );
  });

  it("failed_shows_message_and_retry_uses_the_cache", async () => {
    apiFetchMock.mockResolvedValue(detail);

    render(
      <AnalysisPanel
        documentPath={path}
        version={{ ...version, analysisStatus: "failed" as const, analysis: null }}
        textAvailable
        consentCurrent={false}
        renderForm={renderForm}
        onUpdated={vi.fn()}
      />,
    );

    expect(screen.getByText("Analysis failed.")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(
        `${path}/analyze`,
        expect.objectContaining({ method: "POST", body: JSON.stringify({ force: false }) }),
      ),
    );
  });

  it("a_failed_retry_shows_a_visible_reason_to_retry", async () => {
    apiFetchMock.mockRejectedValue(new ApiError(500, "Request failed with status 500"));

    render(
      <AnalysisPanel
        documentPath={path}
        version={{ ...version, analysisStatus: "failed" as const, analysis: null }}
        textAvailable
        consentCurrent={false}
        renderForm={renderForm}
        onUpdated={vi.fn()}
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Retry" }));

    expect((await screen.findByRole("alert")).textContent).toBe("Analysis failed. Try again.");
  });

  it("consent_required_points_at_settings_and_demotes_retry", () => {
    render(
      <AnalysisPanel
        documentPath={path}
        version={{ ...version, analysisStatus: "consent_required" as const, analysis: null }}
        textAvailable
        consentCurrent={false}
        renderForm={renderForm}
        onUpdated={vi.fn()}
      />,
    );

    // The reachable action leads the page; retry cannot succeed without consent.
    const settings = screen.getByRole("link", { name: "Open Settings to turn on AI" });
    expect(settings.getAttribute("href")).toBe("/settings#privacy");
    expect(settings.className).toContain("bg-primary");
    expect(screen.getByRole("button", { name: "Retry" }).className).toContain("border-border");
  });

  it("consent_current_promotes_analyse_and_drops_the_settings_loop", async () => {
    apiFetchMock.mockResolvedValue(detail);

    render(
      <AnalysisPanel
        documentPath={path}
        version={{ ...version, analysisStatus: "consent_required" as const, analysis: null }}
        textAvailable
        consentCurrent
        renderForm={renderForm}
        onUpdated={vi.fn()}
      />,
    );

    expect(screen.queryByRole("link", { name: "Open Settings to turn on AI" })).toBeNull();
    expect(screen.getByText(/uses your AI budget/i)).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Analyse now" }));

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(`${path}/analyze`, expect.anything()),
    );
  });

  it("pending_with_text_offers_retry", () => {
    render(
      <AnalysisPanel
        documentPath={path}
        version={{ ...version, analysisStatus: "pending" as const, analysis: null }}
        textAvailable
        consentCurrent={false}
        renderForm={renderForm}
        onUpdated={vi.fn()}
      />,
    );

    expect(screen.getByText("Analysis didn't finish.")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Retry" })).toBeTruthy();
  });

  it("pending_without_text_renders_nothing", () => {
    const { container } = render(
      <AnalysisPanel
        documentPath={path}
        version={{ ...version, analysisStatus: "pending" as const, analysis: null }}
        textAvailable={false}
        consentCurrent={false}
        renderForm={renderForm}
        onUpdated={vi.fn()}
      />,
    );

    expect(container.innerHTML).toBe("");
  });

  it("save_puts_analysis_to_version_path", async () => {
    apiFetchMock.mockResolvedValue(detail);
    const onUpdated = vi.fn();

    render(
      <AnalysisPanel
        documentPath={path}
        version={version}
        textAvailable
        consentCurrent={false}
        renderForm={renderForm}
        onUpdated={onUpdated}
      />,
    );

    fireEvent.change(screen.getByLabelText("Summary"), { target: { value: "New summary" } });
    fireEvent.click(screen.getByRole("button", { name: "Save analysis" }));

    await waitFor(() => expect(onUpdated).toHaveBeenCalledWith(detail));
    expect(apiFetchMock).toHaveBeenCalledWith(
      `${path}/versions/version-1/analysis`,
      expect.objectContaining({ method: "PUT" }),
    );
    const body = JSON.parse(apiFetchMock.mock.calls[0][1]!.body as string);
    expect(body).toEqual({ summary: "New summary" });
  });

  it("save_failure_shows_the_field_error", async () => {
    apiFetchMock.mockRejectedValue(
      new ApiError(400, "One or more validation errors occurred.", undefined, {
        "/summary": ["This value isn't valid."],
      }),
    );

    render(
      <AnalysisPanel
        documentPath={path}
        version={version}
        textAvailable
        consentCurrent={false}
        renderForm={renderForm}
        onUpdated={vi.fn()}
      />,
    );

    fireEvent.change(screen.getByLabelText("Summary"), { target: { value: "Edited summary" } });
    fireEvent.click(screen.getByRole("button", { name: "Save analysis" }));

    await waitFor(() =>
      expect(screen.getByText("Couldn't save the analysis. This value isn't valid.")).toBeTruthy(),
    );
  });

  it("reanalyse_confirms_when_edited", async () => {
    apiFetchMock.mockResolvedValue(detail);

    render(
      <AnalysisPanel
        documentPath={path}
        version={{ ...version, analysisEdited: true }}
        textAvailable
        consentCurrent={false}
        renderForm={renderForm}
        onUpdated={vi.fn()}
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Re-analyse" }));

    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText("This replaces your edits and uses AI budget. Re-analysis is not instant.")).toBeTruthy();
    fireEvent.click(within(dialog).getByRole("button", { name: "Cancel" }));
    expect(apiFetchMock).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: "Re-analyse" }));

    const confirmed = await screen.findByRole("dialog");
    fireEvent.click(within(confirmed).getByRole("button", { name: "Re-analyse" }));

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(
        `${path}/analyze`,
        expect.objectContaining({ method: "POST", body: JSON.stringify({ force: true }) }),
      ),
    );
  });

  it("reanalyse_without_edits_posts_without_confirm", async () => {
    apiFetchMock.mockResolvedValue(detail);

    render(
      <AnalysisPanel
        documentPath={path}
        version={version}
        textAvailable
        consentCurrent={false}
        renderForm={renderForm}
        onUpdated={vi.fn()}
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Re-analyse" }));

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith(
        `${path}/analyze`,
        expect.objectContaining({ method: "POST", body: JSON.stringify({ force: true }) }),
      ),
    );
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("uses the compact limited-mode notice on its call sites", () => {
    const missingKey = {
      keyState: "missing" as const,
      keySource: "none" as const,
      maskedKey: null,
      tier: null,
      limitedMode: true,
      aiAvailable: false,
    };
    const { container, unmount } = render(
      <AiAccessProvider initialAiAccess={missingKey} initialAiConsentState="current">
        <AnalysisPanel
          documentPath={path}
          version={version}
          textAvailable
          consentCurrent={false}
          renderForm={renderForm}
          onUpdated={vi.fn()}
        />
      </AiAccessProvider>,
    );

    const completedNotice = container.querySelector('[data-feature="analysis"]') as HTMLElement;
    expect(completedNotice).toBeTruthy();
    expect(completedNotice.className).toContain("items-start");
    expect(completedNotice.className).not.toContain("flex-col");
    expect(completedNotice.querySelectorAll("p")).toHaveLength(1);
    expect(completedNotice.textContent).toContain("AI features need your own Gemini API key.");
    expect(within(completedNotice).getAllByRole("link")).toHaveLength(1);
    expect(
      within(completedNotice).getByRole("link", { name: "Add Gemini API key" }).getAttribute("href"),
    ).toBe("/settings#gemini-key");
    unmount();

    const consent = render(
      <AiAccessProvider initialAiAccess={missingKey} initialAiConsentState="current">
        <AnalysisPanel
          documentPath={path}
          version={{ ...version, analysisStatus: "consent_required" as const, analysis: null }}
          textAvailable
          consentCurrent
          renderForm={renderForm}
          onUpdated={vi.fn()}
        />
      </AiAccessProvider>,
    );
    const consentNotice = consent.container.querySelector(
      '[data-feature="analysis"]',
    ) as HTMLElement;
    expect(consentNotice).toBeTruthy();
    expect(consentNotice.querySelectorAll("p")).toHaveLength(1);
    expect(within(consentNotice).getByRole("link", { name: "Add Gemini API key" })).toBeTruthy();
    expect(
      screen.getByText("Analysis sends this text to Google Gemini and uses your AI budget.").className,
    ).toContain("text-sm");
  });

  it("failed_reanalyse_keeps_existing_analysis_and_shows_message", async () => {
    apiFetchMock.mockRejectedValue(new ApiError(503, "The AI provider is unavailable."));

    render(
      <AnalysisPanel
        documentPath={path}
        version={version}
        textAvailable
        consentCurrent={false}
        renderForm={renderForm}
        onUpdated={vi.fn()}
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Re-analyse" }));

    await waitFor(() =>
      expect(
        screen.getByText("Re-analysis failed. Your current analysis is unchanged."),
      ).toBeTruthy(),
    );
    expect((screen.getByLabelText("Summary") as HTMLInputElement).value).toBe("Old summary");
  });
});
