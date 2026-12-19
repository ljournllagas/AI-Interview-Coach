// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { serverApiJson } from "@/lib/api/server-fetch";

import JobDescriptionsPage from "./page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/job-descriptions" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
}));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));

const serverApiJsonMock = vi.mocked(serverApiJson);

const jobs = [
  {
    id: "job-1",
    title: null,
    company: "Acme",
    status: "active",
    latestVersionNumber: 3,
    analysisStatus: "completed",
    updatedAt: "2026-12-12T10:00:00Z",
  },
];

beforeEach(() => {
  serverApiJsonMock.mockReset();
});

afterEach(cleanup);

describe("JobDescriptionsPage", () => {
  it("lists_active_with_untitled_fallback_status_badge_and_version", async () => {
    serverApiJsonMock.mockResolvedValue(jobs);

    render(await JobDescriptionsPage({ searchParams: Promise.resolve({}) }));

    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/job-descriptions?status=active");
    expect(screen.getByText("Untitled job description")).toBeTruthy();
    expect(screen.getByText("Acme")).toBeTruthy();
    expect(screen.getByText("Analysed")).toBeTruthy();
    expect(screen.getByText("Version 3")).toBeTruthy();
    expect(
      screen.getByRole("link", { name: /Untitled job description/ }).getAttribute("href"),
    ).toBe("/job-descriptions/job-1");
  });

  it("badge_reads_pending_once_consent_is_current", async () => {
    serverApiJsonMock
      .mockResolvedValueOnce([{ ...jobs[0], analysisStatus: "consent_required" }])
      .mockResolvedValueOnce({ aiConsentState: "current" });

    render(await JobDescriptionsPage({ searchParams: Promise.resolve({}) }));

    expect(screen.getByText("Pending")).toBeTruthy();
    expect(screen.queryByText("Needs AI consent")).toBeNull();
  });

  it("archived_toggle_requests_status_archived", async () => {
    serverApiJsonMock.mockResolvedValue([]);

    render(await JobDescriptionsPage({ searchParams: Promise.resolve({ status: "archived" }) }));

    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/job-descriptions?status=archived");
    expect(screen.getByRole("link", { name: "Show active" }).getAttribute("href")).toBe(
      "/job-descriptions",
    );
  });

  it("hides the archived toggle when there are no active job descriptions", async () => {
    serverApiJsonMock.mockResolvedValue([]);

    render(await JobDescriptionsPage({ searchParams: Promise.resolve({}) }));

    expect(screen.getByText("No job descriptions yet")).toBeTruthy();
    expect(screen.queryByRole("link", { name: "Show archived" })).toBeNull();
  });

  it("links_to_the_new_job_description_page", async () => {
    serverApiJsonMock.mockResolvedValue([]);

    render(await JobDescriptionsPage({ searchParams: Promise.resolve({}) }));

    for (const link of screen.getAllByRole("link", { name: "New job description" })) {
      expect(link.getAttribute("href")).toBe("/job-descriptions/new");
    }
  });
});
