// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { getScoreEvents } from "@/lib/leaderboards/api";
import type { ScoreEvent } from "@/lib/leaderboards/types";

import { SignalPointsList } from "./signal-points-list";

vi.mock("@/lib/leaderboards/api", () => ({ getScoreEvents: vi.fn() }));

afterEach(() => {
  cleanup();
  vi.resetAllMocks();
});

const event = (overrides: Partial<ScoreEvent> = {}): ScoreEvent => ({
  id: "e-1",
  source: "coding_pass",
  careerProfileKey: "dotnet-backend-engineer",
  careerProfileName: ".NET Backend Engineer",
  points: 10,
  counted: true,
  earnedAt: "2026-12-20T16:30:00Z",
  ...overrides,
});

describe("SignalPointsList", () => {
  it("lists each event and loads the next page", async () => {
    vi.mocked(getScoreEvents)
      .mockResolvedValueOnce({ items: [event()], nextCursor: "c-1" })
      .mockResolvedValueOnce({
        items: [event({ id: "e-2", source: "interview_report", points: 74, counted: false })],
        nextCursor: null,
      });

    render(<SignalPointsList />);

    expect(await screen.findByText("Coding Lab pass")).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Signal Points" })).toBeTruthy();
    expect(screen.getByText("A practice score.")).toBeTruthy();
    const first = screen.getByRole("listitem").textContent;
    expect(first).toContain(".NET Backend Engineer");
    expect(first).toContain("10 points");
    expect(first).toContain("Dec 21, 2026"); // Manila date
    expect(first).toContain("Counted");

    fireEvent.click(screen.getByRole("button", { name: "Show more" }));

    expect(await screen.findByText("Interview")).toBeTruthy();
    expect(getScoreEvents).toHaveBeenLastCalledWith("c-1");
    expect(screen.getAllByRole("listitem")).toHaveLength(2);
    expect(screen.getAllByRole("listitem")[1].textContent).toContain("Not counted");
    expect(screen.queryByRole("button", { name: "Show more" })).toBeNull();
  });

  it("labels a rival_bonus event Rival Challenge bonus", async () => {
    vi.mocked(getScoreEvents).mockResolvedValue({
      items: [event({ source: "rival_bonus", points: 5 })],
      nextCursor: null,
    });

    render(<SignalPointsList />);

    expect(await screen.findByText("Rival Challenge bonus")).toBeTruthy();
  });

  it("says when there are none", async () => {
    vi.mocked(getScoreEvents).mockResolvedValue({ items: [], nextCursor: null });

    render(<SignalPointsList />);

    expect(await screen.findByText("No Signal Points yet.")).toBeTruthy();
  });

  it("retries after a load error", async () => {
    vi.mocked(getScoreEvents)
      .mockRejectedValueOnce(new Error("down"))
      .mockResolvedValue({ items: [event()], nextCursor: null });

    render(<SignalPointsList />);

    expect(await screen.findByText("Signal Points could not load.")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));

    expect(await screen.findByText("Coding Lab pass")).toBeTruthy();
    await waitFor(() => expect(screen.queryByText("Signal Points could not load.")).toBeNull());
  });

  it("keeps the loaded rows when the next page fails, and retries that page", async () => {
    vi.mocked(getScoreEvents)
      .mockResolvedValueOnce({ items: [event()], nextCursor: "c-1" })
      .mockRejectedValueOnce(new Error("down"))
      .mockResolvedValue({ items: [event({ id: "e-2" })], nextCursor: null });

    render(<SignalPointsList />);
    fireEvent.click(await screen.findByRole("button", { name: "Show more" }));
    expect(await screen.findByText("Signal Points could not load.")).toBeTruthy();
    expect(screen.getAllByRole("listitem")).toHaveLength(1);

    fireEvent.click(screen.getByRole("button", { name: "Retry" }));

    await waitFor(() => expect(screen.getAllByRole("listitem")).toHaveLength(2));
    expect(getScoreEvents).toHaveBeenLastCalledWith("c-1");
  });
});
