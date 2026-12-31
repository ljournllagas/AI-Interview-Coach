import { describe, expect, it } from "vitest";

import { courseList, resultFor } from "./result";

describe("ready check result", () => {
  it.each([
    [5, "You can read basic code", "Choose a Career Profile", "See free courses"],
    [4, "You can read basic code", "Choose a Career Profile", "See free courses"],
    [3, "You know the basics, with some gaps", "See free courses", "Start in the app anyway"],
    [2, "You know the basics, with some gaps", "See free courses", "Start in the app anyway"],
    [1, "Start with a free course", "See free courses", "Look around the app anyway"],
    [0, "Start with a free course", "See free courses", "Look around the app anyway"],
  ])("R6: %i right answers", (score, title, main, link) => {
    const result = resultFor(score);

    expect(result.title).toBe(title);
    expect(result.main.label).toBe(main);
    expect(result.link.label).toBe(link);
    for (const action of [result.main, result.link]) {
      expect(action.to).toBe(action.label === "See free courses" ? "courses" : "profiles");
    }
  });

  it("R9: a chosen language gets its course, then CS50x", () => {
    expect(courseList("python").map((course) => course.name)).toEqual([
      "Python Programming Fundamentals, freeCodeCamp",
      "CS50x, Introduction to Computer Science, Harvard",
    ]);
  });

  it("R9: with no language, CS50x stands first, then the other three", () => {
    const names = courseList(null).map((course) => course.name);

    expect(names).toHaveLength(4);
    expect(names[0]).toBe("CS50x, Introduction to Computer Science, Harvard");
  });

  it("R12: no result text has a percent, a label for a person or a job promise", () => {
    const text = [0, 2, 4].map((score) => JSON.stringify(resultFor(score))).join(" ");

    expect(text).not.toMatch(/%|failed|beginner|\bjob\b|\bhired\b/i);
  });
});
