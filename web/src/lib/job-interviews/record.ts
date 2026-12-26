export const maxQuestions = 30;
export const maxQuestionLength = 1000;

/** One question for each line that is not blank; the lines that do not fit stay in `rest`. */
export function addLines(box: string, count: number) {
  const added: string[] = [];
  const rest: string[] = [];
  let overLimit = 0;
  let tooLong = false;

  for (const line of box.split("\n").map((text) => text.trim())) {
    if (!line) continue;
    if (line.length > maxQuestionLength) {
      tooLong = true;
      rest.push(line);
    } else if (count + added.length >= maxQuestions) {
      overLimit += 1;
      rest.push(line);
    } else {
      added.push(line);
    }
  }

  return { added, rest: rest.join("\n"), overLimit, tooLong };
}
