import { describe, expect, it } from "vitest";

import { lessonSections } from "./sections";
import {
  explainerModes,
  ExplainerExplanationMaxLength,
  explainerSectionLabelMaxLength,
} from "./types";

describe("explainer types", () => {
  it("declares the ordered modes, labels and bounds", () => {
    expect(explainerModes).toEqual([
      { mode: "simpler", label: "Explain this simply" },
      { mode: "example", label: "Give another example" },
      { mode: "why", label: "Why does this matter?" },
    ]);
    expect(ExplainerExplanationMaxLength).toBe(2000);
    expect(explainerSectionLabelMaxLength).toBe(120);
  });
});

describe("lessonSections", () => {
  it("returns no sections without headings", () => {
    expect(lessonSections("")).toEqual([]);
    expect(lessonSections("Just text\nmore text")).toEqual([]);
  });

  it("keeps a non-whitespace introduction before headings", () => {
    expect(lessonSections("Intro line\n\n## First\nBody A\n\n## Second\nBody B")).toEqual([
      { index: 0, label: "Introduction" },
      { index: 1, label: "First" },
      { index: 2, label: "Second" },
    ]);
  });

  it("omits a blank introduction and keeps heading-only sections", () => {
    expect(lessonSections("\n  \n## First\nBody")).toEqual([{ index: 0, label: "First" }]);
    expect(lessonSections("## Only")).toEqual([{ index: 0, label: "Only" }]);
    expect(lessonSections("## One\n## Two")).toEqual([
      { index: 0, label: "One" },
      { index: 1, label: "Two" },
    ]);
  });

  it("treats CRLF and CR bodies like LF", () => {
    const lf = lessonSections("Intro\n## First\nBody\n## Second\nBody 2");
    expect(lessonSections("Intro\r\n## First\r\nBody\r\n## Second\r\nBody 2")).toEqual(lf);
    expect(lessonSections("Intro\r## First\rBody\r## Second\rBody 2")).toEqual(lf);
  });

  it.each([
    ["## What is C#", "What is C#"],
    ["## C#", "C#"],
    ["## Title ##", "Title"],
    ["## Title ###   ", "Title"],
    ["##\tTabbed heading", "Tabbed heading"],
    ["## #", "#"],
    ["## Foo# ##", "Foo#"],
  ])("extracts heading text for %s", (heading, label) => {
    expect(lessonSections(heading)).toEqual([{ index: 0, label }]);
  });

  it("accepts one to six hashes and rejects other marker shapes", () => {
    for (let count = 1; count <= 6; count++) {
      expect(lessonSections(`${"#".repeat(count)} H${count}`)).toEqual([
        { index: 0, label: `H${count}` },
      ]);
    }

    expect(lessonSections("####### nope")).toEqual([]);
    expect(lessonSections("#NoSpace")).toEqual([]);
    expect(lessonSections(" # Leading")).toEqual([]);
  });

  it("keeps duplicate labels as separate indexed sections", () => {
    expect(lessonSections("## Same\nA\n## Same\nB")).toEqual([
      { index: 0, label: "Same" },
      { index: 1, label: "Same" },
    ]);
  });

  it("ignores heading-like lines inside fences", () => {
    expect(
      lessonSections("Intro\n```\n## Inside fence\n# still inside\n```\n## Real heading\nBody"),
    ).toEqual([
      { index: 0, label: "Introduction" },
      { index: 1, label: "Real heading" },
    ]);
    expect(lessonSections("  ~~~\n# hidden\n  ~~~")).toEqual([]);
    expect(lessonSections("```\n# comment\n```")).toEqual([]);
    expect(lessonSections("Intro\n```\n# still open")).toEqual([]);
    expect(lessonSections("```\n# hidden\n```\n## Real\nBody")).toEqual([
      { index: 0, label: "Introduction" },
      { index: 1, label: "Real" },
    ]);
  });

  it("clips long and surrogate labels safely", () => {
    const ascii = "a".repeat(120);
    expect(lessonSections(`## ${ascii}`)).toEqual([{ index: 0, label: ascii }]);

    const long = lessonSections(`## ${"a".repeat(121)}`);
    expect(long).toEqual([{ index: 0, label: `${"a".repeat(119)}…` }]);
    expect(long[0].label.length).toBe(120);

    const surrogate = lessonSections(`## ${"a".repeat(118)}\u{1F600}tail`);
    expect(surrogate).toEqual([{ index: 0, label: `${"a".repeat(118)}…` }]);
    expect(surrogate[0].label.length).toBe(119);
  });
});
