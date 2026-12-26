// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { invalidateBootstrap } from "@/lib/api/client";
import { signOutError } from "@/lib/sign-out";
import { writeDraft } from "@/lib/unsaved-drafts";
import { useUnsavedChanges } from "@/lib/use-unsaved-changes";

import { SignOutButton } from "./sign-out-button";
import { UnsavedChangesGuard } from "./unsaved-changes-guard";

const push = vi.fn();

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push, refresh: vi.fn() }),
  usePathname: () => "/settings",
}));

vi.mock("@/lib/api/client", () => ({
  getCachedBootstrap: () => ({ csrfToken: "token" }),
  invalidateBootstrap: vi.fn(),
}));

const fetchMock = vi.fn();
const signedOut = { type: "opaqueredirect", ok: false, status: 0 };
const unavailable = { type: "basic", ok: false, status: 503 };

function Page({ dirty }: { dirty: boolean }) {
  useUnsavedChanges(dirty);

  return <SignOutButton />;
}

function page({ dirty }: { dirty: boolean }) {
  return (
    <>
      <UnsavedChangesGuard />
      <Page dirty={dirty} />
    </>
  );
}

beforeEach(() => {
  fetchMock.mockReset();
  fetchMock.mockResolvedValue(signedOut);
  vi.stubGlobal("fetch", fetchMock);
  vi.mocked(invalidateBootstrap).mockReset();
  push.mockReset();
  sessionStorage.clear();
  window.localStorage.clear();
});

afterEach(cleanup);

describe("SignOutButton", () => {
  it("asks_before_signing_out_when_the_page_has_unsaved_edits", () => {
    render(page({ dirty: true }));

    fireEvent.click(screen.getByRole("button", { name: "Sign out" }));

    expect(screen.getByText("Leave without saving?")).toBeTruthy();
    expect(fetchMock).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: "Stay" }));

    expect(screen.queryByRole("dialog")).toBeNull();
    expect(fetchMock).not.toHaveBeenCalled();
    expect(push).not.toHaveBeenCalled();
  });

  it("signs_out_and_clears_the_drafts_when_the_reader_discards", async () => {
    writeDraft("settings-profile:ada@example.com", { displayName: "Ada" });
    sessionStorage.setItem("unrelated", "kept");
    window.localStorage.setItem("interview-board:interview-1:turn-2", "{}");

    render(page({ dirty: true }));

    fireEvent.click(screen.getByRole("button", { name: "Sign out" }));
    fireEvent.click(screen.getByRole("button", { name: "Discard and leave" }));

    await waitFor(() => expect(push).toHaveBeenCalledWith("/signin"));
    expect(invalidateBootstrap).toHaveBeenCalled();
    expect(sessionStorage.getItem("unsaved-draft:settings-profile:ada@example.com")).toBeNull();
    expect(sessionStorage.getItem("unrelated")).toBe("kept");
    expect(window.localStorage.getItem("interview-board:interview-1:turn-2")).toBeNull();
  });

  it("signs_out_directly_when_nothing_is_dirty", async () => {
    render(page({ dirty: false }));

    fireEvent.click(screen.getByRole("button", { name: "Sign out" }));

    await waitFor(() => expect(push).toHaveBeenCalledWith("/signin"));
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("clears saved drill progress on sign out without touching other storage", async () => {
    window.localStorage.setItem("interview-drills-v1", JSON.stringify({ "ai-engineer": {} }));
    window.localStorage.setItem(
      "interview-drills-v1:account-a",
      JSON.stringify({ "ai-engineer": { drill: { rating: "solid", updatedAt: "now" } } }),
    );
    window.localStorage.setItem("theme", "dark");
    render(page({ dirty: false }));

    fireEvent.click(screen.getByRole("button", { name: "Sign out" }));

    await waitFor(() => expect(push).toHaveBeenCalledWith("/signin"));
    expect(window.localStorage.getItem("interview-drills-v1")).toBeNull();
    expect(window.localStorage.getItem("interview-drills-v1:account-a")).toBeNull();
    expect(window.localStorage.getItem("theme")).toBe("dark");
  });

  it("shows_progress_and_ignores_more_clicks", async () => {
    fetchMock.mockReturnValue(new Promise(() => {}));
    render(page({ dirty: false }));

    const button = screen.getByRole("button", { name: "Sign out" });
    fireEvent.click(button);
    fireEvent.click(button);

    expect(await screen.findByRole("button", { name: "Signing out…" })).toBeTruthy();
    fireEvent.click(button);
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });

  it("shows_the_error_and_stays_when_sign_out_fails", async () => {
    window.localStorage.setItem("interview-drills-v1:account-a", "{}");
    fetchMock.mockResolvedValue(unavailable);
    render(page({ dirty: false }));

    fireEvent.click(screen.getByRole("button", { name: "Sign out" }));

    expect((await screen.findByRole("alert")).textContent).toBe(signOutError);
    expect(push).not.toHaveBeenCalled();
    expect(invalidateBootstrap).not.toHaveBeenCalled();
    expect(window.localStorage.getItem("interview-drills-v1:account-a")).toBe("{}");

    fetchMock.mockResolvedValue(signedOut);
    fireEvent.click(screen.getByRole("button", { name: "Sign out" }));
    await waitFor(() => expect(push).toHaveBeenCalledWith("/signin"));
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("keeps_the_drafts_when_sign_out_fails_after_discard", async () => {
    writeDraft("settings-profile:ada@example.com", { displayName: "Ada" });
    fetchMock.mockResolvedValue(unavailable);
    render(page({ dirty: true }));

    fireEvent.click(screen.getByRole("button", { name: "Sign out" }));
    fireEvent.click(screen.getByRole("button", { name: "Discard and leave" }));

    expect((await screen.findByRole("alert")).textContent).toBe(signOutError);
    expect(sessionStorage.getItem("unsaved-draft:settings-profile:ada@example.com")).not.toBeNull();
  });
});
