// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import type { CareerProfileRubricStudy } from "@/lib/career-profiles/types";

import { RubricBandExplainer } from "./rubric-band-explainer";

const rubric: Pick<CareerProfileRubricStudy, "dimensions"> = {
  dimensions: [
    {
      key: "technical_accuracy",
      displayName: "Technical accuracy",
      weight: 0.35,
      evidenceRequirement: "Show worked reasoning.",
      anchors: [
        { band: "1-2", description: "Basic." },
        { band: "3-4", description: "Developing." },
        { band: "5-6", description: "Solid." },
        { band: "7-8", description: "Strong." },
        { band: "9-10", description: "Exceptional." },
      ],
    },
  ],
};

afterEach(cleanup);

describe("RubricBandExplainer", () => {
  it("renders_current_and_next_band_copy_in_a_closed_labelled_disclosure", () => {
    const { container } = render(
      <RubricBandExplainer
        rubric={rubric}
        dimensionKey="technical_accuracy"
        displayName="Technical accuracy"
        score={5}
      />,
    );

    const details = container.querySelector("details") as HTMLDetailsElement;
    expect(details).not.toBeNull();
    expect(details.open).toBe(false);
    const summary = details.querySelector("summary") as HTMLElement;
    expect(summary.textContent?.trim()).toBe("Rubric band guidance for Technical accuracy");
    expect(summary.querySelector(".lucide-chevron-right")).toBeTruthy();
    expect(
      details.querySelector('section[aria-label="Rubric guidance for Technical accuracy"]'),
    ).not.toBeNull();
    expect(screen.getByText("Band 5-6: Solid.")).not.toBeNull();
    expect(screen.getByText("To reach band 7-8: Strong.")).not.toBeNull();
  });

  it("renders_only_the_current_band_at_the_top_band", () => {
    render(
      <RubricBandExplainer
        rubric={rubric}
        dimensionKey="technical_accuracy"
        displayName="Technical accuracy"
        score={10}
      />,
    );

    expect(screen.getByText("Band 9-10: Exceptional.")).not.toBeNull();
    expect(screen.queryByText(/To reach band/)).toBeNull();
  });

  it("renders_only_the_next_band_below_the_first_band", () => {
    render(
      <RubricBandExplainer
        rubric={rubric}
        dimensionKey="technical_accuracy"
        displayName="Technical accuracy"
        score={0}
      />,
    );

    expect(screen.getByText("To reach band 1-2: Basic.")).not.toBeNull();
    expect(screen.queryByText(/^Band /)).toBeNull();
  });

  it("renders_nothing_when_the_rubric_or_dimension_is_missing", () => {
    const nullRubric = render(
      <RubricBandExplainer
        rubric={null}
        dimensionKey="technical_accuracy"
        displayName="Technical accuracy"
        score={5}
      />,
    );
    expect(nullRubric.container.firstChild).toBeNull();

    nullRubric.unmount();
    const missingDimension = render(
      <RubricBandExplainer
        rubric={rubric}
        dimensionKey="unknown_key"
        displayName="Unknown"
        score={5}
      />,
    );
    expect(missingDimension.container.firstChild).toBeNull();
  });
});
