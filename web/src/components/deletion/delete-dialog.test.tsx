// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";

import { DeleteDialog } from "./delete-dialog";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

function renderDialog() {
  return render(
    <DeleteDialog
      path="/api/v1/interviews/interview-1"
      title="Delete this interview?"
      body="This deletes the transcript, evaluations and report."
      triggerLabel="Delete this interview"
      confirmLabel="Delete interview"
      onDeleted={vi.fn()}
    />,
  );
}

beforeEach(() => {
  apiFetchMock.mockReset();
});

afterEach(cleanup);

it("states_the_outcome_when_the_delete_service_is_unreachable", async () => {
  apiFetchMock.mockRejectedValue(new ApiError(502, "Request failed with status 502"));

  renderDialog();
  const trigger = screen.getByRole("button", { name: "Delete this interview" });
  expect(trigger.className).toContain("border-danger/40");
  expect(trigger.className.split(/\s+/)).toContain("bg-surface");
  expect(trigger.className.split(/\s+/)).not.toContain("bg-danger");
  fireEvent.click(trigger);
  const confirm = await screen.findByRole("button", { name: "Delete interview" });
  expect(confirm.className.split(/\s+/)).toContain("bg-danger");
  fireEvent.click(confirm);

  const alert = await screen.findByRole("alert");
  expect(alert.textContent).toContain("Nothing was removed");
  expect(screen.getByRole("button", { name: "Delete interview" })).toBeTruthy();
});

it("keeps_the_confirm_button_focusable_while_the_delete_is_running", async () => {
  let fail: ((reason: unknown) => void) | undefined;
  apiFetchMock.mockImplementation(
    () =>
      new Promise((_, reject) => {
        fail = reject;
      }),
  );

  renderDialog();
  fireEvent.click(screen.getByRole("button", { name: "Delete this interview" }));
  fireEvent.click(screen.getByRole("button", { name: "Delete interview" }));

  const confirm = screen.getByRole("button", { name: "Delete interview" });
  // A disabled button drops focus to <body>, so the still-open dialog would lose its place.
  expect(confirm.hasAttribute("disabled")).toBe(false);
  expect(confirm.getAttribute("aria-disabled")).toBe("true");

  await act(async () => fail?.(new ApiError(502, "Request failed with status 502")));

  expect(screen.getByRole("alert").textContent).toContain("Nothing was removed");
});

it("shows_a_coded_api_message_instead_of_the_fallback", async () => {
  apiFetchMock.mockRejectedValue(
    new ApiError(409, "This interview is still in progress.", "INTERVIEW_IN_PROGRESS"),
  );

  renderDialog();
  fireEvent.click(screen.getByRole("button", { name: "Delete this interview" }));
  fireEvent.click(await screen.findByRole("button", { name: "Delete interview" }));

  const alert = await screen.findByRole("alert");
  expect(alert.textContent).toBe("This interview is still in progress.");
});
