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

beforeEach(() => {
  serverApiJsonMock.mockReset();
});

afterEach(cleanup);

describe("ResumesPage", () => {
  it("lists_active_with_archived_toggle_and_upload_action", async () => {
    serverApiJsonMock.mockResolvedValue(resumes);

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

  it("archived_toggle_requests_status_archived", async () => {
    serverApiJsonMock.mockResolvedValue([]);

    render(await ResumesPage({ searchParams: Promise.resolve({ status: "archived" }) }));

    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/resumes?status=archived");
    expect(screen.getByRole("link", { name: "Show active" }).getAttribute("href")).toBe("/resumes");
  });
});
