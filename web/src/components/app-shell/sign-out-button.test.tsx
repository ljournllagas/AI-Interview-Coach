// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { writeDraft } from "@/lib/unsaved-drafts";
import { useUnsavedChanges } from "@/lib/use-unsaved-changes";

import { SignOutButton } from "./sign-out-button";
import { UnsavedChangesGuard } from "./unsaved-changes-guard";

const push = vi.fn();

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push, refresh: vi.fn() }),
  usePathname: () => "/settings",
}));

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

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
  apiFetchMock.mockReset();
  apiFetchMock.mockResolvedValue(undefined as never);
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
    expect(apiFetchMock).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole("button", { name: "Stay" }));

    expect(screen.queryByRole("dialog")).toBeNull();
    expect(apiFetchMock).not.toHaveBeenCalled();
    expect(push).not.toHaveBeenCalled();
  });

  it("signs_out_and_clears_the_drafts_when_the_reader_discards", async () => {
    writeDraft("settings-profile:ada@example.com", { displayName: "Ada" });
    sessionStorage.setItem("unrelated", "kept");

    render(page({ dirty: true }));

    fireEvent.click(screen.getByRole("button", { name: "Sign out" }));
    fireEvent.click(screen.getByRole("button", { name: "Discard and leave" }));

    await waitFor(() =>
      expect(apiFetchMock).toHaveBeenCalledWith("/auth/logout", { method: "POST" }),
    );
    expect(push).toHaveBeenCalledWith("/signin");
    expect(sessionStorage.getItem("unsaved-draft:settings-profile:ada@example.com")).toBeNull();
    expect(sessionStorage.getItem("unrelated")).toBe("kept");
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
});
