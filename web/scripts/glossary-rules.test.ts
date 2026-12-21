import { describe, expect, it } from "vitest";

import { glossaryAliasesRepeatingTerm } from "./glossary-rules.mjs";

describe("glossaryAliasesRepeatingTerm", () => {
  it("returns aliases equal to the term ignoring case", () => {
    expect(
      glossaryAliasesRepeatingTerm("Retrieval and search", [
        "retrieval and search",
        "search",
        "RETRIEVAL AND SEARCH",
      ]),
    ).toEqual(["retrieval and search", "RETRIEVAL AND SEARCH"]);
    expect(glossaryAliasesRepeatingTerm("Retrieval", ["search"])).toEqual([]);
    expect(glossaryAliasesRepeatingTerm(null, ["search"])).toEqual([]);
  });
});
