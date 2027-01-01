// @vitest-environment jsdom
import { cleanup, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import type { LevelPracticeRow } from "@/lib/progress/level-practice";

import { LevelPracticeList } from "./level-practice-list";

afterEach(cleanup);

function row(name: string, overrides: Partial<LevelPracticeRow> = {}): LevelPracticeRow {
  return {
    competencyKey: name,
    displayName: name,
    status: "not-practiced",
    rated: 0,
    total: 3,
    needsPractice: 0,
    weakOnlyIn: [],
    href: `/drills?drill=${name}`,
    questionId: null,
    drillId: null,
    drillHref: null,
    levelQuestionHref: null,
    ...overrides,
  };
}

const itemOf = (name: string) => screen.getByText(name, { selector: "span" }).closest("li")!;

describe("LevelPracticeList", () => {
  it("links this level's Prep Bank question beside a recommendation from another level", () => {
    render(
      <LevelPracticeList
        level="architect"
        primary
        rows={[row("Cost", { levelQuestionHref: "/drills?question=arch" }), row("Plain")]}
      />,
    );

    expect(
      screen.getByRole("link", { name: "Architect question: Cost" }).getAttribute("href"),
    ).toBe("/drills?question=arch");
    expect(screen.getAllByRole("link", { name: /Architect question/ })).toHaveLength(1);
  });

  it("names the level and says the list is not an assessment", () => {
    for (const [level, heading] of [
      ["junior", "Practice for Junior level"],
      ["mid", "Practice for Mid-level"],
      ["senior", "Practice for Senior level"],
      ["architect", "Practice for Architect level"],
    ] as const) {
      render(<LevelPracticeList level={level} rows={[]} primary />);
      expect(screen.getByRole("heading", { name: heading })).toBeTruthy();
      cleanup();
    }

    render(<LevelPracticeList level="mid" rows={[]} primary />);
    expect(
      screen.getByText(
        "From your ratings and code runs. Not an assessment, and it does not change mastery or scores.",
      ),
    ).toBeTruthy();
  });

  it("shows status and counts, and no link without a target", () => {
    render(
      <LevelPracticeList
        level="mid"
        primary
        rows={[
          row("One", { status: "needs-practice", rated: 2, needsPractice: 1 }),
          row("Two", { status: "needs-practice", rated: 2, needsPractice: 2 }),
          row("Three", { status: "solid", rated: 1, total: 1 }),
          row("None", { total: 0, href: null }),
          row("Away", { status: "needs-practice", total: 1 }),
        ]}
      />,
    );

    expect(itemOf("Away").textContent).toContain(
      "0 of 1 Mid-level item practiced · Rated “Needs practice” at another level",
    );
    expect(itemOf("One").textContent).toContain("Needs practice");
    expect(itemOf("One").textContent).toContain("2 of 3 Mid-level items practiced · 1 needs practice");
    expect(itemOf("Two").textContent).toContain("2 need practice");
    expect(itemOf("Three").textContent).toContain("Solid so far");
    expect(itemOf("Three").textContent).toContain("1 of 1 Mid-level item practiced");
    expect(itemOf("None").textContent).toContain("No key-free practice at this level");
    expect(within(itemOf("None")).queryByRole("link")).toBeNull();
  });

  it("names Coding Lab and the Glossary when only they make a row weak", () => {
    render(
      <LevelPracticeList
        level="mid"
        primary
        rows={[
          row("Code", { status: "needs-practice", weakOnlyIn: ["coding"] }),
          row("Words", { status: "needs-practice", weakOnlyIn: ["glossary"] }),
          row("Both", { status: "needs-practice", weakOnlyIn: ["coding", "glossary"] }),
        ]}
      />,
    );

    expect(itemOf("Code").textContent).toContain("Needs practice in Coding Lab");
    expect(itemOf("Words").textContent).toContain("Needs practice in the Glossary");
    expect(itemOf("Both").textContent).toContain(
      "Needs practice in Coding Lab and in the Glossary",
    );
    expect(itemOf("Code").textContent).not.toContain("at another level");
  });

  it("says which level a row is not practiced at, and what is weak when it has no item there", () => {
    render(
      <LevelPracticeList
        level="architect"
        primary
        rows={[row("New", { total: 1 }), row("Gone", { status: "needs-practice", total: 0 })]}
      />,
    );

    expect(itemOf("New").textContent).toContain("Not practiced at this level");
    expect(itemOf("New").textContent).toContain("0 of 1 Architect-level item practiced");
    expect(itemOf("Gone").textContent).toContain("Needs practice");
    expect(itemOf("Gone").textContent).toContain(
      "No key-free practice at this level · Rated “Needs practice” at another level",
    );
  });

  it("says when a row's link opens a drill written for other levels", () => {
    render(
      <LevelPracticeList
        level="architect"
        primary
        rows={[
          row("Gap", {
            href: "/drills?question=arch",
            drillId: "dotnet-async-threadpool",
            drillHref: "/drills?drill=dotnet-async-threadpool",
          }),
          row("Written", { drillId: "dotnet-month-end-import-isolation" }),
          row("Bank", { href: "/drills?view=prep-bank&profile=dotnet-backend-engineer&question=q" }),
        ]}
      />,
    );

    expect(itemOf("Gap").textContent).toContain(
      "The linked drill has no Architect version. It is written for Mid-level and Senior.",
    );
    // R37: the question comes first and the drill is the second link.
    expect(
      within(itemOf("Gap"))
        .getAllByRole("link")
        .map((link) => [link.textContent, link.getAttribute("href")]),
    ).toEqual([
      ["Practice next: Gap", "/drills?question=arch"],
      ["Open the drill: Gap", "/drills?drill=dotnet-async-threadpool"],
    ]);
    expect(itemOf("Written").textContent).not.toContain("linked drill");
    expect(itemOf("Bank").textContent).not.toContain("linked drill");
  });

  it("gives the first row with a target the only Practice next button", () => {
    render(
      <LevelPracticeList
        level="mid"
        primary
        rows={[row("None", { total: 0, href: null }), row("One"), row("Two")]}
      />,
    );

    const next = screen.getByRole("link", { name: "Practice next: One" });
    expect(next.getAttribute("href")).toBe("/drills?drill=One");
    expect(next.className).toContain("bg-primary ");
    const quiet = screen.getByRole("link", { name: "Practice: Two" });
    expect(quiet.className).not.toContain("bg-primary ");
    expect(quiet.className).not.toContain("border-border-control");
  });

  it("draws Practice next as an outline button when it is not the page primary", () => {
    render(<LevelPracticeList level="mid" primary={false} rows={[row("One")]} />);

    const next = screen.getByRole("link", { name: "Practice next: One" });
    expect(next.className).toContain("border-border-control");
    expect(next.className).not.toContain("bg-primary ");
  });

  it("keeps rows after the fifth behind a disclosure", () => {
    const rows = ["a", "b", "c", "d", "e", "f", "g"].map((name) => row(name));
    render(<LevelPracticeList level="mid" primary rows={rows} />);

    const details = screen.getByText("2 more competencies").closest("details")!;
    expect(details.open).toBe(false);
    expect(within(details).getAllByRole("listitem", { hidden: true })).toHaveLength(2);
    expect(details.contains(screen.getByText("e"))).toBe(false);
    expect(details.contains(screen.getByText("f"))).toBe(true);

    cleanup();
    render(<LevelPracticeList level="mid" primary rows={rows.slice(0, 5)} />);
    expect(screen.queryByText(/more competenc/)).toBeNull();
  });
});
