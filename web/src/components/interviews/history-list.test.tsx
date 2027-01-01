// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { UnauthorizedError } from "@/lib/api/errors";
import { formatManilaDate } from "@/lib/dates";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { InterviewHistoryItem } from "@/lib/interviews/types";

import InterviewsPage from "@/app/(app)/interviews/page";

import { HistoryList } from "./history-list";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/interviews" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  useRouter: () => ({ push: vi.fn(), refresh: vi.fn() }),
}));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));

const serverApiJsonMock = vi.mocked(serverApiJson);

function item(overrides: Partial<InterviewHistoryItem> = {}): InterviewHistoryItem {
  return {
    id: "interview-1",
    status: "ended",
    careerProfileKey: "dotnet-backend-engineer",
    careerProfileDisplayName: "Dotnet Backend Engineer",
    targetLevel: "senior",
    mode: "interview",
    channel: "text",
    durationLimitMinutes: 30,
    activeSeconds: 90,
    closedAt: "2026-12-12T16:30:00Z",
    createdAt: "2026-12-12T15:00:00Z",
    updatedAt: "2026-12-12T16:30:00Z",
    reportStatus: "completed",
    jobDescriptionVersionId: null,
    jobDescriptionName: null,
    jobDescriptionVersionNumber: null,
    resumeVersionId: null,
    resumeName: null,
    resumeVersionNumber: null,
    resumeExpiresAt: null,
    ...overrides,
  };
}

const profiles = [
  { key: "dotnet-backend-engineer", displayName: "Dotnet Backend Engineer" },
  { key: "frontend-engineer", displayName: "Frontend Engineer" },
];

function renderHistory(
  items: InterviewHistoryItem[],
  options: { status?: "all" | "open" | "ready" | "generating" | "failed" | "abandoned" | "expired"; careerProfileKey?: string | null } = {},
) {
  return render(
    <HistoryList
      items={items}
      profiles={profiles}
      status={options.status ?? "all"}
      careerProfileKey={options.careerProfileKey ?? null}
    />,
  );
}

beforeEach(() => {
  serverApiJsonMock.mockReset();
});

afterEach(cleanup);

