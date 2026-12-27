// Compiles and runs C# snippets, runs Python snippets, and type-checks and runs TypeScript snippets
// from prep banks and drills. All versions of one example must print the same text.
// Usage: node scripts/verify-snippets.mjs [profile-key ...]
import { execFile } from "node:child_process";
import { mkdtemp, readFile, readdir, rm, writeFile, mkdir } from "node:fs/promises";
import os from "node:os";
import path from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";
import { promisify } from "node:util";
import ts from "typescript";

const execFileAsync = promisify(execFile);
const here = path.dirname(fileURLToPath(import.meta.url));
const repoRoot = path.resolve(here, "../..");
const prepDir = path.join(repoRoot, "content/interview-prep");

async function findCscAndRefs() {
  const dotnetRoot = process.env.DOTNET_ROOT ?? "C:/Program Files/dotnet";
  const sdks = (await readdir(path.join(dotnetRoot, "sdk"))).sort();
  const sdk = sdks.filter((name) => name.startsWith("10.")).at(-1) ?? sdks.at(-1);
  const csc = path.join(dotnetRoot, "sdk", sdk, "Roslyn", "bincore", "csc.dll");
  const packs = (await readdir(path.join(dotnetRoot, "packs/Microsoft.NETCore.App.Ref")))
    .filter((name) => name.startsWith("10."))
    .sort();
  const pack = packs.at(-1) ?? (await readdir(path.join(dotnetRoot, "packs/Microsoft.NETCore.App.Ref"))).sort().at(-1);
  const refDir = path.join(dotnetRoot, "packs/Microsoft.NETCore.App.Ref", pack, "ref");
  const tfms = await readdir(refDir);
  const tfm = tfms.sort().at(-1);
  const refs = (await readdir(path.join(refDir, tfm))).filter((name) => name.endsWith(".dll"));
  return { csc, refs: refs.map((name) => path.join(refDir, tfm, name)), tfm };
}

async function loadDrills() {
  const sourcePath = path.join(repoRoot, "web/src/lib/drills/interview-drills.ts");
  const source = await readFile(sourcePath, "utf8");
  const transpiled = ts.transpileModule(source, {
    compilerOptions: { module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022 },
  });
  const tempDir = await mkdtemp(path.join(os.tmpdir(), "drills-"));
  const jsPath = path.join(tempDir, "interview-drills.mjs");
  await writeFile(jsPath, transpiled.outputText, "utf8");
  const loaded = await import(pathToFileURL(jsPath).href);
  await rm(tempDir, { recursive: true, force: true });
  return Object.values(loaded.interviewDrills).flat();
}

function fences(markdown) {
  const result = { csharp: [], python: [], typescript: [] };
  const pattern = /```([A-Za-z0-9_-]+)\s*\n([\s\S]*?)```/g;
  let match;
  while ((match = pattern.exec(markdown))) {
    const language = match[1].toLowerCase();
    if (Object.hasOwn(result, language)) result[language].push(match[2]);
  }
  return result;
}

async function runWithTimeout(command, args, options, timeoutMs) {
  try {
    const { stdout, stderr } = await execFileAsync(command, args, { ...options, timeout: timeoutMs, maxBuffer: 1024 * 1024 });
    return { ok: true, stdout, stderr };
  } catch (error) {
    return {
      ok: false,
      stdout: error.stdout ?? "",
      stderr: error.stderr ?? "",
      message: error.killed ? "timed out" : error.message,
    };
  }
}

