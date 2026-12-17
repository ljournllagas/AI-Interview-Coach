// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";

import { DeleteAllData } from "./delete-all-data";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

beforeEach(() => {
  apiFetchMock.mockReset();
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

  render(<DeleteAllData />);
  fireEvent.click(screen.getByRole("button", { name: "Delete all data" }));
  const dialog = await screen.findByRole("dialog");
  fireEvent.change(within(dialog).getByLabelText("Type DELETE to confirm"), {
    target: { value: "DELETE" },
  });
  fireEvent.click(within(dialog).getByRole("button", { name: "Delete everything" }));

  const confirm = within(dialog).getByRole("button", { name: "Delete everything" });
  // A disabled button drops focus to <body>, so the still-open dialog would lose its place.
  expect(confirm.hasAttribute("disabled")).toBe(false);
  expect(confirm.getAttribute("aria-disabled")).toBe("true");

  await act(async () => fail?.(new ApiError(502, "Request failed with status 502")));

  expect(within(dialog).getByRole("alert").textContent).toContain("Try again");
});
