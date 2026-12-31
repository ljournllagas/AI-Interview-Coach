// Checks every citation URL in the prep bank, the curated drills, the ready check's courses and the
// guided projects returns HTTP 200 after redirects.
import { readFile, readdir } from "node:fs/promises";
import path from "node:path";
import { fileURLToPath } from "node:url";
import ts from "typescript";

const here = path.dirname(fileURLToPath(import.meta.url));
const repoRoot = path.resolve(here, "../..");
const prepDir = path.join(repoRoot, "content/interview-prep");

/** Loads a TypeScript file that has no imports. */
async function load(file) {
  const source = await readFile(path.join(repoRoot, file), "utf8");
  const transpiled = ts.transpileModule(source, {
    compilerOptions: { module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022 },
  });
  return import(`data:text/javascript;base64,${Buffer.from(transpiled.outputText).toString("base64")}`);
}

const records = [];
for (const file of (await readdir(prepDir)).filter((name) => name.endsWith(".json")).sort()) {
  const bank = JSON.parse(await readFile(path.join(prepDir, file), "utf8"));
  for (const item of bank.items) {
    records.push({ id: item.id, url: item.source.url, title: item.source.title });
  }
}
const { interviewDrills } = await load("web/src/lib/drills/interview-drills.ts");
for (const drill of Object.values(interviewDrills).flat()) {
  if (!Array.isArray(drill.sources) || drill.sources.length === 0) {
    console.error(`ERROR drill:${drill.id} has no sources`);
    process.exitCode = 1;
    continue;
  }
  for (const source of drill.sources) {
    records.push({ id: `drill:${drill.id}`, url: source.url, title: source.title });
  }
}

const { courses } = await load("web/src/lib/ready-check/questions.ts");
for (const [key, course] of Object.entries(courses)) {
  records.push({ id: `course:${key}`, url: course.url, title: course.name });
}

const projectDir = path.join(repoRoot, "content/projects");
for (const file of (await readdir(projectDir)).filter((name) => name.endsWith(".json")).sort()) {
  const project = JSON.parse(await readFile(path.join(projectDir, file), "utf8"));
  for (const step of project.steps) {
    for (const link of step.links ?? []) {
      records.push({ id: `project:${project.projectKey}:${step.id}`, url: link.url, title: link.title });
    }
  }
}

const uniqueUrls = [...new Set(records.map((record) => record.url))].sort();
console.log(`Checking ${uniqueUrls.length} unique URLs from ${records.length} citations...`);

const headers = {
  "User-Agent":
    "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36",
  Accept: "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8",
};

const failures = [];
let cursor = 0;
async function check(url) {
  try {
    const response = await fetch(url, {
      method: "GET",
      redirect: "follow",
      headers,
      signal: AbortSignal.timeout(30000),
    });
    await response.body?.cancel();
    if (response.status !== 200) return `${url} -> HTTP ${response.status} (${response.url})`;
    if (!/^https?:/i.test(response.url)) return `${url} -> unexpected final URL ${response.url}`;
    return null;
  } catch (error) {
    return `${url} -> ${error.message ?? error}`;
  }
}

async function worker() {
  while (cursor < uniqueUrls.length) {
    const current = uniqueUrls[cursor];
    cursor += 1;
    const result = await check(current);
    if (result) failures.push(result);
  }
}
await Promise.all(Array.from({ length: 8 }, () => worker()));

for (const failure of failures) console.error(`FAIL ${failure}`);
const openAiPublic = uniqueUrls.filter((url) => !/^https?:\/\//i.test(url));
if (openAiPublic.length) console.error(`FAIL non-http URLs: ${openAiPublic.join(", ")}`);
console.log(`Checked ${uniqueUrls.length} unique URLs: ${uniqueUrls.length - failures.length} returned HTTP 200, ${failures.length} failures.`);
if (failures.length || openAiPublic.length) process.exitCode = 1;