describe("HistoryList", () => {
  it("hides the filter, search and sort toolbar when there are no interviews yet", () => {
    render(
      <HistoryList
        items={[]}
        profiles={[]}
        status="all"
        careerProfileKey={null}
        counts={{ all: 0, open: 0, ready: 0, generating: 0, failed: 0, abandoned: 0, expired: 0 }}
      />,
    );

    expect(screen.getByRole("heading", { name: "No interviews yet" })).toBeTruthy();
    expect(screen.queryByPlaceholderText("Search interviews")).toBeNull();
    expect(screen.queryByRole("navigation", { name: "Interview filters" })).toBeNull();
    expect(screen.queryByRole("link", { name: "Start interview" })).toBeNull();
  });

  it("renders_each_interview_with_its_fields_and_room_link", () => {
    renderHistory([item()]);

    const link = within(screen.getByRole("list", { name: "Interview history" })).getByRole("link");
    const href = new URL(link.getAttribute("href") ?? "", "http://localhost");

    expect(href.pathname).toBe("/interviews/interview-1");
    expect(link.textContent).toContain("Senior");
    expect(link.textContent).toContain("Interview");
    expect(link.textContent).toContain("Report ready");
    expect(link.textContent).toContain("Dec 13, 2026");
  });

  it("carries_the_filtered_history_address_back_to_the_report", () => {
    render(
      <HistoryList
        items={[item()]}
        profiles={profiles}
        status="ready"
        careerProfileKey="dotnet-backend-engineer"
        initialSearch="dot"
        initialSort="score"
      />,
    );

    const link = within(screen.getByRole("list", { name: "Interview history" })).getByRole("link");
    const href = new URL(link.getAttribute("href") ?? "", "http://localhost");

    expect(href.searchParams.get("from")).toBe(
      "/interviews?status=ready&careerProfileKey=dotnet-backend-engineer&q=dot&sort=score",
    );
  });

  it("titles_a_row_without_a_role_by_level_and_date", () => {
    render(
      <HistoryList
        items={[item({ careerProfileDisplayName: "Backend Engineer" })]}
        profiles={profiles}
        status="all"
        careerProfileKey={null}
        titles={{}}
      />,
    );

    const row = within(screen.getByRole("list", { name: "Interview history" })).getByRole("link");

    expect(row.textContent).toContain("Senior interview · ");
    expect(row.textContent).toContain(formatManilaDate("2026-12-12T16:30:00Z"));
  });

  it("searches_the_text_the_rows_show_ignoring_punctuation", () => {
    render(
      <HistoryList
        items={[item()]}
        profiles={profiles}
        status="all"
        careerProfileKey={null}
        titles={{ "interview-1": "Platform Engineer" }}
      />,
    );

    fireEvent.change(screen.getByPlaceholderText("Search interviews"), {
      target: { value: "platform" },
    });

    expect(
      within(screen.getByRole("list", { name: "Interview history" })).getAllByRole("link"),
    ).toHaveLength(1);
    expect(screen.getByRole("status").textContent).toContain("1 interview matches");
  });

  it("searches_dotnet_as_the_visible_dot_net_title", () => {
    render(
      <HistoryList
        items={[item({ careerProfileDisplayName: "Backend Engineer" })]}
        profiles={profiles}
        status="all"
        careerProfileKey={null}
        titles={{ "interview-1": "Senior .NET Engineer" }}
      />,
    );

    fireEvent.change(screen.getByPlaceholderText("Search interviews"), {
      target: { value: "dotnet" },
    });

    expect(
      within(screen.getByRole("list", { name: "Interview history" })).getAllByRole("link"),
    ).toHaveLength(1);
  });

  it("clears_the_live_search_from_the_empty_state", () => {
    renderHistory([item()]);

    const search = screen.getByPlaceholderText("Search interviews") as HTMLInputElement;
    fireEvent.change(search, { target: { value: "zzz" } });
    fireEvent.click(screen.getByRole("button", { name: "Clear filters" }));

    expect(search.value).toBe("");
    expect(
      within(screen.getByRole("list", { name: "Interview history" })).getAllByRole("link"),
    ).toHaveLength(1);
  });

  it("shows_document_versions_and_resume_expiry", () => {
    renderHistory([
      item({
        status: "paused",
        closedAt: null,
        reportStatus: null,
        jobDescriptionName: "Senior .NET Engineer",
        jobDescriptionVersionNumber: 2,
        resumeName: "CV 2026",
        resumeVersionNumber: 3,
        resumeExpiresAt: "2026-12-19T00:00:00Z",
      }),
    ]);

    const row = within(screen.getByRole("list", { name: "Interview history" })).getByRole("link");

    expect(row.textContent).toContain("Job description: Senior .NET Engineer · version 2");
    expect(row.textContent).toContain("Resume: CV 2026 · version 3");
    expect(row.textContent).toContain(
      `Resume available until ${formatManilaDate("2026-12-19T00:00:00Z")}`,
    );
  });

  it("labels_an_expired_session_resume_window_as_ended", () => {
    renderHistory([item({ status: "expired", reportStatus: null })]);

    const row = within(screen.getByRole("list", { name: "Interview history" })).getByRole("link");

    expect(row.textContent).toContain("Resume window ended");
    expect(row.textContent).not.toContain("Resume available");
  });

  it("falls_back_to_created_at_when_the_interview_never_closed", () => {
    renderHistory([item({ id: "interview-2", status: "paused", closedAt: null, reportStatus: null })]);

    const link = within(screen.getByRole("list", { name: "Interview history" })).getByRole("link");

    expect(link.textContent).toContain("Dec 12, 2026");
    expect(link.textContent).toContain("—");
  });

  it("keeps_the_career_profile_options_independent_of_the_filtered_rows", () => {
    renderHistory([item()], { status: "ready" });

    expect(screen.getAllByRole("link", { name: "Dotnet Backend Engineer" }).length).toBeGreaterThan(0);
    expect(screen.getAllByRole("link", { name: "Frontend Engineer" }).length).toBeGreaterThan(0);
    expect(screen.getAllByRole("link", { name: /Dotnet Backend Engineer/ })).toHaveLength(2);
  });

  it("filter_links_keep_the_other_filter", () => {
    renderHistory([item()], { status: "abandoned", careerProfileKey: "frontend-engineer" });

    expect(
      screen.getByRole("link", { name: "Report ready" }).getAttribute("href"),
    ).toBe("/interviews?status=ready&careerProfileKey=frontend-engineer");
    expect(
      screen.getByRole("link", { name: "All" }).getAttribute("href"),
    ).toBe("/interviews?careerProfileKey=frontend-engineer");
    expect(
      screen.getByRole("link", { name: "Frontend Engineer" }).getAttribute("href"),
    ).toBe("/interviews?status=abandoned");
  });

  it("shows_a_message_when_no_interview_matches", () => {
    renderHistory([], { status: "abandoned" });

    expect(screen.getByText("No abandoned interviews.")).toBeTruthy();
  });
});

