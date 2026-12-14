// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { useUnsavedChanges } from "@/lib/use-unsaved-changes";

import { UnsavedChangesGuard } from "./unsaved-changes-guard";

const push = vi.fn();

vi.mock("next/navigation", () => ({ useRouter: () => ({ push, refresh: vi.fn() }) }));

function Page({ dirty }: { dirty: boolean }) {
  useUnsavedChanges(dirty);

  return (
    <>
      <a href="/elsewhere">Elsewhere</a>
      <a href="#appearance">Appearance</a>
    </>
  );
}

function renderPage(dirty: boolean) {
  render(
    <>
      <UnsavedChangesGuard />
      <Page dirty={dirty} />
    </>,
  );
}

function leaveByLink() {
  fireEvent.click(screen.getByRole("link", { name: "Elsewhere" }));
}

beforeEach(() => {
  push.mockReset();
  window.history.replaceState({}, "", "/settings");
});

afterEach(cleanup);

describe("UnsavedChangesGuard", () => {
  it("holds_the_link_when_the_page_has_unsaved_edits", () => {
    renderPage(true);

    leaveByLink();

    expect(screen.getByRole("dialog")).toBeTruthy();
    expect(screen.getByText("Leave without saving?")).toBeTruthy();
    expect(push).not.toHaveBeenCalled();
  });

  it("stays_on_the_page_when_the_reader_chooses_stay", () => {
    renderPage(true);

    leaveByLink();
    fireEvent.click(screen.getByRole("button", { name: "Stay" }));

    expect(screen.queryByRole("dialog")).toBeNull();
    expect(push).not.toHaveBeenCalled();
  });

  it("leaves_the_page_when_the_reader_discards", () => {
    renderPage(true);

    leaveByLink();
    fireEvent.click(screen.getByRole("button", { name: "Discard and leave" }));

    expect(push).toHaveBeenCalledWith("/elsewhere");
  });

  it("lets_the_link_through_when_nothing_is_dirty", () => {
    renderPage(false);

    leaveByLink();

    expect(screen.queryByRole("dialog")).toBeNull();
    expect(push).not.toHaveBeenCalled();
  });

  it("lets_a_link_to_another_spot_on_the_same_page_through", () => {
    renderPage(true);

    fireEvent.click(screen.getByRole("link", { name: "Appearance" }));

    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("stops_guarding_once_the_edits_are_saved", () => {
    const { rerender } = render(
      <>
        <UnsavedChangesGuard />
        <Page dirty />
      </>,
    );

    rerender(
      <>
        <UnsavedChangesGuard />
        <Page dirty={false} />
      </>,
    );
    leaveByLink();

    expect(screen.queryByRole("dialog")).toBeNull();
  });
});
