// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { writeDraft } from "@/lib/unsaved-drafts";

import { BudgetForm } from "./budget-form";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);
const account = "ada@example.com";

beforeEach(() => {
  apiFetchMock.mockReset();
  sessionStorage.clear();
});

afterEach(cleanup);

describe("BudgetForm", () => {
  it("announces_a_restored_draft", () => {
    writeDraft(`settings-budget:${account}`, { budget: "700", duration: 45 });

    render(
      <BudgetForm
        monthlyBudgetPhp={1000}
        defaultDurationMinutes={30}
        account={account}
      />,
    );

    expect((screen.getByLabelText("Monthly AI budget") as HTMLInputElement).value).toBe("700");
    expect(screen.getByText("Restored your unsaved changes")).toBeTruthy();
    expect(screen.getByText("Unsaved changes")).toBeTruthy();
  });

  it("shows_no_restored_status_without_a_draft", () => {
    render(
      <BudgetForm
        monthlyBudgetPhp={1000}
        defaultDurationMinutes={30}
        account={account}
      />,
    );

    expect(screen.queryByText("Restored your unsaved changes")).toBeNull();
  });

  it("clears_the_restored_status_after_saving", async () => {
    apiFetchMock.mockResolvedValue({ monthlyBudgetPhp: 700, defaultDurationMinutes: 45 } as never);
    writeDraft(`settings-budget:${account}`, { budget: "700", duration: 45 });

    render(
      <BudgetForm
        monthlyBudgetPhp={1000}
        defaultDurationMinutes={30}
        account={account}
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Save budget" }));

    await waitFor(() => expect(screen.queryByText("Restored your unsaved changes")).toBeNull());
    expect(sessionStorage.length).toBe(0);
  });

  it("updates_the_usage_summary_as_soon_as_a_new_cap_is_saved", async () => {
    apiFetchMock.mockResolvedValue({ monthlyBudgetPhp: 750, defaultDurationMinutes: 30 } as never);

    render(
      <BudgetForm
        monthlyBudgetPhp={1000}
        defaultDurationMinutes={30}
        usage={{ spentPhp: 0, capPhp: 1000, remainingPhp: 1000 }}
        account={account}
      />,
    );

    expect(screen.getByText(/of ₱1,000 used this month/)).toBeTruthy();
    expect(screen.getByText(/^This app never charges you\./)).toBeTruthy();

    const input = screen.getByLabelText("Monthly AI budget");
    fireEvent.change(input, { target: { value: "750" } });
    fireEvent.click(screen.getByRole("button", { name: "Save budget" }));

    expect(await screen.findByText(/of ₱750 used this month/)).toBeTruthy();
    expect(screen.getByText("₱750 remaining")).toBeTruthy();
    expect(screen.getByText("Saved")).toBeTruthy();
    expect(screen.queryByText("Nothing to save yet")).toBeNull();
  });

  it("uses_the_designed_inline_budget_error_instead_of_native_validation", async () => {
    render(
      <BudgetForm
        monthlyBudgetPhp={1000}
        defaultDurationMinutes={30}
        account={account}
      />,
    );

    const input = screen.getByLabelText("Monthly AI budget") as HTMLInputElement;
    const form = input.closest("form") as HTMLFormElement;
    expect(form.noValidate).toBe(true);

    fireEvent.change(input, { target: { value: "400" } });
    fireEvent.click(screen.getByRole("button", { name: "Save budget" }));

    const alert = await screen.findByRole("alert");
    expect(alert.textContent).toBe("Choose a budget between 500 and 1,000.");
    expect(input.getAttribute("aria-invalid")).toBe("true");
    expect(input.getAttribute("aria-describedby")).toBe(alert.id);
    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it("names AI consent in the inactive notice when only consent is missing", () => {
    render(
      <BudgetForm
        monthlyBudgetPhp={1000}
        defaultDurationMinutes={30}
        usage={{ spentPhp: 0, capPhp: 1000, remainingPhp: 1000 }}
        account={account}
        aiInactive
        aiInactiveAction="review AI consent"
      />,
    );

    const notice = screen.getByText(/AI features are off, so this budget is not being used/);
    expect(notice.textContent).toContain("saved for when you review AI consent");
    expect(notice.textContent).not.toMatch(/Gemini API key/);
  });

  it("marks the budget as inactive instead of showing spend when AI is off", () => {
    render(
      <BudgetForm
        monthlyBudgetPhp={1000}
        defaultDurationMinutes={30}
        usage={{ spentPhp: 0, capPhp: 1000, remainingPhp: 1000 }}
        account={account}
        aiInactive
      />,
    );

    expect(screen.getByText(/AI features are off, so this budget is not being used/)).toBeTruthy();
    expect(screen.queryByText(/used this month/)).toBeNull();
    expect(screen.queryByText(/remaining/)).toBeNull();
    expect((screen.getByLabelText("Monthly AI budget") as HTMLInputElement).value).toBe("1000");
  });
});
