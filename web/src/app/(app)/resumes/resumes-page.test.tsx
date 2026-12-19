// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { serverApiJson } from "@/lib/api/server-fetch";

import ResumesPage from "./page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/resumes" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  useRouter: () => ({ push: vi.fn(), refresh: vi.fn() }),
}));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));

const serverApiJsonMock = vi.mocked(serverApiJson);

const resumes = [
  {
    id: "resume-1",
    displayName: "Backend CV",
    status: "active",
    latestVersionNumber: 2,
    extractionStatus: "completed",
    analysisStatus: "completed",
    updatedAt: "2026-12-12T10:00:00Z",
  },
];

const bootstrap = {
  aiConsentState: "never",
};

beforeEach(() => {
  serverApiJsonMock.mockReset();
});

afterEach(cleanup);

describe("ResumesPage", () => {
  it("lists_active_with_archived_toggle_and_upload_action", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) =>
      path === "/api/v1/bootstrap" ? (bootstrap as never) : (resumes as never),
    );

    render(await ResumesPage({ searchParams: Promise.resolve({}) }));

    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/resumes?status=active");
    expect(screen.getByText("Backend CV")).toBeTruthy();
    expect(screen.getByText("Analysed")).toBeTruthy();
    expect(screen.getByText("Version 2")).toBeTruthy();
    expect(screen.getByRole("link", { name: /Backend CV/ }).getAttribute("href")).toBe(
      "/resumes/resume-1",
    );
    expect(screen.getByRole("link", { name: "Show archived" }).getAttribute("href")).toBe(
      "/resumes?status=archived",
    );
    expect(screen.getByLabelText("Upload resume")).toBeTruthy();
  });

  it("hides the archived toggle and header upload when there are no resumes yet", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) =>
      path === "/api/v1/bootstrap" ? (bootstrap as never) : ([] as never),
    );

    render(await ResumesPage({ searchParams: Promise.resolve({}) }));

    expect(screen.getByText("No resume yet")).toBeTruthy();
    expect(screen.queryByRole("link", { name: "Show archived" })).toBeNull();
    expect(screen.getByLabelText("Upload resume")).toBeTruthy();
  });

  it("archived_toggle_requests_status_archived", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) =>
      path === "/api/v1/bootstrap" ? (bootstrap as never) : ([] as never),
    );

    render(await ResumesPage({ searchParams: Promise.resolve({ status: "archived" }) }));

    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/resumes?status=archived");
    expect(screen.getByRole("link", { name: "Show active" }).getAttribute("href")).toBe("/resumes");
  });

  it("shows pending_instead_of_needs_consent_once_consent_is_current", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/bootstrap") return { aiConsentState: "current" } as never;
      return [{ ...resumes[0], analysisStatus: "consent_required" }] as never;
    });

    render(await ResumesPage({ searchParams: Promise.resolve({}) }));

    expect(screen.getByText("Pending")).toBeTruthy();
    expect(screen.queryByText("Needs AI consent")).toBeNull();
  });

  it("keeps_needs_consent_when_consent_is_not_current", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/bootstrap") return { aiConsentState: "outdated" } as never;
      return [{ ...resumes[0], analysisStatus: "consent_required" }] as never;
    });

    render(await ResumesPage({ searchParams: Promise.resolve({}) }));

    expect(screen.getByText("Needs AI consent")).toBeTruthy();
  });
});
