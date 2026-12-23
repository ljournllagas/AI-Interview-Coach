// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { AiAccessProvider } from "@/components/ai/ai-access-provider";
import { apiFetch, getBootstrap, invalidateBootstrap, type AiAccess, type Bootstrap } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type { ExplainerResult, ExplainerSection } from "@/lib/explainer/types";

import { GroundedExplainer } from "./grounded-explainer";

vi.mock("@/lib/api/client", () => ({
  apiFetch: vi.fn(),
  getBootstrap: vi.fn(),
  invalidateBootstrap: vi.fn(),
}));

const apiFetchMock = vi.mocked(apiFetch);
const getBootstrapMock = vi.mocked(getBootstrap);
const invalidateBootstrapMock = vi.mocked(invalidateBootstrap);

const availableAccess: AiAccess = {
  keyState: "active",
  keySource: "personal",
  maskedKey: null,
  tier: "unknown",
  limitedMode: false,
  aiAvailable: true,
};

const missingKey: AiAccess = {
  keyState: "missing",
  keySource: "none",
  maskedKey: null,
  tier: null,
  limitedMode: true,
  aiAvailable: false,
};

const helperCopy =
  "Uses your Gemini API key and monthly AI budget. The selected content and your chosen explanation type are sent to Gemini only when you choose one. Explanations are not saved.";

function result(overrides: Partial<ExplainerResult> = {}): ExplainerResult {
  return {
    mode: "simpler",
    explanation: "A plain explanation.",
    citations: [{ kind: "lesson", sourceId: "lesson:1", label: "Lesson 1: Title" }],
    ...overrides,
  };
}

function deferred<T>() {
  let resolve!: (value: T) => void;
  let reject!: (reason?: unknown) => void;
  const promise = new Promise<T>((res, rej) => {
    resolve = res;
    reject = rej;
  });
  return { promise, resolve, reject };
}

function renderExplainer({
  sourceLabel = "Lesson 1: Title",
  sections,
  request = vi.fn(async () => result()),
  aiAccess = availableAccess,
  consent = "current" as const,
}: {
  sourceLabel?: string;
  sections?: ExplainerSection[];
  request?: (input: { mode: "simpler" | "example" | "why"; sectionIndex: number | null }) => Promise<ExplainerResult>;
  aiAccess?: AiAccess;
  consent?: "never" | "current" | "outdated" | "withdrawn";
} = {}) {
  const utils = render(
    <AiAccessProvider initialAiAccess={aiAccess} initialAiConsentState={consent}>
      <GroundedExplainer sourceLabel={sourceLabel} sections={sections} request={request} />
    </AiAccessProvider>,
  );
  return { ...utils, request };
}

function modeButton(label: string, sourceLabel = "Lesson 1: Title") {
  return screen.getByRole("button", { name: `${label} for ${sourceLabel}` });
}

beforeEach(() => {
  apiFetchMock.mockReset();
  getBootstrapMock.mockReset();
  invalidateBootstrapMock.mockReset();
  getBootstrapMock.mockResolvedValue({
    aiConsentState: "current",
    aiAccess: availableAccess,
  } as unknown as Bootstrap);
});

afterEach(() => {
  cleanup();
});

