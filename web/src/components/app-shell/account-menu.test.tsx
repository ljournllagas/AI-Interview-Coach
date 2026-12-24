// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { tourError } from "@/components/tour/tour-provider";
import { signOutError } from "@/lib/sign-out";
import { useUnsavedChanges } from "@/lib/use-unsaved-changes";

import { AccountMenu, accountInitials } from "./account-menu";
import { UnsavedChangesGuard } from "./unsaved-changes-guard";

const push = vi.fn();
const { whatsNew, nav, startTour } = vi.hoisted(() => ({
  whatsNew: { unread: false, markSeen: () => {} },
  nav: { path: "/settings" },
  startTour: vi.fn(),
}));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push, refresh: vi.fn() }),
  usePathname: () => nav.path,
}));

vi.mock("@/lib/api/client", () => ({
  getCachedBootstrap: () => ({ csrfToken: "token" }),
  invalidateBootstrap: vi.fn(),
}));

vi.mock("@/components/tour/tour-provider", async (original) => ({
  ...(await original<typeof import("@/components/tour/tour-provider")>()),
  useTour: () => ({ startTour }),
}));

vi.mock("@/components/whats-new/whats-new-provider", () => ({ useWhatsNew: () => whatsNew }));

const fetchMock = vi.fn();

function Page({ dirty = false }: { dirty?: boolean }) {
  useUnsavedChanges(dirty);

  return (
    <>
      <UnsavedChangesGuard />
      <AccountMenu email="ada@example.com" />
      <p>Outside</p>
    </>
  );
}

const avatar = () => screen.getByRole("button", { name: /Account menu/ });
const menu = () => screen.findByRole("dialog", { name: "Account" });

async function openMenu() {
  fireEvent.click(avatar());
  return within(await menu());
}

function pressOutside() {
  const outside = screen.getByText("Outside");
  fireEvent.pointerDown(outside);
  fireEvent.mouseDown(outside);
  fireEvent.pointerUp(outside);
  fireEvent.mouseUp(outside);
  fireEvent.click(outside);
}

beforeEach(() => {
  whatsNew.unread = false;
  nav.path = "/settings";
  startTour.mockReset();
  push.mockReset();
  fetchMock.mockReset();
  fetchMock.mockResolvedValue({ type: "opaqueredirect", ok: false, status: 0 });
  vi.stubGlobal("fetch", fetchMock);
});

afterEach(cleanup);

