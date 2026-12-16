// @vitest-environment jsdom
import { cleanup, render } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import { ScoreRing } from "./score-ring";

afterEach(cleanup);

describe("ScoreRing", () => {
  it("uses the light/dark surface tokens by default", () => {
    const { container } = render(<ScoreRing value={7.5} label="Overall score" />);
    const shell = container.firstElementChild as HTMLElement;

    expect(shell.querySelector(".bg-surface-raised")).toBeTruthy();
    expect(shell.querySelector(".bg-stage-card-raised")).toBeNull();
    expect(shell.querySelector(".text-text-primary")).toBeTruthy();
  });

  it("swaps to stage tokens on an always-dark stage", () => {
    const { container } = render(
      <ScoreRing value={7.5} label="Report preview overall score" size={58} tone="stage" />,
    );
    const shell = container.firstElementChild as HTMLElement;

    expect(shell.querySelector(".bg-stage-card-raised")).toBeTruthy();
    expect(shell.querySelector(".bg-surface-raised")).toBeNull();
    expect(shell.querySelector(".text-white")).toBeTruthy();
    expect(shell.textContent).toBe("7.5");
  });
});
