// Writes one review document per Knowledge Check bank to artifacts/knowledge-check-review/.
// Run from the repo root: node scripts/knowledge-check-review.mjs
import { mkdirSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';

const readJson = (file) => JSON.parse(readFileSync(file, 'utf8'));

export function renderBank(bank, competencyNames) {
  const lines = [
    `# ${bank.profileKey}`,
    '',
    `Review status: ${bank.reviewStatus}. ${bank.questions.length} questions. [x] marks the correct option.`,
    'When every question is right, set `reviewStatus` to `reviewed` in the bank file.',
  ];

  const keys = [...new Set(bank.questions.map((question) => question.competencyKey))];
  for (const key of keys) {
    lines.push('', `## ${competencyNames.get(key) ?? key}`);
    for (const question of bank.questions.filter((item) => item.competencyKey === key)) {
      const { title, publisher, url } = question.source;
      lines.push('', `### ${question.id}`, '', question.text, '');
      question.options.forEach((option, index) => {
        lines.push(`- ${index === question.correctIndex ? '[x]' : '[ ]'} ${option}`);
      });
      lines.push('', question.explanation, '', `Source: [${title}](${url}), ${publisher}`);
    }
  }

  return `${lines.join('\n')}\n`;
}

function competencyNames(root, profileKey) {
  const folder = path.join(root, 'content', 'career-profiles', profileKey);
  const version = (file) => Number(file.slice(1, -'.json'.length));
  const latest = readdirSync(folder)
    .filter((file) => /^v\d+\.json$/.test(file))
    .sort((a, b) => version(b) - version(a))[0];
  return new Map(readJson(path.join(folder, latest)).competencies.map((item) => [item.key, item.displayName]));
}

function main() {
  const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
  const banks = path.join(root, 'content', 'knowledge-checks');
  const output = path.join(root, 'artifacts', 'knowledge-check-review');
  mkdirSync(output, { recursive: true });

  for (const file of readdirSync(banks).filter((name) => name.endsWith('.json'))) {
    const bank = readJson(path.join(banks, file));
    const target = path.join(output, `${bank.profileKey}.md`);
    writeFileSync(target, renderBank(bank, competencyNames(root, bank.profileKey)));
    console.log(path.relative(root, target));
  }
}

if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href) main();
