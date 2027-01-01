import { describe, expect, it, vi } from "vitest";

import { levelPractice } from "./level-practice";
import type { SelfRatedSources } from "./weak-spot";

// A fixed catalogue, so these rules do not move when drills are added or re-levelled.
vi.mock("@/lib/drills/interview-drills", () => ({
  drillsForProfile: () => [
    { id: "a-mid-1", competencyKey: "a" },
    { id: "a-mid-2", competencyKey: "a" },
    { id: "a-junior", competencyKey: "a" },
    { id: "b-mid", competencyKey: "b" },
    { id: "c-mid", competencyKey: "c" },
    { id: "d-junior", competencyKey: "d" },
  ],
}));
vi.mock("@/lib/drills/drill-levels", () => ({
  levelsForDrill: (id: string) => (id.includes("junior") ? ["junior"] : ["mid"]),
}));

const competency = (key: string, coverageWeight = 0.1) => ({
  key,
  displayName: key.toUpperCase(),
  coverageWeight,
});

const question = (id: string, competencyKey: string, level = "mid") => ({
  id,
  competencyKey,
  level,
});

const row = (competencyKey: string, rating: string | null, day: number, extra: object) => ({
  profileKey: "p",
  competencyKey,
  rating,
  updatedAt: `2026-12-${String(day).padStart(2, "0")}T00:00:00Z`,
  ...extra,
});

const drill = (competencyKey: string, rating: string | null, day: number, drillId: string) =>
  row(competencyKey, rating, day, { drillId });

const asked = (competencyKey: string, rating: string | null, day: number, questionId: string) =>
  row(competencyKey, rating, day, { questionId });

function rows(
  competencies: ReturnType<typeof competency>[],
  drillRows: unknown[] = [],
  prepRows: unknown[] = [],
  questions: ReturnType<typeof question>[] = [],
  extra: Partial<SelfRatedSources> = {},
) {
  return levelPractice("p", "mid", competencies, sources(drillRows, prepRows, extra), {
    items: questions,
  })!;
}

function sources(
  drills: unknown,
  prep: unknown,
  extra: Partial<SelfRatedSources> = {},
): SelfRatedSources {
  return { drills, prep, coding: [], glossary: [], glossaryProgress: [], ...extra };
}

