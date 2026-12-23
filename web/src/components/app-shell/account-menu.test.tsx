// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { signOutError } from "@/lib/sign-out";
import { useUnsavedChanges } from "@/lib/use-unsaved-changes";

import { AccountMenu } from "./account-menu";
import { UnsavedChangesGuard } from "./unsaved-changes-guard";

const push = vi.fn();
const { whatsNew } = vi.hoisted(() => ({ whatsNew: { unread: false, markSeen: () => {} } }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push, refresh: vi.fn() }),
  usePathname: () => "/settings",
}));

vi.mock("@/lib/api/client", () => ({
  getCachedBootstrap: () => ({ csrfToken: "token" }),
  invalidateBootstrap: vi.fn(),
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

const avatar = () => screen.getByRole("button", { name: /^Account menu/ });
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
  push.mockReset();
  fetchMock.mockReset();
  fetchMock.mockResolvedValue({ type: "opaqueredirect", ok: false, status: 0 });
  vi.stubGlobal("fetch", fetchMock);
});

afterEach(cleanup);

describe("AccountMenu", () => {
  it("opens_from_the_avatar_with_items_in_order", async () => {
    render(<Page />);
    expect(avatar().getAttribute("data-tour")).toBe("account-menu");
    expect(avatar().className).toContain("size-11");

    const items = await openMenu();

    expect(items.getByText("ada@example.com")).toBeTruthy();
    const names = (await menu()).querySelectorAll("a, button");
    expect([...names].map((item) => item.textContent)).toEqual(["What's new", "Settings", "Sign out"]);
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

    const button = screen.getByRole("button", { name: "Account menu, new updates" });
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
  });
});