describe("AccountMenu", () => {
  it("accessible_name_starts_with_the_visible_initials", () => {
    render(<AccountMenu email="ada@example.com" displayName="Ada Lovelace" />);

    const button = screen.getByRole("button", { name: "AL, Account menu" });
    expect(button.textContent).toBe("AL");
  });

  it("initials_use_the_display_name_then_the_email", () => {
    expect(accountInitials("x@example.com", "Ada King Lovelace")).toBe("AL");
    expect(accountInitials("x@example.com", "  ada  ")).toBe("AD");
    expect(accountInitials("ada.lovelace@example.com", null)).toBe("AL");
    expect(accountInitials("ada.lovelace@example.com", "   ")).toBe("AL");
    expect(accountInitials("ada@example.com")).toBe("AD");
  });

  it("opens_from_the_avatar_with_items_in_order", async () => {
    render(<Page />);
    expect(avatar().getAttribute("data-tour")).toBe("account-menu");
    expect(avatar().className).toContain("size-11");

    const items = await openMenu();

    expect(items.getByText("ada@example.com")).toBeTruthy();
    const names = (await menu()).querySelectorAll("a, button");
    expect([...names].map((item) => item.textContent)).toEqual([
      "What's new",
      "Take the tour",
      "Settings",
      "Sign out",
    ]);
    expect(items.getByRole("link", { name: "What's new" }).getAttribute("href")).toBe("/whats-new");
    expect(items.getByRole("link", { name: "Settings" }).getAttribute("href")).toBe("/settings");
  });

  it("closes_when_a_link_is_used", async () => {
    render(<Page />);
    const items = await openMenu();

    fireEvent.click(items.getByRole("link", { name: "What's new" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  });

  it("escape_closes_and_returns_focus_to_the_avatar", async () => {
    render(<Page />);
    await openMenu();

    fireEvent.keyDown(document.activeElement ?? document.body, { key: "Escape" });

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    await waitFor(() => expect(document.activeElement).toBe(avatar()));
  });

  it("shows_dots_and_the_unread_name", async () => {
    const view = render(<Page />);
    expect(view.container.querySelector("[data-unread-dot]")).toBeNull();
    view.unmount();

    whatsNew.unread = true;
    render(<Page />);

    const button = screen.getByRole("button", { name: "AD, Account menu, new updates" });
    expect(button.querySelector("[data-unread-dot]")).toBeTruthy();
    const items = await openMenu();
    expect(
      items.getByRole("link", { name: "What's new" }).querySelector("[data-unread-dot]"),
    ).toBeTruthy();
  });

  it("stays_open_while_signing_out", async () => {
    fetchMock.mockReturnValue(new Promise(() => {}));
    render(<Page />);
    const items = await openMenu();

    fireEvent.click(items.getByRole("button", { name: "Sign out" }));
    const pending = await items.findByRole("button", { name: "Signing out…" });
    fireEvent.click(pending);
    fireEvent.keyDown(pending, { key: "Escape" });
    pressOutside();
    fireEvent.click(avatar());
    for (const name of ["What's new", "Settings"]) {
      // False means that the link did not open its page.
      expect(fireEvent.click(items.getByRole("link", { name }))).toBe(false);
    }

    expect(screen.getByRole("button", { name: "Signing out…" })).toBeTruthy();
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });

  it("shows_the_error_below_sign_out", async () => {
    fetchMock.mockResolvedValue({ type: "basic", ok: false, status: 503 });
    render(<Page />);
    const items = await openMenu();

    fireEvent.click(items.getByRole("button", { name: "Sign out" }));

    const alert = await items.findByRole("alert");
    expect(alert.textContent).toBe(signOutError);
    expect(
      items.getByRole("button", { name: "Sign out" }).compareDocumentPosition(alert) &
        Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    expect(push).not.toHaveBeenCalled();
  });

  it("clears_the_error_when_the_menu_closes", async () => {
    fetchMock.mockResolvedValue({ type: "basic", ok: false, status: 503 });
    render(<Page />);
    const items = await openMenu();
    fireEvent.click(items.getByRole("button", { name: "Sign out" }));
    fireEvent.keyDown(await items.findByRole("alert"), { key: "Escape" });
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());

    await openMenu();

    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("reopens_after_discard_and_then_signs_out", async () => {
    fetchMock.mockReturnValue(new Promise(() => {}));
    render(<Page dirty />);
    const items = await openMenu();

    fireEvent.click(items.getByRole("button", { name: "Sign out" }));
    expect(await screen.findByText("Leave without saving?")).toBeTruthy();
    expect(fetchMock).not.toHaveBeenCalled();
    fireEvent.click(screen.getByRole("button", { name: "Discard and leave" }));

    expect(
      await within(await menu()).findByRole("button", { name: "Signing out…" }),
    ).toBeTruthy();
    expect(fetchMock).toHaveBeenCalledTimes(1);

    // The edits still count as unsaved here, but a disabled link must not offer to discard them.
    for (const name of ["What's new", "Settings"]) {
      expect(fireEvent.click(within(await menu()).getByRole("link", { name }))).toBe(false);
    }
    expect(screen.queryByText("Leave without saving?")).toBeNull();
    expect(screen.getByRole("button", { name: "Signing out…" })).toBeTruthy();
  });

  it("hides_take_the_tour_on_an_interview_page_only", async () => {
    for (const [path, shown] of [
      ["/interviews/abc", false],
      ["/interviews/new", true],
      ["/interviews", true],
    ] as const) {
      nav.path = path;
      const view = render(<Page />);
      const items = await openMenu();
      expect(items.queryAllByRole("button", { name: "Take the tour" })).toHaveLength(shown ? 1 : 0);
      view.unmount();
    }
  });

  it("closes_when_the_tour_starts", async () => {
    startTour.mockResolvedValue("started");
    render(<Page />);
    const items = await openMenu();

    fireEvent.click(items.getByRole("button", { name: "Take the tour" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
  });

  it("stays_open_with_an_alert_when_the_tour_code_fails", async () => {
    startTour.mockResolvedValue("failed");
    render(<Page />);
    const items = await openMenu();

    fireEvent.click(items.getByRole("button", { name: "Take the tour" }));
    expect((await items.findByRole("alert")).textContent).toBe(tourError);

    pressOutside();
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    await openMenu();
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("escape_during_the_load_closes_the_menu_and_aborts_the_start", async () => {
    startTour.mockReturnValue(new Promise(() => {}));
    render(<Page />);
    const items = await openMenu();
    const take = items.getByRole("button", { name: "Take the tour" });
    fireEvent.click(take);
    await waitFor(() => expect(take.getAttribute("aria-disabled")).toBe("true"));
    fireEvent.click(take);
    expect(startTour).toHaveBeenCalledTimes(1);

    fireEvent.keyDown(take, { key: "Escape" });

    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(startTour.mock.calls[0][0].aborted).toBe(true);
  });

  it("reopens_after_discard_and_then_starts_the_tour", async () => {
    startTour.mockReturnValue(new Promise(() => {}));
    render(<Page dirty />);
    const items = await openMenu();

    fireEvent.click(items.getByRole("button", { name: "Take the tour" }));
    expect(startTour).not.toHaveBeenCalled();
    fireEvent.click(await screen.findByRole("button", { name: "Discard and leave" }));

    expect(await within(await menu()).findByRole("button", { name: "Take the tour" })).toBeTruthy();
    await waitFor(() => expect(startTour).toHaveBeenCalledTimes(1));
    expect(startTour.mock.calls[0][0].aborted).toBe(false);
  });
});