describe("InterviewsPage", () => {
  it("fetches_options_unfiltered_and_rows_with_the_filters", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/interviews") {
        return [item(), item({ id: "interview-2", status: "abandoned", careerProfileKey: "frontend-engineer", careerProfileDisplayName: "Frontend Engineer", closedAt: null })] as never;
      }
      

      throw new Error(`unexpected path: ${path}`);
    });

    render(
      await InterviewsPage({
        searchParams: Promise.resolve({
          status: "abandoned",
          careerProfileKey: "frontend-engineer",
        }),
      }),
    );

    const rows = within(screen.getByRole("list", { name: "Interview history" }));
    expect(rows.getAllByRole("link")).toHaveLength(1);
    expect(new URL(rows.getByRole("link").getAttribute("href") ?? "", "http://localhost").pathname).toBe(
      "/interviews/interview-2",
    );

    const filters = within(screen.getByRole("navigation", { name: "Interview filters" }));
    expect(filters.getByRole("link", { name: /^Abandoned/ })).toBeTruthy();

    const profileFilters = within(
      screen.getByRole("navigation", { name: "Career Profile filters" }),
    );
    expect(profileFilters.getByRole("link", { name: "Frontend Engineer" })).toBeTruthy();
    expect(profileFilters.getByRole("link", { name: "Dotnet Backend Engineer" })).toBeTruthy();
  });

  it("fetches_only_once_without_filters", async () => {
    serverApiJsonMock.mockResolvedValue([item()] as never);

    render(await InterviewsPage({ searchParams: Promise.resolve({}) }));

    expect(
      serverApiJsonMock.mock.calls.filter(([path]) => path === "/api/v1/interviews"),
    ).toHaveLength(1);
    const list = within(screen.getByRole("list", { name: "Interview history" }));
    expect(
      new URL(list.getByRole("link").getAttribute("href") ?? "", "http://localhost").pathname,
    ).toBe("/interviews/interview-1");
  });

  it("ignores_an_unknown_career_profile_key_instead_of_erroring", async () => {
    serverApiJsonMock.mockResolvedValue([item()] as never);

    render(
      await InterviewsPage({
        searchParams: Promise.resolve({ careerProfileKey: "frontend-engineeer" }),
      }),
    );

    expect(
      serverApiJsonMock.mock.calls.filter(([path]) => path === "/api/v1/interviews"),
    ).toHaveLength(1);
    const list = within(screen.getByRole("list", { name: "Interview history" }));
    expect(
      new URL(list.getByRole("link").getAttribute("href") ?? "", "http://localhost").pathname,
    ).toBe("/interviews/interview-1");
  });

  it("signed_out_redirects_to_signin_with_the_return_url", async () => {
    serverApiJsonMock.mockRejectedValue(new UnauthorizedError());

    await expect(InterviewsPage({ searchParams: Promise.resolve({}) })).rejects.toThrow(
      "redirect:/signin?returnUrl=%2Finterviews",
    );
  });

  it("says_design_round_beside_the_profile_of_one", () => {
    renderHistory([item({ format: "design_round" }), item({ id: "interview-2" })]);

    const [design, standard] = within(screen.getByRole("list", { name: "Interview history" })).getAllByRole("link");
    expect(design.textContent).toContain("Dotnet Backend Engineer · Design round");
    expect(standard.textContent).not.toContain("Design round");
  });
});

describe("InterviewsPage start button (R46)", () => {
  const aiAccess = {
    keyState: "none",
    keySource: "none",
    maskedKey: null,
    tier: null,
    limitedMode: true,
    aiAvailable: false,
  };
  const open = async (
    rows: InterviewHistoryItem[],
    bootstrap: { aiAccess: Record<string, unknown>; aiConsentState: string },
  ) => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/interviews") return rows as never;
      if (path === "/api/v1/bootstrap") return bootstrap as never;
      throw new Error(`unexpected path: ${path}`);
    });
    render(await InterviewsPage({ searchParams: Promise.resolve({}) }));
  };

  it.each([
    ["Add Gemini API key", "/settings#gemini-key", aiAccess],
    [
      "Review AI consent",
      "/settings#privacy",
      { ...aiAccess, keyState: "active", keySource: "personal", limitedMode: false },
    ],
  ])("shows the missing step %s as an outline button", async (label, href, access) => {
    await open([item()], { aiAccess: access, aiConsentState: "required" });

    const link = screen.getByRole("link", { name: label });
    expect(link.getAttribute("href")).toBe(href);
    expect(link.className).toContain("border-border-control");
    expect(screen.queryByRole("link", { name: "Start interview" })).toBeNull();
  });

  it("keeps Resume interview in Limited Mode", async () => {
    await open([item({ status: "paused", closedAt: null })], {
      aiAccess,
      aiConsentState: "required",
    });

    expect(screen.getByRole("link", { name: "Resume interview" })).toBeTruthy();
    expect(screen.queryByRole("link", { name: "Add Gemini API key" })).toBeNull();
  });
});
