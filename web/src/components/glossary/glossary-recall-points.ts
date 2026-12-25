/**
 * The "Tick what you recalled" points for a glossary term, shared by the glossary practice and the
 * glossary recall on Today's review so both suggest a rating from the same checklist.
 */
export const glossaryRecallLegend = "Tick what you recalled";

export function glossaryRecallPoints(term: { example: string | null }): string[] {
  return term.example
    ? ["I explained what it means in my own words", "I gave an example of it in use"]
    : ["I explained what it means in my own words"];
}
