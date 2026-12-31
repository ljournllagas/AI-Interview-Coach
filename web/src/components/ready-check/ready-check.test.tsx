// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import type { ComponentProps } from "react";
import { afterEach, describe, expect, it, vi } from "vitest";

import ReadyPage from "@/app/ready/page";
import { questions } from "@/lib/ready-check/questions";
import { resultFor } from "@/lib/ready-check/result";

import { ReadyCheck } from "./ready-check";

// Prefetch only happens in production, so a test of the prop is the cheap proof of R1.
vi.mock("next/link", () => ({
  default: ({ prefetch, ...props }: ComponentProps<"a"> & { prefetch?: boolean }) => (
    <a data-prefetch={String(prefetch)} {...props} />
  ),
}));

afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

const notSure = "I am not sure";
const right = questions.map((question) => question.answer);

function choose(option: string) {
  fireEvent.click(screen.getByRole("radio", { name: option }));
  fireEvent.click(screen.getByRole("button", { name: "Next" }));
}

function finish(answers: string[], language = "Python") {
  render(<ReadyCheck />);
  choose(language);
  answers.forEach(choose);
}

const title = () => screen.getByRole("heading", { level: 1 });
const text = () => document.body.textContent ?? "";
const courseLinks = () =>
  screen.getAllByRole("link").filter((link) => link.getAttribute("target") === "_blank");

describe("ReadyCheck", () => {
  it("R2: asks for the language first, with four choices", () => {
    render(<ReadyCheck />);

    expect(screen.getByRole("group", { name: "Which language do you know best?" })).toBeTruthy();
    expect(screen.getAllByRole("radio").map((radio) => radio.getAttribute("value"))).toEqual([
      "csharp",
      "python",
      "javascript",
      "none",
    ]);
  });

  it("R3: shows one question with its code, four answers and I am not sure", () => {
    render(<ReadyCheck />);
    choose("C#");

    expect(text()).toContain("Question 1 of 5 · C#");
    expect(document.querySelector("pre")?.textContent).toBe(questions[0].code.csharp);
    expect(screen.getByRole("figure").querySelector("figcaption")?.textContent).toBe("Code in C#");
    expect(screen.getAllByRole("radio")).toHaveLength(5);
    expect(screen.getByRole("radio", { name: notSure })).toBeTruthy();
    expect(text()).not.toMatch(/right answer|wrong|correct/i);
  });

  it("R3: stays on the question until one answer is chosen", () => {
    render(<ReadyCheck />);
    choose("C#");
    fireEvent.click(screen.getByRole("button", { name: "Next" }));

    expect(text()).toContain("Question 1 of 5");
  });

  it("R17: moves focus to the heading of the next question and of the result", () => {
    render(<ReadyCheck />);
    expect(document.activeElement).toBe(document.body);

    choose("Python");
    expect(document.activeElement).toBe(title());

    choose(right[0]);
    expect(text()).toContain("Question 2 of 5");
    expect(document.activeElement).toBe(title());
    // The radios of the new question start empty.
    expect(document.querySelector("input:checked")).toBeNull();

    right.slice(1).forEach(choose);
    expect(document.activeElement).toBe(title());
    expect(title().textContent).toBe("You can read basic code");
  });

  it("R5, R7, R9: None of them yet shows the courses with no question", () => {
    render(<ReadyCheck />);
    choose("None of them yet");

    expect(title().textContent).toBe("Start with a free course");
    expect(screen.queryByRole("radio")).toBeNull();
    expect(courseLinks()).toHaveLength(4);
    expect(courseLinks()[0].textContent).toContain("CS50x");
    expect(text()).toContain("This page saved nothing.");
    expect(text()).toContain("Came here from the setup? Close this tab to go back to it.");
    expect(text()).not.toContain("Five questions cannot measure you.");
    expect(text()).not.toContain("The five questions");
  });

  it("R6, R7, R8: after five right answers, shows the title and each question with both answers", () => {
    finish(right);

    expect(title().textContent).toBe("You can read basic code");
    expect(text()).toContain(resultFor(5).text);
    expect(text()).toContain("Five questions cannot measure you. This is only a suggestion.");
    expect(text()).toContain("This page saved nothing.");
    const items = screen.getAllByRole("listitem").filter((item) => item.querySelector("pre"));
    expect(items).toHaveLength(5);
    items.forEach((item, index) => {
      expect(item.querySelector("pre")?.textContent).toBe(questions[index].code.python);
      expect(item.textContent).toContain(`Your answer: ${right[index]}`);
      expect(item.textContent).toContain(`Right answer: ${right[index]}`);
      expect(item.textContent).toContain(questions[index].why.replaceAll("`", ""));
    });
  });

  it("R6, R8, R11: I am not sure is not right, and the app is still one press away", () => {
    finish(Array(5).fill(notSure));

    expect(title().textContent).toBe("Start with a free course");
    expect(text()).toContain(`Your answer: ${notSure}`);
    expect(
      screen.getByRole("link", { name: "Look around the app anyway" }).getAttribute("href"),
    ).toBe("/career-profiles");
  });

  it.each([
    [right, "Choose a Career Profile"],
    [[...right.slice(0, 2), notSure, notSure, notSure], "Start in the app anyway"],
    [Array<string>(5).fill(notSure), "Look around the app anyway"],
  ])("R1, R11: %s opens the app and is not prefetched", (answers, name) => {
    finish(answers);

    const link = screen.getByRole("link", { name });
    expect(link.getAttribute("href")).toBe("/career-profiles");
    expect(link.getAttribute("data-prefetch")).toBe("false");
  });

  it("R6: See free courses moves focus to the heading of the list", () => {
    finish(right);

    fireEvent.click(screen.getByRole("button", { name: "See free courses" }));

    expect(document.activeElement).toBe(
      screen.getByRole("heading", { level: 2, name: "Free courses" }),
    );
  });

  it("R9, R10: lists the course of the language, then CS50x, each in a new tab", () => {
    finish(right, "JavaScript");

    expect(courseLinks().map((link) => link.textContent)).toEqual([
      "Web Design with HTML, CSS, and JavaScript, freeCodeCamp (opens in a new tab)",
      "CS50x, Introduction to Computer Science, Harvard (opens in a new tab)",
    ]);
    expect(courseLinks()[0].getAttribute("rel")).toBe("noreferrer noopener");
    expect(text()).toContain("These sites are not part of this app.");
    expect(text()).toContain("The course is free. The certificate from edX is not.");
  });

  it.each([right, Array<string>(5).fill(notSure)])(
    "R12: has no percent, label for a person or job promise (%s)",
    (...answers) => {
      finish(answers);

      expect(text()).not.toMatch(/%|failed|beginner|\bjob\b|\bhired\b/i);
    },
  );

  it("R13: stores and sends nothing, and starts again after a new load", () => {
    const stored = vi.spyOn(Storage.prototype, "setItem");
    const sent = vi.fn();
    vi.stubGlobal("fetch", sent);

    finish(right);
    cleanup();
    render(<ReadyCheck />);

    expect(screen.getByRole("group", { name: "Which language do you know best?" })).toBeTruthy();
    expect(stored).not.toHaveBeenCalled();
    expect(sent).not.toHaveBeenCalled();
    expect(document.cookie).toBe("");
    vi.unstubAllGlobals();
  });

  it("R1: the page's brand link is not prefetched", () => {
    render(<ReadyPage />);

    const home = screen.getAllByRole("link").find((link) => link.getAttribute("href") === "/");
    expect(home?.getAttribute("data-prefetch")).toBe("false");
  });
});
