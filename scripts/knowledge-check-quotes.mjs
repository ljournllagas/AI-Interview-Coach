// Confirms that each quote in docs/reviews/knowledge-check/*.jsonl is on its source page.
// Run from the repo root: node scripts/knowledge-check-quotes.mjs <folder for the saved pages> [profileKey...]
// It saves each page in that folder, which must be outside the repo. It needs pdftotext for PDF files,
// and CHROME (a Chrome or Chromium command) for pages that build their text with JavaScript.
import { execFile } from 'node:child_process';
import { createHash } from 'node:crypto';
import { mkdirSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { promisify } from 'node:util';

const run = promisify(execFile);
const named = { amp: '&', lt: '<', gt: '>', quot: '"', apos: "'", nbsp: ' ', ndash: '-', mdash: '-', hellip: '...',
  lsquo: "'", rsquo: "'", ldquo: '"', rdquo: '"', copy: '(c)', reg: '(r)', trade: '(tm)', times: 'x' };

export function decode(text) {
  return text.replace(/&(#x[0-9a-f]+|#\d+|[a-z]+);/gi, (match, name) => {
    if (name[0] !== '#') return named[name.toLowerCase()] ?? match;
    const code = name[1].toLowerCase() === 'x' ? parseInt(name.slice(2), 16) : Number(name.slice(1));
    return code <= 0x10ffff ? String.fromCodePoint(code) : match;
  });
}

// The visible text of an HTML page. The head, scripts, styles, comments and struck text are not text that a reader sees.
// A noscript text counts, because this script reads the page as a browser without JavaScript does.
// It does not know which elements a style hides.
export function htmlToText(html) {
  return decode(html
    .replace(/<!--[\s\S]*?-->/g, ' ')
    .replace(/<(head|title|script|style|template|svg|del|s)\b[^>]*>[\s\S]*?<\/\1\s*>/gi, ' ')
    .replace(/<(script|style)\b[\s\S]*$/i, ' ')
    // A quote mark opens a value only after "=". A stray one in a tag must not hide the rest of the page.
    .replace(/<[/!?a-z](?:=\s*"[^"]*"|=\s*'[^']*'|=(?!\s*["'])|[^=>])*>/gi, (tag) => (inline.test(tag) ? '' : ' ')));
}

const inline = /^<\/?(a|abbr|b|code|em|i|mark|small|span|strong|sub|sup|u|wbr|var|kbd|q|cite|dfn)\b/i;

// Keeps words only, so that markup, line breaks and quote marks do not hide a match. Case does not count.
// The space at each end makes a match start and end at a whole word.
export const normalize = (text) => ` ${text.normalize('NFKC').toLowerCase().replace(/[^\p{L}\p{N}]+/gu, ' ').trim()} `;

export const hasQuote = (pageText, quote) => normalize(quote).trim().length > 0 && normalize(pageText).includes(normalize(quote));

// The sentence of the page that shares the most words with the quote, to help a reviewer find a changed text.
export function nearest(pageText, quote) {
  const words = (text) => new Set(text.toLowerCase().match(/[\p{L}\p{N}]+/gu));
  const wanted = words(quote);
  const score = (sentence) => wanted.intersection(words(sentence)).size;
  return pageText.replace(/\s+/g, ' ').split(/(?<=[.?!:]) /)
    .reduce((best, sentence) => (score(sentence) > score(best) ? sentence : best), '').slice(0, 400);
}

const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

async function download(url, file) {
  let problem;
  for (let attempt = 1; attempt <= 4; attempt++) {
    try {
      const response = await fetch(url, {
        headers: { 'user-agent': 'knowledge-check-quotes/1.0 (link and quote check)', accept: 'text/html,application/pdf,*/*' },
        signal: AbortSignal.timeout(60_000),
      });
      if (response.ok) {
        const body = Buffer.from(await response.arrayBuffer());
        const pdf = body.subarray(0, 5).toString() === '%PDF-';
        const saved = file + (pdf ? '.pdf' : '.html');
        writeFileSync(saved, body);
        if (!pdf) {
          const text = htmlToText(body.toString('utf8'));
          if (text.trim().length > 200 || attempt === 4) return { text };
          problem = 'the page is empty';
          await sleep(attempt * 20_000);
          continue;
        }
        await run('pdftotext', ['-q', saved, `${file}.txt`]);
        // A hyphen at the end of a line can split a word or belong to it, so the text holds both forms.
        const text = readFileSync(`${file}.txt`, 'utf8');
        return { text: `${text}\n${text.replace(/-\n/g, '')}` };
      }
      problem = `HTTP ${response.status}`;
      // A refusal is the site's answer. Only a busy or failing server gets another try.
      if (response.status !== 429 && response.status < 500) break;
      if (response.status === 429) await sleep(Math.min(Number(response.headers.get('retry-after')) || 60, 120) * 1000);
    } catch (error) {
      problem = error.cause?.code ?? error.name;
    }
    await sleep(attempt * 20_000);
  }
  return { problem };
}

async function render(url, file) {
  const { stdout } = await run(process.env.CHROME,
    ['--headless=new', '--disable-gpu', '--no-sandbox', '--virtual-time-budget=15000', '--dump-dom', url],
    { maxBuffer: 1 << 28, timeout: 90_000 });
  writeFileSync(`${file}.rendered.html`, stdout);
  return htmlToText(stdout);
}

async function main() {
  const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
  const [folder, ...profiles] = process.argv.slice(2);
  if (!folder || !path.relative(root, path.resolve(folder)).startsWith('..')) {
    throw new Error('Name a folder outside the repo for the saved pages.');
  }
  mkdirSync(folder, { recursive: true });

  const ledgers = path.join(root, 'docs', 'reviews', 'knowledge-check');
  const lines = readdirSync(ledgers)
    .filter((name) => name.endsWith('.jsonl') && (profiles.length === 0 || profiles.includes(name.slice(0, -'.jsonl'.length))))
    .flatMap((name) => readFileSync(path.join(ledgers, name), 'utf8').split('\n').filter(Boolean).map((line) => JSON.parse(line)));
  const pages = Map.groupBy(lines, (line) => line.url.split('#')[0]);
  const hosts = [...Map.groupBy(pages.keys(), (url) => new URL(url).host).values()];
  const failures = [];

  // One page at a time for each host, and up to 12 hosts at the same time.
  await Promise.all(Array.from({ length: 12 }, async () => {
    for (let urls = hosts.shift(); urls; urls = hosts.shift()) {
      for (const url of urls) {
        const file = path.join(folder, createHash('sha256').update(url).digest('hex').slice(0, 16));
        const page = await download(url, file);
        let missing = page.problem ? pages.get(url) : pages.get(url).filter((line) => !hasQuote(page.text, line.quote));
        if (!page.problem && missing.length > 0 && process.env.CHROME) {
          const rendered = await render(url, file).catch((error) => { page.problem = `render: ${error.code ?? error.name}`; return ''; });
          missing = missing.filter((line) => !hasQuote(rendered, line.quote));
        }
        for (const line of missing) {
          failures.push({
            id: line.id, url, problem: page.problem ?? 'the quote is not on the page', quote: line.quote,
            nearest: page.text && nearest(page.text, line.quote),
          });
        }
        await sleep(1000);
      }
    }
  }));

  failures.sort((a, b) => a.id.localeCompare(b.id));
  for (const failure of failures) console.log(`FAIL ${JSON.stringify(failure)}`);
  console.log(`${lines.length - failures.length} of ${lines.length} quotes are on their page (${pages.size} pages).`);
  if (failures.length > 0 || lines.length === 0) process.exitCode = 1;
}

if (process.argv[1] && import.meta.url === pathToFileURL(path.resolve(process.argv[1])).href) await main();
