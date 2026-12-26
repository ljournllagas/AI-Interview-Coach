// @vitest-environment jsdom
import { cleanup, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { sessionCookie } from "@/lib/session";

import SampleReportPage from "./page";

const cookieNames = new Set<string>();

vi.mock("next/headers", () => ({
  cookies: async () => ({ has: (name: string) => cookieNames.has(name) }),
}));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push: vi.fn() }),
}));

vi.mock("@/lib/api/client", () => ({
  apiFetch: vi.fn(),
  invalidateBootstrap: vi.fn(),
}));

const fetchMock = vi.fn();

beforeEach(() => {
  cookieNames.clear();
  vi.stubGlobal("fetch", fetchMock);
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
  vi.clearAllMocks();
});

async function renderPage(query: Record<string, string> = {}) {
  return render(await SampleReportPage({ searchParams: Promise.resolve(query) }));
}

const label = "Sample report. The person and the answers are not real.";

describe("sample report page", () => {
  it("R2 R3 R4 shows the report with no session and sends no request", async () => {
    await renderPage();

    const report = screen.getByRole("region", { name: "Interview report" });
    expect(within(report).getByRole("button", { name: "Work on your weakest answer" })).toBeTruthy();
    expect(within(report).queryByRole("link", { name: "Start another interview" })).toBeNull();
    expect(apiFetch).not.toHaveBeenCalled();
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("R34 R19 shows the rail beside the report, without a transcript entry", async () => {
    await renderPage();

    const rail = within(screen.getByRole("complementary")).getByRole("navigation", {
      name: "Report sections",
    });
    expect(within(rail).getByRole("link", { name: "Question 8" })).toBeTruthy();
    expect(within(rail).queryByRole("link", { name: "Transcript" })).toBeNull();
  });

  it("R37 shows one STAR row and no raw behavioral key", async () => {
    const { container } = await renderPage();

    expect(screen.getAllByRole("heading", { name: "STAR structure" })).toHaveLength(1);
    expect(container.textContent).not.toContain("behavioral.");
  });

  it("R16 R18 says an AI gives the scores and offers no second check", async () => {
    await renderPage();

    expect(screen.getByText("An AI gives these scores. It can be wrong.")).toBeTruthy();
    expect(screen.queryByRole("button", { name: "Check this score again" })).toBeNull();
  });

  it("R5 labels the report as a sample, on screen and in print", async () => {
    await renderPage();

    const note = screen.getByText(label);
    expect(note.closest("header, aside, nav, [data-print-hide]")).toBeNull();
    expect(note.className).not.toContain("print:hidden");
    expect(
      note.compareDocumentPosition(screen.getByRole("region", { name: "Interview report" })) &
        Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
  });

  it("R6 has one h1 and no gap in the heading levels", async () => {
    const { container } = await renderPage();

    const headings = [...container.querySelectorAll("h1, h2, h3, h4, h5, h6")];
    const levels = headings.map((heading) => Number(heading.tagName[1]));
    expect(headings[0].textContent).toBe("Sample report");
    expect(levels.filter((level) => level === 1)).toHaveLength(1);
    levels.slice(1).forEach((level, index) => expect(level).toBeLessThanOrEqual(levels[index] + 1));
  });

  it("R7 has a sticky bar that links the brand to the start, in a page that does not clip", async () => {
    await renderPage();

    const bar = screen.getByRole("banner");
    expect(bar.className).toContain("sticky");
    expect(bar.className).toContain("h-16");
    expect(within(bar).getByRole("link").getAttribute("href")).toBe("/");
    expect(screen.getByRole("main").closest(".overflow-hidden")).toBeNull();
  });

  it.each([
    ["R24 no session", false, {}, "Continue with Google", "/signin"],
    ["R24 no session, from a key link", false, { from: "key" }, "Continue with Google", "/signin"],
    ["R25 a missing key", true, { from: "key" }, "Add Gemini API key", "/settings#gemini-key"],
    [
      "R25 a missing key during onboarding",
      true,
      { from: "key", step: "onboarding" },
      "Add Gemini API key",
      "/onboarding?step=gemini-key",
    ],
    ["R26 a signed-in learner", true, {}, "Start an interview", "/interviews/new"],
  ])("R23 ends with one action for %s", async (_, signedIn, query, name, href) => {
    if (signedIn) cookieNames.add(sessionCookie);

    await renderPage(query);

    const action = screen.getByRole("link", { name });
    expect(action.getAttribute("href")).toBe(href);
    expect(screen.getByRole("main").lastElementChild!.contains(action)).toBe(true);
    expect(screen.getByRole("main").lastElementChild!.querySelectorAll("a, button")).toHaveLength(1);
  });
});
