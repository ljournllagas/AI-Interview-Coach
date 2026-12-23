// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { useUnsavedChanges } from "@/lib/use-unsaved-changes";

import { MobileDrawer } from "./mobile-drawer";
import { UnsavedChangesGuard } from "./unsaved-changes-guard";

const push = vi.fn();
const { route } = vi.hoisted(() => ({ route: { pathname: "/settings" } }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push, refresh: vi.fn() }),
  usePathname: () => route.pathname,
}));

function Page({ dirty }: { dirty: boolean }) {
  useUnsavedChanges(dirty);

  return (
    <>
      <a href="/elsewhere">Elsewhere</a>
      <a href="/another">Another</a>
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
  route.pathname = "/settings";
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
    sessionStorage.setItem("unsaved-draft:form", "{}");
    renderPage(true);

    leaveByLink();
    fireEvent.click(screen.getByRole("button", { name: "Discard and leave" }));

    expect(push).toHaveBeenCalledWith("/elsewhere");
    expect(sessionStorage.getItem("unsaved-draft:form")).toBeNull();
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

  it("parks_the_drawer_behind_the_confirmation_and_keeps_the_clicked_destination", () => {
    const onOpenChange = vi.fn();
    const { rerender } = render(
      <>
        <UnsavedChangesGuard />
        <Page dirty />
        <MobileDrawer open onOpenChange={onOpenChange} />
      </>,
    );

    const drawer = document.querySelector('[data-slot="sheet-content"]') as HTMLElement;
    fireEvent.click(within(drawer).getByRole("link", { name: "Interview History" }));

    expect(screen.getByText("Leave without saving?")).toBeTruthy();
    // The drawer stays put (parked inert) instead of closing and dropping the destination.
    expect(onOpenChange).not.toHaveBeenCalledWith(false);
    expect(drawer.hasAttribute("inert")).toBe(true);

    fireEvent.click(screen.getByRole("button", { name: "Discard and leave" }));
    expect(push).toHaveBeenCalledWith("/interviews");

    // On the next page the drawer closes rather than hanging over the destination.
    route.pathname = "/interviews";
    rerender(
      <>
        <UnsavedChangesGuard />
        <Page dirty={false} />
        <MobileDrawer open onOpenChange={onOpenChange} />
      </>,
    );
    expect(onOpenChange).toHaveBeenCalledWith(false);
  });

  it("does_not_let_a_second_link_replace_the_pending_destination", () => {
    renderPage(true);

    leaveByLink();
    // The page behind a modal is hidden from assistive tech, so reach it by selector.
    const second = document.querySelector('a[href="/another"]') as HTMLAnchorElement;
    const delivered = new MouseEvent("click", { bubbles: true, cancelable: true });
    second.dispatchEvent(delivered);

    // The activation is held even though the guard already holds a destination.
    expect(delivered.defaultPrevented).toBe(true);

    fireEvent.click(screen.getByRole("button", { name: "Discard and leave" }));

    expect(push).toHaveBeenCalledWith("/elsewhere");
  });
});
