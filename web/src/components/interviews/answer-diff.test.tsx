// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import { AnswerDiffView } from "./answer-diff";

afterEach(cleanup);

describe("AnswerDiffView", () => {
  it("renders_the_default_heading_added_points_and_labelled_changes", () => {
    const { container } = render(<AnswerDiffView original="Keep. Old." stronger="Keep. New." />);

    const section = screen.getByRole("region", { name: "What the stronger answer adds" });
    expect(section.tagName).toBe("SECTION");
    expect(section.getAttribute("aria-label")).toBe("What the stronger answer adds");
    expect(screen.getByRole("heading", { level: 4, name: "What the stronger answer adds" })).toBeTruthy();
    expect(section.className).toContain("bg-background/60");
    expect(section.className).not.toContain("print:hidden");

    const points = screen.getByRole("list", { name: "Added points" });
    expect(within(points).getByText("New.")).toBeTruthy();

    const details = screen.getByText("Full comparison").closest("details") as HTMLDetailsElement;
    expect(details).toBeTruthy();
    expect(details.open).toBe(false);

    fireEvent.click(screen.getByText("Full comparison"));
    expect(details.open).toBe(true);

    const changes = screen.getByRole("list", { name: "Answer changes" });
    const items = within(changes).getAllByRole("listitem");
    expect(items).toHaveLength(2);
    const changedItem = screen.getByText("Changed").closest("li");
    expect(changedItem).toBeTruthy();
    expect(changedItem?.textContent).toContain("Your answer:");
    expect(changedItem?.textContent).toContain("Old.");
    expect(changedItem?.textContent).toContain("Stronger answer:");
    expect(changedItem?.textContent).toContain("New.");
    expect(changedItem?.className).toContain("border-warning/30");
    expect(changedItem?.className).toContain("bg-warning/5");
    expect(changedItem?.querySelector("del")).toBeNull();
    expect(changedItem?.querySelector("ins")).toBeNull();
    expect(changedItem?.textContent).not.toContain("Removed");
    expect(container.querySelector("button")).toBeNull();
    expect(container.querySelectorAll("a")).toHaveLength(0);
  });

  it("renders_a_custom_heading_and_labels", () => {
    render(
      <AnswerDiffView
        original="Keep. Old."
        stronger="Keep. New."
        heading="What the new answer adds"
        originalLabel="First answer"
        strongerLabel="New answer"
        onlyOriginalLabel="Only in your first answer"
      />,
    );

    const section = screen.getByRole("region", { name: "What the new answer adds" });
    expect(section.getAttribute("aria-label")).toBe("What the new answer adds");
    expect(screen.getByRole("heading", { level: 4, name: "What the new answer adds" })).toBeTruthy();
    const changedItem = screen.getByText("Changed").closest("li");
    expect(changedItem?.textContent).toContain("First answer:");
    expect(changedItem?.textContent).toContain("New answer:");
    expect(changedItem?.querySelector("del, s")).toBeNull();
  });

  it("renders_an_added_item_with_success_tint", () => {
    render(<AnswerDiffView original="Keep." stronger="Keep. Extra." />);

    const label = screen.getByText("Added");
    expect(label).toBeTruthy();
    const points = screen.getByRole("list", { name: "Added points" });
    expect(within(points).getByText("Extra.")).toBeTruthy();
    const item = label.closest("li");
    expect(item?.className).toContain("border-success/30");
    expect(item?.className).toContain("bg-success/5");
    expect(
      (screen.getByText("Full comparison").closest("details") as HTMLDetailsElement).open,
    ).toBe(false);
  });

  it("labels_a_removal_as_only_in_your_answer_without_danger_colour", () => {
    render(<AnswerDiffView original="Keep. Drop." stronger="Keep." />);

    expect(screen.getByRole("heading", { level: 4, name: "What the stronger answer adds" })).toBeTruthy();
    const changes = screen.getByRole("list", { name: "Answer changes" });
    expect(within(changes).getByText("Only in your answer")).toBeTruthy();
    expect(within(changes).getByText("Drop.")).toBeTruthy();
    expect(within(changes).queryByText("Removed")).toBeNull();
    expect(screen.queryByText("Removed")).toBeNull();
    expect(screen.queryByRole("list", { name: "Added points" })).toBeNull();
    const item = screen.getByText("Only in your answer").closest("li");
    expect(item?.className).not.toContain("danger");
    expect(item?.querySelector("del, s")).toBeNull();
  });

  it("renders_a_custom_only_in_label_for_first_answer_removals", () => {
    render(
      <AnswerDiffView
        original="Keep. Drop."
        stronger="Keep."
        originalLabel="First answer"
        strongerLabel="New answer"
        onlyOriginalLabel="Only in your first answer"
      />,
    );

    const changes = screen.getByRole("list", { name: "Answer changes" });
    expect(within(changes).getByText("Only in your first answer")).toBeTruthy();
    expect(within(changes).queryByText("Removed")).toBeNull();
  });

  it("renders_nothing_when_added_points_are_the_whole_stronger_answer", () => {
    const { container, unmount } = render(
      <AnswerDiffView original="Old answer." stronger="New   answer.\n" />,
    );
    expect(container.firstChild).toBeNull();
    unmount();

    const multi = render(
      <AnswerDiffView original="Old answer." stronger="New answer. More detail." />,
    );
    expect(multi.container.firstChild).toBeNull();
  });

  it("renders_nothing_for_five_sentence_or_200_character_replacements", () => {
    const five = render(
      <AnswerDiffView
        original="Old answer."
        stronger="One. Two. Three. Four. Five."
      />,
    );
    expect(five.container.firstChild).toBeNull();
    five.unmount();

    const longSentence = `${"a".repeat(199)}.`;
    const long = render(
      <AnswerDiffView original="Old answer." stronger={longSentence} />,
    );
    expect(long.container.firstChild).toBeNull();
  });

  it("renders_nothing_for_identical_blank_missing_or_over_limit_answers", () => {
    const cases = [
      <AnswerDiffView key="same" original="Same." stronger="Same." />,
      <AnswerDiffView key="blank" original="   " stronger="Text." />,
      <AnswerDiffView key="missing" original={null} stronger={undefined} />,
      <AnswerDiffView key="long" original={"a".repeat(12001)} stronger="Text." />,
    ];

    for (const element of cases) {
      const { container, unmount } = render(element);
      expect(container.firstChild).toBeNull();
      unmount();
    }
  });

  it("renders_literal_markup_as_text_without_injecting_elements", () => {
    const { container } = render(
      <AnswerDiffView
        original="Shared. <script>alert(1)</script>."
        stronger="Shared. <img src=x onerror=alert(1)>."
      />,
    );

    expect(container.querySelector("script")).toBeNull();
    expect(container.querySelector("img")).toBeNull();
    const changes = screen.getByRole("list", { name: "Answer changes" });
    expect(within(changes).getByText("<script>alert(1)</script>.")).toBeTruthy();
    expect(within(changes).getByText("<img src=x onerror=alert(1)>.")).toBeTruthy();
  });
});
