// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, expect, it, vi } from "vitest";

import { ApiError } from "@/lib/api/errors";

import { DeleteAllData } from "./delete-all-data";

// The certificate check has its own mock, so that the other tests count only the deletion.
const { apiFetchMock, certificatesMock } = vi.hoisted(() => ({
  apiFetchMock: vi.fn(),
  certificatesMock: vi.fn(),
}));
vi.mock("@/lib/api/client", () => ({
  apiFetch: (...args: [string, RequestInit?]) =>
    args[0] === "/api/v1/certificates" ? certificatesMock(...args) : apiFetchMock(...args),
  invalidateBootstrap: vi.fn(),
}));

const closed = (...names: string[]) => ({
  enabled: true,
  certificates: [],
  track: null,
  closedByDataDeletion: names,
});
const general = "After this, a track with 3 or more passed challenges cannot give a certificate.";
const some = "After this, you cannot get a certificate for these tracks:";

/** Opens the dialog, types DELETE and lets the certificate check finish. */
async function openAndConfirmText() {
  fireEvent.click(screen.getByRole("button", { name: "Delete all data" }));
  const dialog = await screen.findByRole("dialog");
  fireEvent.change(within(dialog).getByLabelText("Type DELETE to confirm"), {
    target: { value: "DELETE" },
  });
  await act(async () => {});
  return dialog;
}

beforeEach(() => {
  apiFetchMock.mockReset();
  certificatesMock.mockReset();
  certificatesMock.mockResolvedValue(closed());
  window.localStorage.clear();
});

afterEach(cleanup);

it("keeps_the_delete_confirm_button_focusable_while_the_request_is_running", async () => {
  let fail: ((reason: unknown) => void) | undefined;
  apiFetchMock.mockImplementation(
    () =>
      new Promise((_, reject) => {
        fail = reject;
      }),
  );

  render(<DeleteAllData email="ada@example.com" />);
  const trigger = screen.getByRole("button", { name: "Delete all data" });
  expect(trigger.className).toContain("border-danger/40");
  expect(trigger.className.split(/\s+/)).toContain("bg-surface");
  expect(trigger.className.split(/\s+/)).not.toContain("bg-danger");
  fireEvent.click(trigger);
  const dialog = await screen.findByRole("dialog");
  fireEvent.change(within(dialog).getByLabelText("Type DELETE to confirm"), {
    target: { value: "DELETE" },
  });
  await act(async () => {});
  fireEvent.click(within(dialog).getByRole("button", { name: "Delete all data" }));

  const confirm = within(dialog).getByRole("button", { name: "Delete all data" });
  // A disabled button drops focus to <body>, so the still-open dialog would lose its place.
  expect(confirm.hasAttribute("disabled")).toBe(false);
  expect(confirm.getAttribute("aria-disabled")).toBe("true");

  await act(async () => fail?.(new ApiError(502, "Request failed with status 502")));

  expect(within(dialog).getByRole("alert").textContent).toContain("Try again");
});

it("says what happens to Signal Points and leaderboard choices", async () => {
  render(<DeleteAllData email="ada@example.com" />);
  fireEvent.click(screen.getByRole("button", { name: "Delete all data" }));

  expect((await screen.findByRole("dialog")).textContent).toContain(
    "It also deletes your Signal Points, the kudos you sent, your follows, your blocks and your Rival Challenges. The app keeps your leaderboard visibility choices, any blocked names, and the list of challenges whose reference solution you have seen.",
  );
});

it("clears saved drill progress when deleting all data succeeds", async () => {
  const assign = vi.fn();
  Object.defineProperty(window, "location", {
    value: { pathname: "/settings", search: "", assign },
    writable: true,
    configurable: true,
  });
  apiFetchMock.mockResolvedValue(undefined as never);
  window.localStorage.setItem("interview-drills-v1", JSON.stringify({ "ai-engineer": {} }));
  window.localStorage.setItem(
    "interview-drills-v1:account-a",
    JSON.stringify({ "ai-engineer": { drill: { rating: "solid", updatedAt: "now" } } }),
  );
  window.localStorage.setItem("theme", "dark");
  window.localStorage.setItem("interview-board:interview-1:turn-2", "{}");

  render(<DeleteAllData email="ada@example.com" />);
  const dialog = await openAndConfirmText();
  fireEvent.click(within(dialog).getByRole("button", { name: "Delete all data" }));

  await act(async () => {
    await Promise.resolve();
  });
  expect(assign).toHaveBeenCalledWith("/");
  expect(window.localStorage.getItem("interview-drills-v1")).toBeNull();
  expect(window.localStorage.getItem("interview-drills-v1:account-a")).toBeNull();
  expect(window.localStorage.getItem("theme")).toBe("dark");
  expect(window.localStorage.getItem("interview-board:interview-1:turn-2")).toBeNull();
});

it("names_the_account_in_the_dialog", async () => {
  render(<DeleteAllData email="ada@example.com" />);
  fireEvent.click(screen.getByRole("button", { name: "Delete all data" }));

  expect(within(await screen.findByRole("dialog")).getByText("ada@example.com")).toBeTruthy();
});

it("says that it deletes certificates and names the tracks that close (R25)", async () => {
  certificatesMock.mockResolvedValue(closed(".NET Backend Engineer", "AI Engineer"));
  render(<DeleteAllData email="ada@example.com" />);
  const dialog = await openAndConfirmText();

  expect(dialog.textContent).toContain(
    "Coding Lab attempt and certificate, every Knowledge Check attempt,",
  );
  expect(dialog.textContent).toContain(`${some} .NET Backend Engineer, AI Engineer.`);
  expect(dialog.textContent).not.toContain(general);
});

it("adds no certificate warning when no track closes (R25)", async () => {
  render(<DeleteAllData email="ada@example.com" />);
  const dialog = await openAndConfirmText();

  expect(dialog.textContent).not.toContain(some);
  expect(dialog.textContent).not.toContain(general);
});

it("warns in general when the check fails (R25)", async () => {
  certificatesMock.mockRejectedValue(new Error("down"));
  render(<DeleteAllData email="ada@example.com" />);

  expect((await openAndConfirmText()).textContent).toContain(general);
});

it("holds the confirm button while the check runs, for at most ten seconds (R48)", async () => {
  const controller = new AbortController();
  const timeout = vi.spyOn(AbortSignal, "timeout").mockReturnValue(controller.signal);
  certificatesMock.mockImplementation(
    (_url: string, init?: RequestInit) =>
      new Promise((_resolve, reject) => {
        init?.signal?.addEventListener("abort", () => reject(new Error("timeout")));
      }),
  );
  render(<DeleteAllData email="ada@example.com" />);
  const dialog = await openAndConfirmText();
  const confirm = within(dialog).getByRole("button", { name: "Delete all data" });

  expect(confirm.getAttribute("aria-disabled")).toBe("true");
  fireEvent.click(confirm);
  expect(apiFetchMock).not.toHaveBeenCalled();

  await act(async () => controller.abort());
  expect(timeout).toHaveBeenCalledWith(10_000);
  expect(confirm.getAttribute("aria-disabled")).toBe("false");
  expect(dialog.textContent).toContain(general);
  timeout.mockRestore();
});

it("warns in general when the check answer has no body", async () => {
  certificatesMock.mockResolvedValue(undefined);
  render(<DeleteAllData email="ada@example.com" />);

  expect((await openAndConfirmText()).textContent).toContain(general);
});
