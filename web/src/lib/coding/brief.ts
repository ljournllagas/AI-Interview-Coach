export type BriefGroup = { heading: string; sentences: string[] };

const errorStarts = [
  "Raise",
  "Also raise",
  "Throw",
  "Empty",
  "Null",
  "None",
  "Missing",
  "Duplicate",
];

/** Groups the sentences of a challenge description. Each sentence stays unchanged and in order. */
export function briefGroups(description: string): BriefGroup[] {
  // A lowercase letter starts a sentence too, when the sentence starts with a parameter name.
  const [task = "", ...rest] = description.split(/(?<=\.) (?=[A-Za-z])/);
  const isError = (sentence: string) =>
    errorStarts.some((start) => sentence.startsWith(start)) || sentence.includes("must throw");
  return [
    { heading: "Task", sentences: [task] },
    { heading: "Rules", sentences: rest.filter((sentence) => !isError(sentence)) },
    { heading: "Errors and edge cases", sentences: rest.filter(isError) },
  ].filter((group) => group.sentences.length > 0);
}

const codePattern = new RegExp(
  [
    String.raw`(?<=^Implement )[\w.]+\([^)]*\)`, // entry-point call
    String.raw`\b[a-z][a-z0-9]*(?:_[a-z0-9]+)+\b`, // snake_case
    String.raw`\b(?!sRGB\b)[a-z][a-z0-9]*[A-Z]\w*(?:\.[a-z]\w*)*`, // camelCase, with its members; sRGB is a color space
    String.raw`\b[A-Z]\w*(?:Error|Exception)\b`,
    String.raw`\[\]`,
    String.raw`\b(?:None|null)\b`,
  ].join("|"),
  "g",
);

/** Puts backticks around the code names of a sentence, for `renderInlineCode`. */
export function markCode(sentence: string): string {
  return sentence.replace(codePattern, "`$&`");
}
