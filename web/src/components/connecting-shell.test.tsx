// @vitest-environment jsdom
import { act, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { ConnectingShell } from "./connecting-shell";

const location = { href: "", reload: vi.fn() };

function jsonResponse(status: number) {
  return { ok: status >= 200 && status < 300, status } as Response;
}

beforeEach(() => {
  vi.useFakeTimers();
  location.reload.mockReset();
  Object.defineProperty(window, "location", { value: location, writable: true, configurable: true });
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

describe("ConnectingShell", () => {
  it("reloads_when_ready", async () => {
    vi.stubGlobal("fetch", vi.fn(async () => jsonResponse(200)));

    render(<ConnectingShell />);
    expect(screen.getByRole("status")).toBeTruthy();

    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
    });

    expect(location.reload).toHaveBeenCalledOnce();
  });

  it("shows_retry_after_60s_and_retry_restarts", async () => {
    const fetchMock = vi.fn(async () => jsonResponse(503));
    vi.stubGlobal("fetch", fetchMock);

    render(<ConnectingShell />);

    await act(async () => {
      await vi.advanceTimersByTimeAsync(60_000);
    });

    expect(screen.getByText("The service isn't responding")).toBeTruthy();
    expect(location.reload).not.toHaveBeenCalled();

    fetchMock.mockImplementation(async () => jsonResponse(200));
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));

    await act(async () => {
      await vi.advanceTimersByTimeAsync(2000);
    });

    expect(location.reload).toHaveBeenCalledOnce();
  });
});
