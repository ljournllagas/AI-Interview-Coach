// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";

import { ReportProblem } from "./report-problem";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);
const note = () => screen.getByRole("textbox", { name: "Note (optional)" }) as HTMLTextAreaElement;
const reason = () => screen.getByRole("combobox", { name: "Reason" }) as HTMLSelectElement;

function fill() {
  render(<ReportProblem contentType="glossary_term" contentId="term-1" />);
  fireEvent.click(screen.getByRole("button", { name: "Report a problem" }));
  fireEvent.change(reason(), { target: { value: "out_of_date" } });
  fireEvent.change(note(), { target: { value: "Old version." } });
  fireEvent.click(screen.getByRole("button", { name: "Send report" }));
}

beforeEach(() => {
  apiFetchMock.mockReset();
});
afterEach(cleanup);

describe("report a problem", () => {
  it("R23 sends the reason and note, then confirms", async () => {
    apiFetchMock.mockResolvedValue(undefined);
    fill();

    expect((await screen.findByRole("status")).textContent).toBe("Report sent.");
    expect(apiFetchMock.mock.calls[0][0]).toBe("/api/v1/content-reports");
    expect(apiFetchMock.mock.calls[0][1]?.method).toBe("PUT");
    expect(JSON.parse(String(apiFetchMock.mock.calls[0][1]?.body))).toEqual({
      contentType: "glossary_term",
      contentId: "term-1",
      reason: "out_of_date",
      note: "Old version.",
    });
  });

  it("moves focus to the reason, back to the button and then to the confirmation", async () => {
    apiFetchMock.mockResolvedValue(undefined);
    render(<ReportProblem contentType="glossary_term" contentId="term-1" />);
    const button = () => screen.getByRole("button", { name: "Report a problem" });

    fireEvent.click(button());
    expect(document.activeElement).toBe(reason());
    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));
    expect(document.activeElement).toBe(button());
    fireEvent.click(button());
    fireEvent.click(screen.getByRole("button", { name: "Send report" }));
    const sent = await screen.findByRole("status");
    expect(document.activeElement).toBe(sent);
  });

  it("leaves the focus where the learner moved it while the report was sending", async () => {
    let finish = () => {};
    apiFetchMock.mockReturnValue(new Promise<void>((resolve) => (finish = resolve)));
    render(<input aria-label="Search" />);
    fill();
    screen.getByRole("textbox", { name: "Search" }).focus();
    finish();

    await screen.findByRole("status");
    expect(document.activeElement).toBe(screen.getByRole("textbox", { name: "Search" }));
  });

  it("keeps Cancel off while the report is sending, so the focus has a place to go", () => {
    apiFetchMock.mockReturnValue(new Promise<void>(() => {}));
    fill();

    expect(screen.getByRole("button", { name: "Cancel" })).toHaveProperty("disabled", true);
  });

  it("shows why the note was refused", async () => {
    apiFetchMock.mockRejectedValue(
      new ApiError(400, "One or more validation errors occurred.", undefined, {
        note: ["Remove the hidden characters from the note."],
      }),
    );
    fill();

    expect((await screen.findByRole("alert")).textContent).toBe(
      "Remove the hidden characters from the note.",
    );
  });

  it("R23 says who reads the note and keeps the input after a failure", async () => {
    apiFetchMock.mockRejectedValue(new ApiError(429, "Try again tomorrow.", "CONTENT_REPORT_LIMIT"));
    fill();

    expect((await screen.findByRole("alert")).textContent).toBe("Try again tomorrow.");
    expect(
      screen.getByText("The app owner reads this note. Do not write private details."),
    ).toBeTruthy();
    expect(reason().value).toBe("out_of_date");
    expect(note().value).toBe("Old version.");
  });
});

it("starts its text at the left edge of the column (R44)", () => {
  render(<ReportProblem contentType="glossary_term" contentId="term-1" />);

  const button = screen.getByRole("button", { name: "Report a problem" });
  expect(button.classList.contains("px-0")).toBe(true);
  expect(button.classList.contains("px-5")).toBe(false);
});
