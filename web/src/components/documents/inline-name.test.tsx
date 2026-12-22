// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { ApiError } from "@/lib/api/errors";

import { InlineName } from "./inline-name";

afterEach(cleanup);

describe("InlineName", () => {
  it("renders a visible H1 and opens a wrapping edit field on request", () => {
    render(
      <InlineName
        value="Senior .NET Engineer - payments platform"
        placeholder="Untitled job"
        headingPrefix="Job description: "
        onSave={async () => {}}
      />,
    );

    const heading = screen.getByRole("heading", {
      level: 1,
      name: "Job description: Senior .NET Engineer - payments platform",
    });
    expect(heading.className).not.toContain("sr-only");
    expect(heading.className).toContain("break-words");
    expect(heading.querySelector("span.sr-only")?.textContent).toBe("Job description:");
    expect(heading.textContent).toBe(
      "Job description: Senior .NET Engineer - payments platform",
    );
    expect(screen.queryByRole("textbox", { name: "Name" })).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Edit title" }));

    const field = screen.getByRole("textbox", { name: "Name" }) as HTMLTextAreaElement;
    expect(field.tagName).toBe("TEXTAREA");
    expect(field.value).toBe("Senior .NET Engineer - payments platform");
    expect(field.rows).toBe(1);
    expect(field.placeholder).toBe("Untitled job");
    expect(field.getAttribute("aria-describedby")).toBe("inline-name-help");
    expect(screen.getByText("Edit the title here; it saves when you leave the field.")).toBeTruthy();
    expect(document.activeElement).toBe(field);
  });

  it("shows the placeholder as the visible heading when the value is empty", () => {
    render(
      <InlineName
        value={null}
        placeholder="Untitled job"
        headingPrefix="Job description: "
        onSave={async () => {}}
      />,
    );

    const heading = screen.getByRole("heading", { level: 1, name: "Job description: Untitled job" });
    expect(heading.className).not.toContain("sr-only");
    expect(heading.textContent).toBe("Job description: Untitled job");
  });

  it("cancels on Escape and restores focus to Edit title without saving", () => {
    const onSave = vi.fn(async () => {});
    render(<InlineName value="Backend Engineer" placeholder="Untitled job" onSave={onSave} />);

    fireEvent.click(screen.getByRole("button", { name: "Edit title" }));
    const field = screen.getByRole("textbox", { name: "Name" });
    fireEvent.change(field, { target: { value: "Changed" } });
    fireEvent.keyDown(field, { key: "Escape" });

    const editButton = screen.getByRole("button", { name: "Edit title" });
    expect(document.activeElement).toBe(editButton);
    expect(screen.getByRole("heading", { level: 1, name: "Backend Engineer" })).toBeTruthy();
    expect(screen.queryByRole("textbox", { name: "Name" })).toBeNull();
    expect(onSave).not.toHaveBeenCalled();
  });

  it("saves trimmed changes on blur and Enter, and exits on no change", async () => {
    const onSave = vi.fn(async () => {});
    const { rerender } = render(
      <InlineName value="Backend Engineer" placeholder="Untitled job" onSave={onSave} />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Edit title" }));
    const field = screen.getByRole("textbox", { name: "Name" });
    fireEvent.change(field, { target: { value: "  Staff Engineer  " } });
    fireEvent.blur(field);

    await waitFor(() => expect(onSave).toHaveBeenCalledWith("Staff Engineer"));
    await waitFor(() =>
      expect(screen.queryByRole("textbox", { name: "Name" })).toBeNull(),
    );
    rerender(
      <InlineName value="Staff Engineer" placeholder="Untitled job" onSave={onSave} />,
    );
    expect(screen.getByRole("heading", { level: 1, name: "Staff Engineer" })).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: "Edit title" }));
    const secondField = screen.getByRole("textbox", { name: "Name" });
    fireEvent.change(secondField, { target: { value: "Principal Engineer" } });
    fireEvent.keyDown(secondField, { key: "Enter" });

    await waitFor(() => expect(onSave).toHaveBeenLastCalledWith("Principal Engineer"));
    await waitFor(() =>
      expect(screen.queryByRole("textbox", { name: "Name" })).toBeNull(),
    );
    expect(document.activeElement).toBe(screen.getByRole("button", { name: "Edit title" }));

    onSave.mockClear();
    fireEvent.click(screen.getByRole("button", { name: "Edit title" }));
    fireEvent.blur(screen.getByRole("textbox", { name: "Name" }));
    await waitFor(() =>
      expect(screen.queryByRole("textbox", { name: "Name" })).toBeNull(),
    );
    expect(onSave).not.toHaveBeenCalled();
  });

  it("keeps edit mode and shows the save error when saving fails", async () => {
    const onSave = vi
      .fn<() => Promise<void>>()
      .mockRejectedValueOnce(new ApiError(400, "Too long.", "VALIDATION"));
    render(<InlineName value="Backend Engineer" placeholder="Untitled job" onSave={onSave} />);

    fireEvent.click(screen.getByRole("button", { name: "Edit title" }));
    const field = screen.getByRole("textbox", { name: "Name" }) as HTMLTextAreaElement;
    fireEvent.change(field, { target: { value: "New title" } });
    fireEvent.blur(field);

    const alert = await screen.findByRole("alert");
    expect(alert.textContent).toBe("Couldn't save. Try again.");
    expect(alert.tabIndex).toBe(-1);
    expect(alert.className).toContain("focus:ring-2");
    expect(alert.className).toContain("focus:ring-[var(--color-focus-ring)]");
    expect(alert.className).not.toContain("focus-visible:ring");
    await waitFor(() => expect(document.activeElement).toBe(alert));
    expect((screen.getByRole("textbox", { name: "Name" }) as HTMLTextAreaElement).value).toBe(
      "New title",
    );
    expect(onSave).toHaveBeenCalledTimes(1);
  });

  it("cancels on Escape from the focused save error alert and restores focus to Edit title", async () => {
    const onSave = vi
      .fn<() => Promise<void>>()
      .mockRejectedValueOnce(new ApiError(400, "Too long.", "VALIDATION"));
    render(<InlineName value="Backend Engineer" placeholder="Untitled job" onSave={onSave} />);

    fireEvent.click(screen.getByRole("button", { name: "Edit title" }));
    const field = screen.getByRole("textbox", { name: "Name" });
    fireEvent.change(field, { target: { value: "New title" } });
    fireEvent.blur(field);

    const alert = await screen.findByRole("alert");
    await waitFor(() => expect(document.activeElement).toBe(alert));

    fireEvent.keyDown(alert, { key: "Escape" });

    const editButton = screen.getByRole("button", { name: "Edit title" });
    expect(document.activeElement).toBe(editButton);
    expect(screen.queryByRole("textbox", { name: "Name" })).toBeNull();
    expect(screen.getByRole("heading", { level: 1, name: "Backend Engineer" })).toBeTruthy();
    expect(onSave).toHaveBeenCalledTimes(1);
  });

  it("syncs a server-filled value into the display and the next edit draft", () => {
    const { rerender } = render(
      <InlineName value={null} placeholder="Untitled job" onSave={async () => {}} />,
    );

    expect(screen.getByRole("heading", { level: 1, name: "Untitled job" })).toBeTruthy();
    rerender(
      <InlineName value="Filled by analysis" placeholder="Untitled job" onSave={async () => {}} />,
    );
    expect(
      screen.getByRole("heading", { level: 1, name: "Filled by analysis" }),
    ).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Edit title" }));
    expect(
      (screen.getByRole("textbox", { name: "Name" }) as HTMLTextAreaElement).value,
    ).toBe("Filled by analysis");
  });
});
