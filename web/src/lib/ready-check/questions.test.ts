// @vitest-environment node
import { execFileSync } from "node:child_process";
import { mkdtempSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { afterAll, beforeAll, describe, expect, it } from "vitest";

import { languages, questions, type Language } from "./questions";

// R4: the code a learner reads is the code that runs. Needs `dotnet`, `python` and `node`.

const inputs = questions[4].options;
const list = (input: string) => input.split(", ").map(Number);

/** Lines added after the shown code, so questions 4 and 5 print a result. */
const printed: Record<Language, [names: string, largest: string]> = {
  csharp: [
    'Console.WriteLine(string.Join(",", names));',
    inputs.map((input) => `Console.WriteLine(Largest(new[] { ${input} }));`).join("\n"),
  ],
  python: [
    'print(",".join(names))',
    inputs.map((input) => `print(largest([${input}]))`).join("\n"),
  ],
  javascript: [
    'console.log(names.join(","));',
    inputs.map((input) => `console.log(largest([${input}]));`).join("\n"),
  ],
};

function program(language: Language) {
  return questions
    .map((question, index) => {
      const added = index === 3 ? printed[language][0] : index === 4 ? printed[language][1] : "";
      const code = `${question.code[language]}\n${added}`;
      return language === "python" ? code : `{\n${code}\n}`;
    })
    .join("\n");
}

const run: Record<Language, [command: string, args: string[], file: string]> = {
  csharp: ["dotnet", ["run", "questions.cs"], "questions.cs"],
  python: ["python", ["-I", "questions.py"], "questions.py"],
  javascript: [process.execPath, ["questions.js"], "questions.js"],
};

describe("ready check questions", () => {
  let directory = "";
  beforeAll(() => {
    directory = mkdtempSync(join(tmpdir(), "ready-check-"));
  });
  afterAll(() => rmSync(directory, { recursive: true, force: true }));

  it("R3: has five questions with four different answers, one of them right", () => {
    expect(questions).toHaveLength(5);
    for (const question of questions) {
      expect(new Set(question.options).size).toBe(4);
      expect(question.options).toContain(question.answer);
    }
    expect(questions[2].why).toBe("The first call gives 30 and the second gives 0.");
  });

  it.each(languages.map((language) => language.key))(
    "R4: the %s code proves each right answer and no other",
    (language) => {
      const [command, args, file] = run[language];
      writeFileSync(join(directory, file), program(language));

      const output = execFileSync(command, args, { cwd: directory, encoding: "utf8" })
        .trim()
        .split(/\r?\n/);
      expect(output).toHaveLength(8);

      for (const [index, question] of questions.slice(0, 3).entries()) {
        for (const option of question.options) {
          expect(output[index] === option, `question ${index + 1}: ${option}`).toBe(
            option === question.answer,
          );
        }
      }

      for (const option of questions[3].options) {
        const named = (option.match(/Ana|Ben|Cy/g) ?? []).join(",");
        expect(output[3] === named, `question 4: ${option}`).toBe(option === questions[3].answer);
      }

      for (const [index, option] of inputs.entries()) {
        const faulty = Number(output[4 + index]) !== Math.max(...list(option));
        expect(faulty, `question 5: ${option}`).toBe(option === questions[4].answer);
      }
    },
    180_000,
  );
});