async function verifyCsharp({ csc }, code, index, workRoot, refsResponse) {
  const dir = path.join(workRoot, `cs-${index}`);
  await mkdir(dir, { recursive: true });
  await writeFile(path.join(dir, "Program.cs"), code, "utf8");
  await writeFile(
    path.join(dir, "out.runtimeconfig.json"),
    JSON.stringify({
      runtimeOptions: {
        tfm: "net10.0",
        framework: { name: "Microsoft.NETCore.App", version: "10.0.0" },
      },
    }),
  );
  const compile = await runWithTimeout(
    "dotnet",
    [csc, "-nologo", "-langversion:latest", "-target:exe", "-out:out.dll", `@${refsResponse}`, "Program.cs"],
    { cwd: dir, windowsHide: true },
    30000,
  );
  if (!compile.ok) return { failure: `C# compile failed: ${(compile.stderr || compile.stdout || compile.message).trim().split("\n").slice(0, 4).join(" | ")}`, stdout: "" };
  // Run every snippet under the invariant culture, so Windows, Linux and CI print the same text.
  // A snippet that relies on the machine culture (for example "P0" prints "40%" on en-US and "40 %" invariant)
  // then fails here on every machine instead of only on some.
  const run = await runWithTimeout(
    "dotnet",
    ["out.dll"],
    { cwd: dir, windowsHide: true, env: { ...process.env, DOTNET_SYSTEM_GLOBALIZATION_INVARIANT: "1" } },
    8000,
  );
  if (!run.ok) return { failure: `C# run failed: ${(run.stderr || run.stdout || run.message).trim().split("\n").slice(0, 4).join(" | ")}`, stdout: "" };
  return { failure: null, stdout: run.stdout };
}

async function verifyPython(code, index, workRoot) {
  const dir = path.join(workRoot, `py-${index}`);
  await mkdir(dir, { recursive: true });
  const file = path.join(dir, "main.py");
  await writeFile(file, code, "utf8");
  const run = await runWithTimeout("python", ["-I", file], { cwd: dir, windowsHide: true }, 8000);
  if (!run.ok) return { failure: `Python failed: ${(run.stderr || run.stdout || run.message).trim().split("\n").slice(0, 4).join(" | ")}`, stdout: "" };
  return { failure: null, stdout: run.stdout };
}

async function verifyTypescript(code, index, workRoot) {
  const dir = path.join(workRoot, `ts-${index}`);
  await mkdir(dir, { recursive: true });
  const file = path.join(dir, "main.mts");
  await writeFile(file, code, "utf8");
  const options = {
    strict: true,
    target: ts.ScriptTarget.ES2023,
    module: ts.ModuleKind.NodeNext,
    moduleResolution: ts.ModuleResolutionKind.NodeNext,
    types: ["node"],
    typeRoots: [path.join(repoRoot, "web/node_modules/@types")],
    skipLibCheck: true,
    outDir: dir,
  };
  const program = ts.createProgram([file], options);
  const problems = ts.getPreEmitDiagnostics(program).map((item) => ts.flattenDiagnosticMessageText(item.messageText, " "));
  if (problems.length > 0) return { failure: `TypeScript check failed: ${problems.slice(0, 4).join(" | ")}`, stdout: "" };
  program.emit();
  const run = await runWithTimeout("node", [path.join(dir, "main.mjs")], { cwd: dir, windowsHide: true }, 8000);
  if (!run.ok) return { failure: `TypeScript run failed: ${(run.stderr || run.stdout || run.message).trim().split("\n").slice(0, 4).join(" | ")}`, stdout: "" };
  return { failure: null, stdout: run.stdout };
}

const expectedOutput = {
  "dotnet-backend-engineer:dotnet.memory-gc:senior:1": [
    "Retained by list: True",
    "Retained after clear: False",
  ],
  "platform-sre-engineer:platform.model-gateway-reliability:mid:1": [
    "primary: skipped=True, retry after 130",
  ],
  "dotnet-backend-engineer:dotnet.secure-coding:senior:1": ["Token length: 43"],
  "platform-sre-engineer:platform.kubernetes:junior:1": [
    "requests.memory: 640Mi",
    "limits.memory: 704Mi",
  ],
};

const requested = process.argv.slice(2);
const allFiles = (await readdir(prepDir)).filter((name) => name.endsWith(".json")).sort();
const files = requested.length
  ? allFiles.filter((name) => requested.some((key) => name === key || name === `${key}.json`))
  : allFiles;

const items = [];
for (const file of files) {
  const bank = JSON.parse(await readFile(path.join(prepDir, file), "utf8"));
  for (const item of bank.items) items.push({ id: item.id, modelAnswer: item.modelAnswer });
}
if (!requested.length || requested.includes("drills")) {
  for (const drill of await loadDrills()) {
    items.push({ id: `drill:${drill.id}`, modelAnswer: drill.modelAnswer });
  }
}

