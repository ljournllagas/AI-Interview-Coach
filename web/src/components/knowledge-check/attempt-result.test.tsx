// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import { setArrival } from "@/lib/arrival";
import { BANNED_WORDS } from "@/lib/certificates/texts";
import type { KnowledgeCheckAttemptView } from "@/lib/knowledge-check/types";

import { AttemptResult } from "./attempt-result";

const attempt = (passed: boolean): KnowledgeCheckAttemptView => ({
  id: "a1",
  careerProfileKey: "data-engineer",
  profileName: "Data Engineer",
  offered: true,
  submittedAt: "2026-12-30T00:00:00Z",
  questions: [],
  answers: {},
  result: {
    correctCount: passed ? 28 : 23,
    questionCount: 30,
    passed,
    competencies: [
      { key: "data.sql", name: "SQL", correct: 3, total: 4, inLatestProfile: true },
      { key: "data.old", name: "Old topic", correct: 1, total: 2, inLatestProfile: false },
      { key: "data.clean", name: "Modelling", correct: 4, total: 4, inLatestProfile: true },
    ],
    wrong: [
      {
        questionId: "q-1",
        competencyKey: "data.sql",
        competencyName: "SQL",
        text: "Which join keeps all left rows?",
        options: ["Inner", "Left outer", "Cross", "Self"],
        chosen: 0,
        correct: 1,
        explanation: "A left outer join keeps them.",
        source: { title: "Joins", publisher: "PostgreSQL", url: "https://example.test/joins" },
      },
    ],
  },
});

const show = (passed = false) => render(<AttemptResult attempt={attempt(passed)} />);

afterEach(cleanup);

describe("AttemptResult", () => {
  it("shows backtick spans of a wrong question as code", () => {
    const coded = attempt(false);
    coded.result!.wrong[0] = {
      ...coded.result!.wrong[0]!,
      text: "What does `FromSql` do?",
      options: ["`Inner`", "`Left`", "Cross", "Self"],
      explanation: "It uses `parameters`.",
    };
    const { container } = render(<AttemptResult attempt={coded} />);

    expect([...container.querySelectorAll("code")].map((code) => code.textContent)).toEqual([
      "FromSql",
      "Inner",
      "Left",
      "parameters",
    ]);
    expect(container.textContent).not.toContain("`");
  });

  it("states a result that does not pass", () => {
    show();

    expect(screen.getByRole("heading", { name: "Your result" })).toBeTruthy();
    expect(screen.getByText("You got 23 of 30. You need 24 to pass.")).toBeTruthy();
  });

  it("states a pass", () => {
    show(true);

    expect(screen.getByText("You got 28 of 30. You passed.")).toBeTruthy();
  });

  it("links only a competency with a wrong answer that the latest profile has", () => {
    const { container } = show();

    expect(screen.getByRole("heading", { name: "By competency" })).toBeTruthy();
    for (const row of ["SQL: 3 of 4", "Old topic: 1 of 2", "Modelling: 4 of 4"]) {
      expect(container.textContent).toContain(row);
    }
    expect(screen.getByRole("link", { name: "SQL" }).getAttribute("href")).toBe(
      "/career-profiles/data-engineer/competencies/data.sql",
    );
    expect(screen.queryByRole("link", { name: "Old topic" })).toBeNull();
    expect(screen.queryByRole("link", { name: "Modelling" })).toBeNull();
  });

  it("shows each wrong answer with the correct one and its source", () => {
    const { container } = show();

    expect(screen.getByRole("heading", { name: "Questions you got wrong" })).toBeTruthy();
    for (const part of [
      "Which join keeps all left rows?",
      "Your answer: Inner",
      "Correct answer: Left outer",
      "A left outer join keeps them.",
    ]) {
      expect(container.textContent).toContain(part);
    }
    expect(screen.getByRole("link", { name: "Joins, PostgreSQL" }).getAttribute("href")).toBe(
      "https://example.test/joins",
    );
  });

  it("takes the focus only when the app opened it after a submit", () => {
    show();
    expect(document.activeElement).toBe(document.body);
    cleanup();

    setArrival("/certificates/attempts/a1");
    show();

    expect(document.activeElement).toBe(screen.getByRole("heading", { name: "Your result" }));
  });

  it("uses no banned word", () => {
    const { container } = show();
    const shown = (container.textContent ?? "").toLowerCase();

    for (const word of BANNED_WORDS) expect(shown).not.toContain(word);
  });
});
