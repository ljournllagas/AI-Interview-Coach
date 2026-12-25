import { describe, expect, it, vi } from "vitest";

import type { PrepBank, PrepBankItem } from "@/lib/prep-bank/types";

import {
  assignPlanPrepBankQuestions,
  loadPlanPrepBankData,
  parsePrepBankProgressRows,
  plansWithoutDrill,
  selectPlanPrepBankData,
  type PlanPrepBankData,
  type PlanPrepBankQuestion,
} from "./plan-prep-bank";
import type { ReviewItemView } from "./types";

const today = "2026-12-21";
// 16:30 UTC on Dec 20 is Dec 21 in Manila.
const ratedToday = "2026-12-20T16:30:00Z";
const ratedEarlier = "2026-12-18T02:00:00Z";

function question(id: string, competencyKey = "c1", level = "senior"): PrepBankItem {
  return {
    id,
    competencyKey,
    competencyDisplayName: competencyKey,
    level,
    question: `Question ${id}?`,
    modelAnswer: `Model ${id}`,
    rubricSignal: "Accuracy: names the trade-off.",
    source: { title: "Docs", publisher: "Microsoft Learn", url: "https://learn.microsoft.com/x" },
  };
}

function planQuestion(id: string, competencyKey = "c1", level = "senior"): PlanPrepBankQuestion {
  return { ...question(id, competencyKey, level), profileKey: "p" };
}

function plan(itemKey: string, competencyKey = "c1"): ReviewItemView {
  return {
    source: "learning_plan",
    itemKey,
    profileKey: "p",
    profileDisplayName: "P",
    competencyKey,
    competencyDisplayName: competencyKey,
    title: competencyKey,
    description: "Review due.",
    dueAt: "2026-12-20T04:00:00Z",
    drillId: null,
    studyWorkspaceId: null,
    studyLessonId: null,
    quizQuestionId: null,
  };
}

function prepItem(questionId: string): ReviewItemView {
  return { ...plan("x"), source: "prep_bank", itemKey: questionId, title: `Question ${questionId}?` };
}

function data(questions: PlanPrepBankQuestion[], progress: PlanPrepBankData["progress"] = {}): PlanPrepBankData {
  return { questions, progress };
}

describe("plansWithoutDrill", () => {
  it("keeps only plan items whose drill pick is null or missing", () => {
    const items = [plan("a", "c1"), plan("b", "c2"), prepItem("q")];
    expect(
      plansWithoutDrill(items, { "learning_plan:a": "d1", "learning_plan:b": null }).map((item) => item.itemKey),
    ).toEqual(["b"]);
  });
});

describe("assignPlanPrepBankQuestions", () => {
  it("leaves a plan item with an eligible drill on its drill", () => {
    const assigned = assignPlanPrepBankQuestions(
      [plan("a")],
      { "learning_plan:a": "d1" },
      data([planQuestion("q1")]),
      today,
      "senior",
    );
    expect(assigned["learning_plan:a"]).toBeUndefined();
  });

  it("falls back to a question of the same competency at the learner's level", () => {
    const assigned = assignPlanPrepBankQuestions(
      [plan("a")],
      { "learning_plan:a": null },
      data([planQuestion("q-mid", "c1", "mid"), planQuestion("q-other", "c2"), planQuestion("q1")]),
      today,
      "senior",
    );
    expect(assigned["learning_plan:a"]?.id).toBe("q1");
  });

  it("maps to null when no question fits, so Study leads", () => {
    const assigned = assignPlanPrepBankQuestions(
      [plan("a")],
      { "learning_plan:a": null },
      data([planQuestion("q-mid", "c1", "mid")]),
      today,
      "senior",
    );
    expect(assigned["learning_plan:a"]).toBeNull();
    expect(assignPlanPrepBankQuestions([plan("a")], {}, null, today, "senior")).toEqual({});
  });

  it("never picks a question rated today, so a plan recall can't overwrite that rating", () => {
    const assigned = assignPlanPrepBankQuestions(
      [plan("a")],
      {},
      data([planQuestion("q1")], {
        p: { q1: { rating: "got-it", answerDraft: null, saved: false, updatedAt: ratedToday } },
      }),
      today,
      "senior",
    );
    expect(assigned["learning_plan:a"]).toBeNull();
  });

  it("still picks an unrated question whose draft was saved today", () => {
    const assigned = assignPlanPrepBankQuestions(
      [plan("a")],
      {},
      data([planQuestion("q1")], {
        p: { q1: { rating: null, answerDraft: "draft", saved: false, updatedAt: ratedToday } },
      }),
      today,
      "senior",
    );
    expect(assigned["learning_plan:a"]?.id).toBe("q1");
  });

  it("never picks a question already shown in the session or picked for an earlier plan item", () => {
    const items = [prepItem("q1"), plan("a"), plan("b")];
    const assigned = assignPlanPrepBankQuestions(
      items,
      {},
      data([planQuestion("q1"), planQuestion("q2")]),
      today,
      "senior",
    );
    expect(assigned["learning_plan:a"]?.id).toBe("q2");
    expect(assigned["learning_plan:b"]).toBeNull();
  });

  it("prefers unrated, then Needs practice, then Got it", () => {
    const questions = [planQuestion("got"), planQuestion("needs"), planQuestion("new")];
    const progress = {
      p: {
        got: { rating: "got-it" as const, answerDraft: null, saved: false, updatedAt: ratedEarlier },
        needs: { rating: "needs-practice" as const, answerDraft: null, saved: false, updatedAt: ratedEarlier },
      },
    };
    const pick = (qs: PlanPrepBankQuestion[]) =>
      assignPlanPrepBankQuestions([plan("a")], {}, data(qs, progress), today, "senior")["learning_plan:a"]?.id;
    expect(pick(questions)).toBe("new");
    expect(pick(questions.slice(0, 2))).toBe("needs");
    expect(pick(questions.slice(0, 1))).toBe("got");
  });
});

