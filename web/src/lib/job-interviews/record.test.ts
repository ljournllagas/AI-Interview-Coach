import { describe, expect, it } from "vitest";

import { addLines } from "./record";

describe("addLines", () => {
  it("skips_blank_lines_and_trims_the_others", () => {
    expect(addLines("  One?  \n\n   \r\nTwo?\n", 0)).toEqual({
      added: ["One?", "Two?"],
      rest: "",
      overLimit: 0,
      tooLong: false,
    });
  });

  it("keeps_the_lines_past_30_questions_in_the_box", () => {
    expect(addLines("One?\nTwo?\nThree?", 29)).toEqual({
      added: ["One?"],
      rest: "Two?\nThree?",
      overLimit: 2,
      tooLong: false,
    });
  });

  it("keeps_a_line_of_1001_characters_and_adds_one_of_1000", () => {
    const long = "a".repeat(1001);
    const fits = "b".repeat(1000);

    expect(addLines(`${long}\n${fits}`, 0)).toEqual({
      added: [fits],
      rest: long,
      overLimit: 0,
      tooLong: true,
    });
  });
});
