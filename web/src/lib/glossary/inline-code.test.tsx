// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import {
  inlineCodeClassName,
  inlineCodeHeadingClassName,
  renderInlineCode,
  stripInlineCodeDelimiters,
} from "./inline-code";

afterEach(cleanup);

describe("glossary inline code helpers", () => {
  it("renders single-backtick spans as inline code without raw backticks", () => {
    render(
      <p data-testid="question">
        {renderInlineCode("How does `List<T>` behave under `IEnumerable`?")}
      </p>,
    );

    const question = screen.getByTestId("question");
    expect(question.textContent).toBe("How does List<T> behave under IEnumerable?");
    expect(question.textContent).not.toContain("`");
    const code = [...question.querySelectorAll("code")];
    expect(code.map((node) => node.textContent)).toEqual(["List<T>", "IEnumerable"]);
    for (const node of code) {
      expect(node.className).toBe(inlineCodeClassName);
      expect(node.className).toContain("font-mono");
      expect(node.className).toContain("text-xs");
    }
  });

  it("accepts the heading code scale without changing the default body style", () => {
    render(
      <h3 data-testid="heading">
        {renderInlineCode("How does `List<T>` behave?", inlineCodeHeadingClassName)}
      </h3>,
    );

    const code = screen.getByTestId("heading").querySelector("code");
    expect(code?.className).toContain("text-[0.9em]");
    expect(code?.className).not.toBe(inlineCodeClassName);
  });

  it("strips backtick delimiters and preserves other text for plain-text-only labels", () => {
    expect(stripInlineCodeDelimiters("Use `List<T>` and <b>raw</b>.")).toBe(
      "Use List<T> and <b>raw</b>.",
    );
    expect(stripInlineCodeDelimiters("Unpaired ` tick")).toBe("Unpaired  tick");
  });
});