describe("GroundedExplainer", () => {
  it("renders the exact labels, helper copy, ids and no heading levels", () => {
    const { container, request } = renderExplainer();

    const section = container.querySelector('section[aria-label="Explain this"]');
    expect(section).not.toBeNull();
    expect(section!.className).toContain("min-w-0");
    expect(within(section as HTMLElement).getByText("Explain this")).toBeTruthy();
    const helper = within(section as HTMLElement).getByText(helperCopy);
    expect(helper.id).toBeTruthy();
    expect(helper.className).toContain("text-sm");

    for (const label of ["Explain this simply", "Give another example", "Why does this matter?"]) {
      const button = modeButton(label);
      expect(button.getAttribute("type")).toBe("button");
      expect(button.className).toContain("min-h-11");
      expect(button.getAttribute("aria-describedby")).toBe(helper.id);
      expect(button.textContent).toBe(label);
    }

    const controls = modeButton("Explain this simply").parentElement!;
    expect(controls.className).toContain("flex-wrap");
    expect(container.querySelector("h1,h2,h3,h4,h5,h6")).toBeNull();
    expect(container.querySelector('[data-feature="explainer"]')).toBeNull();
    expect(request).not.toHaveBeenCalled();
    expect(apiFetchMock).not.toHaveBeenCalled();

    const second = renderExplainer();
    const helpers = screen.getAllByText(helperCopy);
    expect(helpers).toHaveLength(2);
    expect(helpers[0].id).not.toBe(helpers[1].id);
    expect(second.request).not.toHaveBeenCalled();
  });

  it("renders an optional lesson section select that clears state without calling AI", async () => {
    expect(screen.queryByLabelText("Lesson section")).toBeNull();
    cleanup();

    const single = renderExplainer({ sections: [{ index: 0, label: "Only" }] });
    expect(within(single.container).queryByLabelText("Lesson section")).toBeNull();
    cleanup();

    const sections = [
      { index: 0, label: "First" },
      { index: 1, label: "Second" },
    ];
    const resolved = result();
    const request = vi.fn(async () => resolved);
    renderExplainer({ sections, request });

    const select = screen.getByLabelText("Lesson section") as HTMLSelectElement;
    expect(select.tagName).toBe("SELECT");
    expect(select.id).toBeTruthy();
    expect(Array.from(select.options).map((option) => option.textContent)).toEqual([
      "Whole lesson",
      "First",
      "Second",
    ]);
    expect(select.value).toBe("");

    fireEvent.change(select, { target: { value: "1" } });
    expect(select.value).toBe("1");
    expect(request).not.toHaveBeenCalled();
    expect(apiFetchMock).not.toHaveBeenCalled();

    fireEvent.click(modeButton("Explain this simply"));
    await waitFor(() =>
      expect(request).toHaveBeenCalledWith({ mode: "simpler", sectionIndex: 1 }),
    );
    await waitFor(() =>
      expect(select.closest("section")!.querySelector('section[aria-label="Explanation"]')).not.toBeNull(),
    );

    fireEvent.change(select, { target: { value: "" } });
    expect(select.value).toBe("");
    expect(select.closest("section")!.querySelector('section[aria-label="Explanation"]')).toBeNull();
    expect(request).toHaveBeenCalledTimes(1);

    fireEvent.click(modeButton("Explain this simply"));
    await waitFor(() =>
      expect(request).toHaveBeenLastCalledWith({ mode: "simpler", sectionIndex: null }),
    );
  });

  it("shows pending status, disables controls, and renders plain-text results", async () => {
    const sections = [
      { index: 0, label: "First" },
      { index: 1, label: "Second" },
    ];
    const pending = deferred<ExplainerResult>();
    const request = vi.fn(() => pending.promise);
    const { container } = renderExplainer({ sections, request });

    fireEvent.click(modeButton("Explain this simply"));
    expect(request).toHaveBeenCalledTimes(1);
    expect(request).toHaveBeenCalledWith({ mode: "simpler", sectionIndex: null });
    expect(screen.getByRole("status").textContent).toBe("Explaining this content.");
    expect(modeButton("Explain this simply").getAttribute("aria-busy")).toBe("true");
    expect(modeButton("Give another example").getAttribute("aria-busy")).toBeNull();
    for (const label of ["Explain this simply", "Give another example", "Why does this matter?"]) {
      expect((modeButton(label) as HTMLButtonElement).disabled).toBe(true);
    }
    expect((screen.getByLabelText("Lesson section") as HTMLSelectElement).disabled).toBe(true);

    fireEvent.click(modeButton("Give another example"));
    expect(request).toHaveBeenCalledTimes(1);

    const explanation = "Line one\n**bold** <script>x</script>";
    await act(async () => {
      pending.resolve(result({ explanation }));
      await pending.promise;
    });

    await waitFor(() =>
      expect(container.querySelector('section[aria-label="Explanation"]')).not.toBeNull(),
    );
    expect(screen.queryByText("Explaining this content.")).toBeNull();
    for (const label of ["Explain this simply", "Give another example", "Why does this matter?"]) {
      expect((modeButton(label) as HTMLButtonElement).disabled).toBe(false);
    }

    const explanationSection = container.querySelector('section[aria-label="Explanation"]')!;
    expect(within(explanationSection as HTMLElement).getByText("Explanation")).toBeTruthy();
    expect(within(explanationSection as HTMLElement).getByText("Citations")).toBeTruthy();
    const explanationP = within(explanationSection as HTMLElement).getByText(/Line one/);
    expect(explanationP.textContent).toBe(explanation);
    expect(explanationP.className).toContain("whitespace-pre-wrap");
    expect(explanationP.className).toContain("break-words");
    expect(explanationSection.querySelector("strong")).toBeNull();
    expect(explanationSection.querySelector("script")).toBeNull();
    expect(explanationSection.querySelector("a")).toBeNull();

    const citations = within(explanationSection as HTMLElement).getByRole("list", {
      name: "Citations for Lesson 1: Title",
    });
    const items = within(citations).getAllByRole("listitem");
    expect(items.map((item) => item.textContent)).toEqual(["Lesson 1: Title"]);
    expect(explanationSection.querySelector("a")).toBeNull();
    expect(
      screen.getByRole("button", { name: "Dismiss explanation for Lesson 1: Title" }),
    ).toBeTruthy();
  });

  it("clears the prior result while pending, replaces it on success, and clears on failure", async () => {
    const request = vi
      .fn()
      .mockResolvedValueOnce(result({ mode: "simpler", explanation: "First." }));
    const { container } = renderExplainer({ request });

    fireEvent.click(modeButton("Explain this simply"));
    await waitFor(() => expect(container.textContent).toContain("First."));

    const secondPending = deferred<ExplainerResult>();
    request.mockReturnValueOnce(secondPending.promise);
    fireEvent.click(modeButton("Give another example"));
    expect(container.querySelector('section[aria-label="Explanation"]')).toBeNull();
    expect(screen.queryByText("First.")).toBeNull();
    await act(async () => {
      secondPending.resolve(result({ mode: "example", explanation: "Second." }));
      await secondPending.promise;
    });
    await waitFor(() => expect(container.textContent).toContain("Second."));

    request.mockRejectedValueOnce(
      new ApiError(502, "The AI provider returned error.", "AI_PROVIDER_ERROR"),
    );
    fireEvent.click(modeButton("Why does this matter?"));
    await waitFor(() => expect(screen.getByRole("alert")).toBeTruthy());
    expect(container.querySelector('section[aria-label="Explanation"]')).toBeNull();
  });

  it("shows error copy, Retry with the same request, and Dismiss in the error state", async () => {
    const first = deferred<ExplainerResult>();
    const second = deferred<ExplainerResult>();
    const request = vi.fn().mockReturnValueOnce(first.promise).mockReturnValueOnce(second.promise);
    const sections = [
      { index: 0, label: "First" },
      { index: 1, label: "Second" },
    ];
    const { container } = renderExplainer({ request, sections });

    fireEvent.change(screen.getByLabelText("Lesson section"), { target: { value: "1" } });
    fireEvent.click(modeButton("Why does this matter?"));
    expect(request).toHaveBeenCalledWith({ mode: "why", sectionIndex: 1 });
    await act(async () => {
      first.reject(new ApiError(502, "The AI provider returned error.", "AI_PROVIDER_ERROR"));
      await first.promise.catch(() => undefined);
    });

    const alert = await screen.findByRole("alert");
    expect(alert.textContent).toBe("The AI provider returned error.");
    const retry = screen.getByRole("button", { name: "Retry explanation for Lesson 1: Title" });
    expect(retry.textContent).toBe("Retry");
    expect(retry.className).toContain("min-h-11");
    expect(
      screen.getByRole("button", { name: "Dismiss explanation for Lesson 1: Title" }),
    ).toBeTruthy();

    fireEvent.click(retry);
    expect(request).toHaveBeenCalledTimes(2);
    expect(request).toHaveBeenLastCalledWith({ mode: "why", sectionIndex: 1 });
    expect(screen.getByRole("status").textContent).toBe("Explaining this content.");
    expect(screen.queryByRole("alert")).toBeNull();
    expect((modeButton("Explain this simply") as HTMLButtonElement).disabled).toBe(true);

    await act(async () => {
      second.resolve(result({ mode: "why", explanation: "Retried." }));
      await second.promise;
    });
    await waitFor(() => expect(container.textContent).toContain("Retried."));
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("maps source-gone and Prep Bank errors", async () => {
    const cases: Array<[unknown, string]> = [
      [new ApiError(404, "Study lesson not found.", "STUDY_LESSON_NOT_FOUND"), "This content is no longer available for an explanation."],
      [new ApiError(404, "Study reference not found.", "STUDY_REFERENCE_DOC_NOT_FOUND"), "This content is no longer available for an explanation."],
      [new ApiError(404, "Career Profile not found.", "CAREER_PROFILE_NOT_FOUND"), "This Prep Bank question is no longer available for an explanation."],
      [
        new ApiError(400, "Validation failed", undefined, { questionId: ["Choose an interview prep question."] }),
        "This Prep Bank question is no longer available for an explanation.",
      ],
      [new Error("boom"), "Couldn't explain this content. Try again."],
    ];

    for (const [error, expected] of cases) {
      cleanup();
      const request = vi.fn().mockRejectedValue(error);
      renderExplainer({ request });
      fireEvent.click(modeButton("Explain this simply"));
      expect((await screen.findByRole("alert")).textContent).toBe(expected);
      expect(getBootstrapMock).not.toHaveBeenCalled();
    }
  });

  it("maps report item gone and field errors", async () => {
    const expected = "This report item is no longer available for an explanation.";
    const cases: Array<[unknown, string]> = [
      [new ApiError(404, "x", "INTERVIEW_NOT_FOUND"), expected],
      [new ApiError(404, "x", "REPORT_NOT_FOUND"), expected],
      [
        new ApiError(400, "x", "VALIDATION_ERROR", { itemIndex: ["Choose a report item."] }),
        expected,
      ],
      [
        new ApiError(400, "x", "VALIDATION_ERROR", { itemKind: ["Choose a report item."] }),
        expected,
      ],
      [
        new ApiError(400, "x", "VALIDATION_ERROR", { dimensionKey: ["Choose a report item."] }),
        expected,
      ],
      [
        new ApiError(400, "x", "VALIDATION_ERROR", { turnId: ["Choose a report item."] }),
        expected,
      ],
    ];

    for (const [error, message] of cases) {
      cleanup();
      const request = vi.fn().mockRejectedValue(error);
      renderExplainer({ request });
      fireEvent.click(modeButton("Explain this simply"));
      expect((await screen.findByRole("alert")).textContent).toBe(message);
      expect(getBootstrapMock).not.toHaveBeenCalled();
    }
  });

  it("uses the coded message and refreshes AI access for key and consent errors", async () => {
    const consentRequest = vi
      .fn()
      .mockRejectedValue(new ApiError(403, "AI consent is required.", "CONSENT_REQUIRED"));
    renderExplainer({ request: consentRequest });
    fireEvent.click(modeButton("Explain this simply"));
    expect((await screen.findByRole("alert")).textContent).toBe("AI consent is required.");
    await waitFor(() => expect(getBootstrapMock).toHaveBeenCalledTimes(1));
    expect(invalidateBootstrapMock).toHaveBeenCalledTimes(1);
    cleanup();

    getBootstrapMock.mockClear();
    invalidateBootstrapMock.mockClear();
    const keyRequest = vi
      .fn()
      .mockRejectedValue(new ApiError(409, "Replace your key.", "GEMINI_KEY_INVALID"));
    renderExplainer({ request: keyRequest });
    fireEvent.click(modeButton("Explain this simply"));
    expect((await screen.findByRole("alert")).textContent).toBe("Replace your key.");
    await waitFor(() => expect(getBootstrapMock).toHaveBeenCalledTimes(1));
    cleanup();

    getBootstrapMock.mockClear();
    const otherRequest = vi
      .fn()
      .mockRejectedValue(new ApiError(502, "The AI provider returned error.", "AI_PROVIDER_ERROR"));
    renderExplainer({ request: otherRequest });
    fireEvent.click(modeButton("Explain this simply"));
    expect((await screen.findByRole("alert")).textContent).toBe("The AI provider returned error.");
    expect(getBootstrapMock).not.toHaveBeenCalled();
  });

  it("clears errors on the next request, a section change, or Dismiss and keeps the selected section", async () => {
    const providerError = new ApiError(502, "The AI provider returned error.", "AI_PROVIDER_ERROR");
    const request = vi
      .fn()
      .mockRejectedValueOnce(providerError)
      .mockResolvedValueOnce(result())
      .mockRejectedValueOnce(providerError)
      .mockRejectedValueOnce(providerError);
    const sections = [
      { index: 0, label: "First" },
      { index: 1, label: "Second" },
    ];
    const { container } = renderExplainer({ request, sections });
    const select = screen.getByLabelText("Lesson section") as HTMLSelectElement;
    fireEvent.change(select, { target: { value: "1" } });

    fireEvent.click(modeButton("Explain this simply"));
    await screen.findByRole("alert");
    fireEvent.click(modeButton("Explain this simply"));
    expect(screen.queryByRole("alert")).toBeNull();
    await waitFor(() => expect(container.textContent).toContain("A plain explanation."));
    expect(request).toHaveBeenCalledTimes(2);

    fireEvent.click(screen.getByRole("button", { name: "Dismiss explanation for Lesson 1: Title" }));
    expect(container.querySelector('section[aria-label="Explanation"]')).toBeNull();
    expect(select.value).toBe("1");
    expect(screen.queryByRole("status")).toBeNull();
    expect(request).toHaveBeenCalledTimes(2);

    fireEvent.click(modeButton("Explain this simply"));
    await screen.findByRole("alert");
    fireEvent.change(select, { target: { value: "0" } });
    expect(screen.queryByRole("alert")).toBeNull();
    expect(request).toHaveBeenCalledTimes(3);

    fireEvent.click(modeButton("Explain this simply"));
    await screen.findByRole("alert");
    fireEvent.click(screen.getByRole("button", { name: "Dismiss explanation for Lesson 1: Title" }));
    expect(screen.queryByRole("alert")).toBeNull();
    expect(select.value).toBe("0");
    expect(request).toHaveBeenCalledTimes(4);
    expect(screen.queryByRole("status")).toBeNull();
  });

  it("shows a compact limited-mode notice with one settings link and disabled buttons", () => {
    const request = vi.fn(async () => result());
    renderExplainer({ request, aiAccess: missingKey });
    const notice = document.querySelector('[data-feature="explainer"]') as HTMLElement;
    expect(notice).not.toBeNull();
    expect(notice.getAttribute("role")).toBe("status");
    expect(notice.className).toContain("items-start");
    expect(notice.className).not.toContain("flex-col");
    expect(notice.querySelectorAll("p")).toHaveLength(1);
    expect(notice.textContent).toContain("AI features need your own Gemini API key.");
    const links = within(notice).getAllByRole("link");
    expect(links).toHaveLength(1);
    expect(links[0].textContent).toBe("Add Gemini API key");
    expect(links[0].getAttribute("href")).toBe("/settings#gemini-key");
    expect(links[0].className).toContain("text-primary-hover");
    expect(links[0].className.split(/\s+/)).not.toContain("text-primary");

    for (const label of ["Explain this simply", "Give another example", "Why does this matter?"]) {
      const button = modeButton(label) as HTMLButtonElement;
      expect(button.disabled).toBe(true);
      fireEvent.click(button);
    }

    expect(request).not.toHaveBeenCalled();
    expect(apiFetchMock).not.toHaveBeenCalled();
    cleanup();

    renderExplainer({
      request,
      aiAccess: {
        keyState: "active",
        keySource: "personal",
        maskedKey: null,
        tier: "unknown",
        limitedMode: false,
        aiAvailable: false,
      },
      consent: "outdated",
    });
    const consentNotice = document.querySelector('[data-feature="explainer"]') as HTMLElement;
    expect(consentNotice).not.toBeNull();
    expect(consentNotice.textContent).toContain("The AI privacy notice was updated.");
    const consentLinks = within(consentNotice).getAllByRole("link");
    expect(consentLinks).toHaveLength(1);
    expect(consentLinks[0].textContent).toBe("Review AI consent");
    expect(consentLinks[0].getAttribute("href")).toBe("/settings#privacy");
    for (const label of ["Explain this simply", "Give another example", "Why does this matter?"]) {
      expect((modeButton(label) as HTMLButtonElement).disabled).toBe(true);
    }
  });

  it("ignores stale or unmounted responses", async () => {
    const errorSpy = vi.spyOn(console, "error").mockImplementation(() => {});
    const pending = deferred<ExplainerResult>();
    const request = vi.fn(() => pending.promise);
    const { unmount } = renderExplainer({ request });
    fireEvent.click(modeButton("Explain this simply"));
    expect(request).toHaveBeenCalledTimes(1);
    unmount();
    await act(async () => {
      pending.resolve(result());
      await pending.promise;
    });

    const rejected = deferred<ExplainerResult>();
    const secondRequest = vi.fn(() => rejected.promise);
    const second = renderExplainer({ request: secondRequest });
    fireEvent.click(modeButton("Explain this simply"));
    expect(secondRequest).toHaveBeenCalledTimes(1);
    second.unmount();
    await act(async () => {
      rejected.reject(new Error("late failure"));
      await rejected.promise.catch(() => undefined);
    });

    expect(errorSpy).not.toHaveBeenCalled();
    errorSpy.mockRestore();
  });
});