describe("levelPractice", () => {
  it("offers the level's Prep Bank question only when the recommended item is from another level", () => {
    const questions = [question("q-mid", "a"), question("q-junior", "a", "junior")];
    const href = "/drills?profile=p&competency=a&question=q-mid#prep-bank";
    const offered = (drillRows: unknown[], prepRows: unknown[] = []) =>
      rows([competency("a")], drillRows, prepRows, questions)[0].levelQuestionHref;

    // A weak drill of another level gives its place to the question (R37).
    expect(offered([drill("a", "needs-practice", 1, "a-junior")])).toBeNull();
    expect(offered([], [asked("a", "needs-practice", 1, "q-junior")])).toBe(href);
    // Recommended items at this level need no second link.
    expect(offered([drill("a", "needs-practice", 1, "a-mid-1")])).toBeNull();
    expect(offered([], [asked("a", "needs-practice", 1, "q-mid")])).toBeNull();
    expect(offered([])).toBeNull();
    // No question at this level, so no link.
    expect(
      rows([competency("a")], [drill("a", "needs-practice", 1, "a-junior")])[0].levelQuestionHref,
    ).toBeNull();
  });

  it("marks a competency Needs practice for a weak item at any level", () => {
    const [a] = rows([competency("a")], [drill("a", "needs-practice", 1, "a-junior")]);

    expect(a).toMatchObject({ status: "needs-practice", needsPractice: 0, rated: 0, total: 2 });
    expect(a.weakOnlyIn).toEqual([]);
  });

  it("names coding and glossary when only they make a competency weak", () => {
    const coding = [row("a", "needs-practice", 1, { challengeKey: "c" })];
    const glossary = [
      {
        id: "t",
        term: "T",
        definition: "d",
        relatedCompetencies: [
          {
            profileKey: "p",
            profileDisplayName: "P",
            competencyKey: "b",
            competencyDisplayName: "B",
            deepLink: "/x",
          },
        ],
      },
    ];
    const glossaryProgress = [
      {
        termId: "t",
        rating: "needs-practice",
        ratedAt: "2026-12-02T00:00:00Z",
        saved: false,
        updatedAt: "2026-12-02T00:00:00Z",
      },
    ];
    const list = rows([competency("a"), competency("b")], [], [], [], {
      coding,
      glossary,
      glossaryProgress,
    });

    expect(list.map((item) => [item.competencyKey, item.status, item.weakOnlyIn])).toEqual([
      ["b", "needs-practice", ["glossary"]],
      ["a", "needs-practice", ["coding"]],
    ]);
    expect(list[0].href).toBe("/glossary?profile=p&competency=b&practice=t");
    expect(list[1].href).toBe("/coding?challenge=c#challenge-c");

    const [withDrill] = rows(
      [competency("a")],
      [drill("a", "needs-practice", 1, "a-junior")],
      [],
      [],
      { coding },
    );
    expect(withDrill.weakOnlyIn).toEqual([]);
  });

  it("counts weak items only among the items at the level", () => {
    const [a] = rows(
      [competency("a")],
      [drill("a", "needs-practice", 1, "a-mid-1"), drill("a", "needs-practice", 1, "a-junior")],
      [asked("a", "needs-practice", 1, "q-junior")],
      [question("q-junior", "a", "junior")],
    );

    expect(a).toMatchObject({ status: "needs-practice", needsPractice: 1, rated: 1, total: 2 });
  });

  it("is Not practiced until an item at the level is rated", () => {
    const [a] = rows(
      [competency("a")],
      [drill("a", "strong", 1, "a-junior"), drill("a", null, 1, "a-mid-1")],
    );

    expect(a).toMatchObject({ status: "not-practiced", rated: 0, total: 2 });
  });

  it("is Solid so far once an item at the level is rated and none is weak", () => {
    const [a] = rows(
      [competency("a")],
      [],
      [asked("a", "got-it", 1, "q-a")],
      [question("q-a", "a"), question("q-junior", "a", "junior")],
    );

    expect(a).toMatchObject({ status: "solid", rated: 1, total: 3, needsPractice: 0 });
  });

  it("ignores ratings from another profile", () => {
    const [a] = rows(
      [competency("a")],
      [{ ...drill("a", "needs-practice", 1, "a-mid-1"), profileKey: "other" }],
    );

    expect(a).toMatchObject({ status: "not-practiced", rated: 0 });
  });

  it("ranks by status, then by each status's own order", () => {
    const list = rows(
      [
        competency("d", 0.9),
        competency("solid-new"),
        competency("light", 0.1),
        competency("solid-old"),
        competency("heavy", 0.3),
        competency("weak-one"),
        competency("light-too", 0.1),
        competency("weak-two"),
      ],
      [
        drill("weak-one", "needs-practice", 9, "x1"),
        drill("weak-two", "needs-practice", 1, "x2"),
        drill("weak-two", "needs-practice", 2, "x3"),
        drill("gone", "needs-practice", 3, "x4"),
      ],
      [
        asked("solid-new", "got-it", 8, "q-new"),
        asked("solid-old", "got-it", 2, "q-old"),
      ],
      [
        question("q-new", "solid-new"),
        question("q-old", "solid-old"),
        question("q-light", "light"),
        question("q-light-too", "light-too"),
        question("q-heavy", "heavy"),
        question("q-d", "d", "junior"),
      ],
    );

    expect(list.map((item) => item.competencyKey)).toEqual([
      "weak-two",
      "weak-one",
      "heavy",
      "light",
      "light-too",
      "solid-old",
      "solid-new",
      "d",
    ]);
  });

  it("orders Solid so far rows by the last rating at any level", () => {
    const list = rows(
      [competency("a"), competency("b")],
      [
        drill("a", "solid", 1, "a-mid-1"),
        drill("a", "solid", 9, "a-junior"),
        drill("b", "solid", 5, "b-mid"),
      ],
    );

    expect(list.map((item) => item.competencyKey)).toEqual(["b", "a"]);
  });

  it("has no target when there is no item at the level and nothing weak", () => {
    const [d] = rows([competency("d")]);

    expect(d).toMatchObject({ total: 0, href: null, questionId: null });
  });

  it("targets the weak item, even from another level", () => {
    const [a] = rows(
      [competency("a")],
      [drill("a", "needs-practice", 1, "a-junior")],
      [asked("a", "needs-practice", 1, "q-junior")],
      [question("q-junior", "a", "junior")],
    );

    expect(a.href).toBe("/drills?profile=p&drill=a-junior");
    expect(a.questionId).toBe("q-junior");
  });

  it("R37 opens the level's question in place of a weak drill from another level", () => {
    const [a] = rows(
      [competency("a")],
      [drill("a", "needs-practice", 1, "a-junior")],
      [asked("a", "got-it", 1, "q-1")],
      [question("q-junior", "a", "junior"), question("q-1", "a"), question("q-2", "a")],
    );

    expect(a).toMatchObject({
      href: "/drills?profile=p&competency=a&question=q-2#prep-bank",
      drillId: "a-junior",
      drillHref: "/drills?profile=p&drill=a-junior",
      levelQuestionHref: null,
    });

    const [onLevel] = rows(
      [competency("a")],
      [drill("a", "needs-practice", 1, "a-mid-1")],
      [],
      [question("q-1", "a")],
    );
    expect(onLevel).toMatchObject({ href: "/drills?profile=p&drill=a-mid-1", drillHref: null });
  });

  it("targets a weak question when no drill is weak", () => {
    const [a] = rows(
      [competency("a")],
      [],
      [asked("a", "needs-practice", 1, "q-2")],
      [question("q-1", "a"), question("q-2", "a")],
    );

    expect(a.href).toBe("/drills?view=prep-bank&profile=p&question=q-2");
    expect(a.questionId).toBe("q-2");
  });

  it("targets the first unrated item at the level, drills before questions", () => {
    const questions = [question("q-junior", "a", "junior"), question("q-1", "a"), question("q-2", "a")];
    const [drillLeft] = rows([competency("a")], [drill("a", "solid", 1, "a-mid-1")], [], questions);
    const [questionLeft] = rows(
      [competency("a")],
      [drill("a", "solid", 1, "a-mid-1"), drill("a", "solid", 1, "a-mid-2")],
      [asked("a", "got-it", 1, "q-1")],
      questions,
    );

    expect(drillLeft.href).toBe("/drills?profile=p&drill=a-mid-2");
    expect(drillLeft.questionId).toBe("q-1");
    expect(questionLeft.href).toBe("/drills?profile=p&competency=a&question=q-2#prep-bank");
    expect(questionLeft.questionId).toBe("q-2");
  });

  it("targets the first item at the level when all are rated", () => {
    const [a] = rows(
      [competency("a")],
      [drill("a", "solid", 1, "a-mid-1"), drill("a", "solid", 1, "a-mid-2")],
      [asked("a", "got-it", 1, "q-1")],
      [question("q-1", "a")],
    );

    expect(a.href).toBe("/drills?profile=p&drill=a-mid-1");
    expect(a.questionId).toBe("q-1");
  });

  it("is null when any input could not be read", () => {
    const list = [competency("a")];
    const bank = { items: [] };

    const ok = sources([], []);

    expect(levelPractice("p", "mid", null, ok, bank)).toBeNull();
    expect(levelPractice("p", "mid", list, sources(null, []), bank)).toBeNull();
    expect(levelPractice("p", "mid", list, sources([], null), bank)).toBeNull();
    expect(levelPractice("p", "mid", list, sources([], [], { coding: null }), bank)).toBeNull();
    expect(levelPractice("p", "mid", list, sources([], [], { glossary: null }), bank)).toBeNull();
    expect(levelPractice("p", "mid", list, ok, null)).toBeNull();
    expect(levelPractice("p", "mid", list, ok, { items: "no" })).toBeNull();
  });
});