describe("selectPlanPrepBankData", () => {
  it("keeps the plan competencies at the learner's level and their progress only", () => {
    const bank: PrepBank = {
      profileKey: "p",
      profileVersion: 1,
      items: [question("q1"), question("q-mid", "c1", "mid"), question("q-c2", "c2"), { id: "bad" } as PrepBankItem],
    };
    const selected = selectPlanPrepBankData(
      [plan("a")],
      [bank, null],
      {
        p: {
          q1: { rating: "got-it", answerDraft: null, saved: true, updatedAt: ratedEarlier },
          "q-c2": { rating: null, answerDraft: "x", saved: false, updatedAt: ratedEarlier },
        },
      },
      "senior",
    );
    expect(selected.questions.map((row) => row.id)).toEqual(["q1"]);
    expect(selected.questions[0].profileKey).toBe("p");
    expect(Object.keys(selected.progress.p)).toEqual(["q1"]);
  });
});

describe("parsePrepBankProgressRows", () => {
  it("reads valid rows and skips malformed ones", () => {
    expect(
      parsePrepBankProgressRows([
        { profileKey: "p", questionId: "q1", rating: "got-it", answerDraft: null, saved: false, updatedAt: ratedEarlier },
        { profileKey: "p", questionId: "q2", rating: "great", answerDraft: null, saved: false, updatedAt: ratedEarlier },
        { profileKey: "p", questionId: "q3", rating: null, answerDraft: 3, saved: false, updatedAt: ratedEarlier },
        null,
      ]),
    ).toEqual({ p: { q1: { rating: "got-it", answerDraft: null, saved: false, updatedAt: ratedEarlier } } });
    expect(parsePrepBankProgressRows({})).toEqual({});
  });
});

describe("loadPlanPrepBankData", () => {
  it("fetches nothing when every plan item has a drill", async () => {
    const fetchJson = vi.fn();
    expect(await loadPlanPrepBankData([], "senior", fetchJson)).toBeNull();
    expect(fetchJson).not.toHaveBeenCalled();
  });

  it("fetches each plan profile's Prep Bank once with the progress, and trims the result", async () => {
    const fetchJson = vi.fn(async (path: string) => {
      if (path === "/api/v1/interview-prep/p") {
        return { profileKey: "p", profileVersion: 1, items: [question("q1"), question("q2", "c9")] };
      }
      if (path === "/api/v1/prep-bank-progress") return [];
      throw new Error(path);
    });
    const loaded = await loadPlanPrepBankData([plan("a"), plan("b")], "senior", fetchJson);
    expect(fetchJson).toHaveBeenCalledTimes(2);
    expect(loaded?.questions.map((row) => row.id)).toEqual(["q1"]);
  });

  it("returns null when a fetch fails, so the plan item leads with Study", async () => {
    const fetchJson = vi.fn(async () => {
      throw new Error("offline");
    });
    expect(await loadPlanPrepBankData([plan("a")], "senior", fetchJson)).toBeNull();
  });
});
