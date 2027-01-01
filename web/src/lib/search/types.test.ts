import { describe, expect, it } from "vitest";

import { normalizeSearchView, searchTypeLabels, searchTypeOrder } from "./types";

const validItem = {
  id: "item-1",
  type: "prep_question",
  title: "Title",
  snippet: "Snippet",
  profileKey: "ai-engineer",
  profileDisplayName: "AI Engineer",
  competencyKey: "ai.llm-mechanics",
  competencyDisplayName: "How LLMs work",
  level: "junior",
  difficulty: null,
  language: null,
  deepLink: "/drills?question=item-1",
  extra: "dropped",
};

describe("search types", () => {
  it("pins_type_order_and_labels", () => {
    expect(searchTypeOrder).toEqual([
      "prep_question",
      "drill",
      "coding_challenge",
      "competency",
      "glossary_term",
      "study_workspace",
      "study_lesson",
      "study_resource",
      "study_learning_record",
      "study_reference_doc",
      "interview_report",
    ]);
    expect(searchTypeOrder.map((type) => searchTypeLabels[type])).toEqual([
      "Prep Bank questions",
      "Interview Drills",
      "Coding Lab challenges",
      "Competencies",
      "Glossary terms",
      "Study workspaces",
      "Study lessons",
      "Study resources",
      "Learning records",
      "Reference documents",
      "Interview reports",
    ]);
  });

  it("defaults_non_object_or_missing_payloads", () => {
    for (const payload of [undefined, null, "text", 42, [], {}]) {
      expect(normalizeSearchView(payload)).toEqual({
        items: [],
        totalCount: 0,
        limit: 20,
        offset: 0,
        hasMore: false,
        groups: [],
      });
    }
  });

  it("coerces_top_level_fields", () => {
    const view = normalizeSearchView({
      items: [],
      totalCount: -1,
      limit: 0,
      offset: -3,
      hasMore: "true",
      groups: [],
    });
    expect(view.totalCount).toBe(0);
    expect(view.limit).toBe(20);
    expect(view.offset).toBe(0);
    expect(view.hasMore).toBe(false);

    const valid = normalizeSearchView({
      items: [],
      totalCount: 7,
      limit: 50,
      offset: 200,
      hasMore: true,
      groups: [],
    });
    expect(valid.totalCount).toBe(7);
    expect(valid.limit).toBe(50);
    expect(valid.offset).toBe(200);
    expect(valid.hasMore).toBe(true);

    const fractional = normalizeSearchView({
      totalCount: 1.5,
      limit: 2.5,
      offset: 0.5,
      hasMore: 1,
    });
    expect(fractional.totalCount).toBe(0);
    expect(fractional.limit).toBe(20);
    expect(fractional.offset).toBe(0);
    expect(fractional.hasMore).toBe(false);
  });

  it("normalizes_valid_items_and_drops_unknown_fields", () => {
    const view = normalizeSearchView({ items: [validItem] });

    expect(view.items).toEqual([
      {
        id: "item-1",
        type: "prep_question",
        title: "Title",
        snippet: "Snippet",
        profileKey: "ai-engineer",
        profileDisplayName: "AI Engineer",
        competencyKey: "ai.llm-mechanics",
        competencyDisplayName: "How LLMs work",
        level: "junior",
        difficulty: null,
        language: null,
        deepLink: "/drills?question=item-1",
      },
    ]);
    expect(Object.keys(view.items[0])).not.toContain("extra");
  });

  it("drops_items_without_valid_type_or_required_strings", () => {
    const view = normalizeSearchView({
      items: [
        validItem,
        null,
        "text",
        { ...validItem, type: "unknown" },
        { ...validItem, id: "" },
        { ...validItem, id: 5 },
        { ...validItem, title: "" },
        { ...validItem, deepLink: "" },
        { ...validItem, deepLink: null },
      ],
    });

    expect(view.items).toHaveLength(1);
    expect(view.items[0].id).toBe("item-1");
  });

  it("defaults_snippet_and_nullable_metadata_and_enum_values", () => {
    const view = normalizeSearchView({
      items: [
        {
          id: "x",
          type: "coding_challenge",
          title: "Challenge",
          snippet: 42,
          profileKey: "",
          profileDisplayName: null,
          competencyKey: 7,
          competencyDisplayName: "   ",
          level: "principal",
          difficulty: "insane",
          language: "ruby",
          deepLink: "/coding?challenge=x",
        },
        {
          ...validItem,
          level: "senior",
          difficulty: "medium",
          language: "python",
        },
      ],
    });

    expect(view.items[0]).toEqual({
      id: "x",
      type: "coding_challenge",
      title: "Challenge",
      snippet: "",
      profileKey: null,
      profileDisplayName: null,
      competencyKey: null,
      competencyDisplayName: "   ",
      level: null,
      difficulty: null,
      language: null,
      deepLink: "/coding?challenge=x",
    });
    expect(view.items[1].level).toBe("senior");
    expect(view.items[1].difficulty).toBe("medium");
    expect(view.items[1].language).toBe("python");
  });

  it("keeps the architect level", () => {
    const view = normalizeSearchView({ items: [{ ...validItem, level: "architect" }] });
    expect(view.items[0].level).toBe("architect");
  });

  it("normalizes_groups_dropping_invalid_types_and_coercing_counts", () => {
    const view = normalizeSearchView({
      groups: [
        { type: "drill", count: 3 },
        { type: "unknown", count: 5 },
        null,
        { type: "drill", count: -2 },
        { type: "competency", count: 1.5 },
        { type: "study_lesson", count: "2" },
        { type: "interview_report", count: Number.POSITIVE_INFINITY },
      ],
    });

    expect(view.groups).toEqual([
      { type: "drill", count: 3 },
      { type: "drill", count: 0 },
      { type: "competency", count: 0 },
      { type: "study_lesson", count: 0 },
      { type: "interview_report", count: 0 },
    ]);
  });

  it("never_throws_on_partial_malformed_payloads", () => {
    expect(() =>
      normalizeSearchView({
        items: [validItem, { type: "drill" }, null],
        groups: [null, { count: 1 }, { type: "drill" }],
      }),
    ).not.toThrow();
    expect(normalizeSearchView({ items: "no" }).items).toEqual([]);
    expect(normalizeSearchView({ groups: {} }).groups).toEqual([]);
  });
});