const workRoot = await mkdtemp(path.join(os.tmpdir(), "snippet-check-"));
try {
  const cscInfo = await findCscAndRefs();
  const refsResponse = path.join(workRoot, "refs.rsp");
  await writeFile(refsResponse, cscInfo.refs.map((ref) => `-r:"${ref}"`).join("\n"), "utf8");

  const jobs = [];
  let csharpCount = 0;
  let pythonCount = 0;
  let typescriptCount = 0;
  items.forEach((item, itemIndex) => {
    const blocks = fences(item.modelAnswer);
    blocks.csharp.forEach((code, blockIndex) => {
      csharpCount += 1;
      jobs.push({ label: `${item.id} csharp#${blockIndex + 1}`, itemId: item.id, kind: "csharp", code, index: `${itemIndex}-${blockIndex}` });
    });
    blocks.python.forEach((code, blockIndex) => {
      pythonCount += 1;
      jobs.push({ label: `${item.id} python#${blockIndex + 1}`, itemId: item.id, kind: "python", code, index: `${itemIndex}-${blockIndex}` });
    });
    blocks.typescript.forEach((code, blockIndex) => {
      typescriptCount += 1;
      jobs.push({ label: `${item.id} typescript#${blockIndex + 1}`, itemId: item.id, kind: "typescript", code, index: `${itemIndex}-${blockIndex}` });
    });
  });

  const failures = [];
  const outputs = new Map();
  let cursor = 0;
  async function worker() {
    while (cursor < jobs.length) {
      const job = jobs[cursor];
      cursor += 1;
      const result =
        job.kind === "csharp"
          ? await verifyCsharp(cscInfo, job.code, `c${job.index}`, workRoot, refsResponse)
          : job.kind === "typescript"
            ? await verifyTypescript(job.code, `t${job.index}`, workRoot)
            : await verifyPython(job.code, `p${job.index}`, workRoot);
      if (result.failure) {
        failures.push(`${job.label}: ${result.failure}`);
        continue;
      }
      const entry = outputs.get(job.itemId) ?? { csharp: [], python: [], typescript: [] };
      entry[job.kind].push(result.stdout);
      outputs.set(job.itemId, entry);
      for (const expected of expectedOutput[job.itemId] ?? []) {
        if (!result.stdout.includes(expected)) {
          failures.push(`${job.label}: expected output '${expected}' not found in stdout`);
        }
      }
    }
  }
  await Promise.all(Array.from({ length: 4 }, () => worker()));
  const normalize = (value) =>
    value
      .replace(/\r\n/g, "\n")
      .split("\n")
      .map((line) => line.trimEnd())
      .filter((line) => line.trim().length > 0)
      .join("\n")
      .trim();
  const diffs = [];
  for (const [itemId, entry] of outputs) {
    if (entry.csharp.length !== entry.python.length) continue;
    for (let index = 0; index < entry.csharp.length; index += 1) {
      if (normalize(entry.csharp[index]) !== normalize(entry.python[index])) {
        diffs.push({ itemId, csharp: normalize(entry.csharp[index]), python: normalize(entry.python[index]) });
      }
    }
    for (let index = 0; index < entry.typescript.length; index += 1) {
      const typescript = normalize(entry.typescript[index]);
      const csharp = normalize(entry.csharp[index] ?? "");
      if (typescript !== csharp) diffs.push({ itemId, csharp, typescript });
    }
  }
  if (process.env.REPORT_DIFFS === "1") {
    for (const diff of diffs) {
      const other = "typescript" in diff ? "typescript" : "python";
      console.log(`DIFF ${diff.itemId}\n--- csharp\n${diff.csharp}\n--- ${other}\n${diff[other]}`);
    }
  }
  for (const failure of failures) console.error(`ERROR ${failure}`);
  console.log(
    `Verified ${items.length} items: ${csharpCount} C# snippets, ${pythonCount} Python snippets, ${typescriptCount} TypeScript snippets, ${failures.length} failures, ${diffs.length} paired-output differences.`,
  );
  if (failures.length > 0 || diffs.length > 0) process.exitCode = 1;
} finally {
  await rm(workRoot, { recursive: true, force: true });
}
