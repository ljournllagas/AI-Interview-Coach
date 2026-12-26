// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";

import { DeleteAccountDialog } from "./delete-account-dialog";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);
const invalidateBootstrapMock = vi.mocked(invalidateBootstrap);
const assign = vi.fn();

beforeEach(() => {
  apiFetchMock.mockReset();
  invalidateBootstrapMock.mockReset();
  assign.mockReset();
  window.localStorage.clear();
  Object.defineProperty(window, "location", {
    value: { pathname: "/settings", search: "", assign },
    writable: true,
    configurable: true,
  });
});

afterEach(cleanup);

async function openAndConfirm() {
  const trigger = screen.getByRole("button", { name: "Delete account" });
  expect(trigger.className).toContain("border-danger/40");
  expect(trigger.className.split(/\s+/)).toContain("bg-surface");
  expect(trigger.className.split(/\s+/)).not.toContain("bg-danger");
  fireEvent.click(trigger);
  const dialog = await screen.findByRole("dialog");
  const input = within(dialog).getByLabelText("Type DELETE to confirm");
  expect(input.getAttribute("aria-describedby")).toBe("delete-account-consequence");
  expect(within(dialog).getByText(/permanently deletes your account/).id).toBe(
    "delete-account-consequence",
  );
  fireEvent.change(input, {
    target: { value: "DELETE" },
  });
  const confirm = within(dialog).getByRole("button", { name: "Delete account" });
  expect(confirm.className.split(/\s+/)).toContain("bg-danger");
  fireEvent.click(confirm);
  return dialog;
}

describe("DeleteAccountDialog", () => {
  it("requires typed DELETE, calls the account endpoint and navigates to sign in", async () => {
    apiFetchMock.mockResolvedValue(undefined as never);
    window.localStorage.setItem("interview-drills-v1", JSON.stringify({ "ai-engineer": {} }));
    window.localStorage.setItem(
      "interview-drills-v1:account-a",
      JSON.stringify({ "ai-engineer": { drill: { rating: "solid", updatedAt: "now" } } }),
    );
    window.localStorage.setItem("theme", "dark");
    window.localStorage.setItem("interview-board:interview-1:turn-2", "{}");
    render(<DeleteAccountDialog email="ada@example.com" />);

    await openAndConfirm();

    await waitFor(() => expect(assign).toHaveBeenCalledWith("/signin"));
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/account", {
      method: "DELETE",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ confirm: "DELETE" }),
    });
    expect(invalidateBootstrapMock).toHaveBeenCalled();
    expect(window.localStorage.getItem("interview-drills-v1")).toBeNull();
    expect(window.localStorage.getItem("interview-drills-v1:account-a")).toBeNull();
    expect(window.localStorage.getItem("theme")).toBe("dark");
    expect(window.localStorage.getItem("interview-board:interview-1:turn-2")).toBeNull();
  });

  it("names_the_account_in_the_dialog", async () => {
    render(<DeleteAccountDialog email="ada@example.com" />);
    fireEvent.click(screen.getByRole("button", { name: "Delete account" }));

    expect(within(await screen.findByRole("dialog")).getByText("ada@example.com")).toBeTruthy();
  });

  it("shows the re-authentication notice on REAUTH_REQUIRED", async () => {
    apiFetchMock.mockRejectedValue(
      new ApiError(403, "Sign in again to delete your account.", "REAUTH_REQUIRED"),
    );
    render(<DeleteAccountDialog email="ada@example.com" />);

    const dialog = await openAndConfirm();

    expect(await within(dialog).findByText(/Sign in again to continue/)).toBeTruthy();
    expect(assign).not.toHaveBeenCalled();
  });
});
