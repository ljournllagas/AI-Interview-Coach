// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { InAppBrowserNotice } from "./in-app-browser-notice";

const setClipboard = (writeText: unknown) =>
  Object.defineProperty(navigator, "clipboard", { configurable: true, value: writeText ? { writeText } : undefined });

afterEach(() => {
  cleanup();
  setClipboard(undefined);
});

describe("InAppBrowserNotice", () => {
  it("copies the address of the page the learner wanted", async () => {
    const writeText = vi.fn().mockResolvedValue(undefined);
    setClipboard(writeText);
    render(<InAppBrowserNotice openIn="Chrome" returnUrl="/progress?x=1" />);

    expect(screen.getByRole("heading", { name: "Open this page in Chrome to sign in" })).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Copy link" }));

    expect(await screen.findByText("Link copied. Now open Chrome and paste it.")).toBeTruthy();
    expect(writeText).toHaveBeenCalledWith(`${window.location.origin}/progress?x=1`);
    expect(screen.getByRole("button", { name: "Link copied" })).toBeTruthy();
  });

  it("shows the address when the in-app browser has no clipboard", async () => {
    render(<InAppBrowserNotice openIn="Safari" returnUrl="/" />);

    fireEvent.click(screen.getByRole("button", { name: "Copy link" }));

    expect(await screen.findByText(`${window.location.origin}/`)).toBeTruthy();
    expect(screen.getByText(/Couldn't copy the link/)).toBeTruthy();
  });
});
