// Validates plain-language model answers in content/interview-prep/*.json.
// Usage: node scripts/validate-content.mjs [profile-key ...]
import { readFile, readdir } from "node:fs/promises";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { JSDOM } from "jsdom";
import ts from "typescript";

const here = path.dirname(fileURLToPath(import.meta.url));
const repoRoot = path.resolve(here, "../..");
const prepDir = path.join(repoRoot, "content/interview-prep");

const dom = new JSDOM("<!doctype html><html><body></body></html>", { pretendToBeVisual: true });
globalThis.window = dom.window;
globalThis.document = dom.window.document;
const mermaid = (await import("mermaid")).default;
mermaid.initialize({ startOnLoad: false, securityLevel: "strict" });

const banned = [
  /\be\.g\./i,
  /\bi\.e\./i,
  /\betc\./i,
  /\bleverage\b/i,
  /\butilize\b/i,
  /\brobust\b/i,
  /\bseamless(ly)?\b/i,
  /\bcutting-edge\b/i,
  /\bgame[- ]changer\b/i,
  /\bdelve\b/i,
  /\bdeep[- ]dive\b/i,
  /\bsynerg(y|ies)\b/i,
  /\bworld-class\b/i,
  /\bbest-in-class\b/i,
  /\bunlock\b/i,
  /\bempower\b/i,
  /\belevate\b/i,
  /\bin today's\b/i,
  /\bat the end of the day\b/i,
  /\blow-hanging\b/i,
  /\bmove the needle\b/i,
  /\bcircle back\b/i,
  /\btouch base\b/i,
  /\bbandwidth\b/i,
  /\bparadigm\b/i,
  /\bpick up\b/i,
  /\bhit the ground running\b/i,
  /\bon the same page\b/i,
  /\bwin-win\b/i,
  /\bthink outside the box\b/i,
  /\b24\/7\b/i,
];

const secretPatterns = [
  /-----BEGIN [A-Z ]*PRIVATE KEY-----/,
  /\bsk-(live|test|proj)-[A-Za-z0-9]{8,}/,
  /\bAKIA[0-9A-Z]{16}\b/,
  /\bghp_[A-Za-z0-9]{20,}\b/,
  /\bAIza[0-9A-Za-z_-]{20,}\b/,
  /\b(password|passwd|api[_-]?key|secret|token)\s*[:=]\s*["'][^"']{6,}["']/i,
  /\b[\w.+-]+@[\w-]+\.[a-z]{2,}\b/i,
];

const allowedFenceLanguages = new Set(["csharp", "python", "mermaid"]);


const acronymAllowlist = new Set([
  "SELECT", "FROM", "WHERE", "JOIN", "LEFT", "RIGHT", "INNER", "OUTER", "ON", "GROUP", "BY",
  "ORDER", "HAVING", "LIMIT", "INSERT", "UPDATE", "DELETE", "MERGE", "NULL", "NULLS", "ZORDER",
  "OPTIMIZE", "CLUSTER", "EXPLAIN", "ANALYZE", "VACUUM", "README", "CODEOWNERS", "TS-999",
  "E2025", "PW", "CO2", "EUR", "USD", "BY",
  "ON", "GITHUB", "TOKEN", "CATEGORY",
  "SNOWFLAKE.CORE.SEMANTIC", "SNOWFLAKE.CORE.PRIVACY", "SP", "MITRE", "ATT",
  "NVIDIA", "GET", "PUT", "POST", "PW.1", "ASP.NET", "TD", "LR", "TB", "RL", "BT",
  "OK", "CREATE", "INDEX", "CONCURRENTLY", "FOR", "SYSTEM", "TIME", "BUFFERS",
]);

const mixedCaseAllowlist = new Set([
  "JavaScript", "CloudTrail", "OpenID", "GitHub", "BigQuery", "OpenSSF", "OpenAI", "OpenAPI",
  "vLLM", "CloudWatch", "LiteLLM", "HttpClient", "PeekLock", "GroupKFold", "OpenLineage",
  "BestEffort", "XGBoost", "LangGraph", "LineItem", "ValueError", "OCRBench", "PrivateLink",
  "CloudEvents", "ExpressRoute", "OrderLines", "OrderPlaced", "TestServer", "CodeQL", "HttpOnly",
  "SameSite", "PostgreSQL", "PascalCase", "NoSchedule", "PyRIT", "BaseModel", "AnalysisRuns",
  "OOMKilled", "GitLab", "runAsNonRoot", "hostPID", "PyTorch", "GuardDuty", "Prometheus", "DevOps",
  "OpenTelemetry", "RuntimeDefault", "StopRansomware", "ConfigureAwait", "AsNoTracking",
  "AsSplitQuery", "ThenInclude", "IDisposable", "ForEachAsync", "ILogger", "ResourceQuota",
  "ResourceQuotas", "addNewColumns", "PeekLock", "ToList", "WriteAsync", "HttpContext",
]);

const passivePattern =
  /\b(?:am|is|are|was|were|be|been|being|get|gets|got|can be|could be|may be|might be|must be|should be|would be|will be|to be)\s+(?:\w+ly\s+)?(?:\w+ed|done|made|known|given|taken|seen|kept|held|sent|built|split|converted|stored|used|defined|limited|bound|set|put|read|written|drawn|shown|chosen|driven|found|left|told|paid|run|called|considered|supported|required|needed|exposed|recorded|reused|managed|allowed|shared|removed|prevented|issued|enforced|blocked|applied|retained|exfiltrated|downscaled|tokenized|dominated|entailed|declared|redone|caught|spent|made|written|shown|done)\b/i;

function proseWithoutFences(markdown) {
  return markdown.replace(/```[\s\S]*?```/g, "");
}

function stripInlineForChecks(text) {
  return text.replace(/`[^`\n]*`/g, " Code ");
}

function extractDefined(plain) {
  const defined = new Map();
  const counts = new Map();
  const addDefined = (raw) => {
    if (!raw) return;
    defined.set(raw, true);
    if (raw.endsWith("s")) defined.set(raw.slice(0, -1), true);
    counts.set(raw, (counts.get(raw) ?? 0) + 1);
  };
  for (const match of plain.matchAll(/\(([A-Za-z][A-Za-z0-9/.-]*)s?\)/g)) addDefined(match[1]);
  for (const match of plain.matchAll(/\b([A-Za-z][A-Za-z0-9/.-]*)s?\s*\(([^)]+)\)/g)) {
    if (/^[A-Z][A-Za-z0-9/.-]*$/.test(match[2])) continue;
    addDefined(match[1]);
  }
  for (const match of plain.matchAll(/\b([A-Za-z][A-Za-z0-9/.-]*)s?\s+(?:means|stands for|is short for)\b/g)) addDefined(match[1]);
  for (const match of plain.matchAll(/\b([A-Za-z][A-Za-z0-9/.-]*)s?\s+(?:is|are)\s+(?:a|an|the)\b/g)) addDefined(match[1]);
  return { defined, counts };
}

function extractAcronyms(plain) {
  const used = new Set();
  for (const match of plain.matchAll(/(?<![A-Za-z.])[A-Z][A-Z0-9]{1,}(?:[/.-][A-Z0-9]+)*s?(?![A-Za-z])/g)) {
    const token = match[0].replace(/s$/, "");
    if (!acronymAllowlist.has(token)) used.add(token);
  }
  for (const match of plain.matchAll(/\b[A-Za-z]{2,14}\b/g)) {
    const token = match[0];
    if (token === token.toUpperCase() || token === token.toLowerCase()) continue;
    if (token.endsWith("s") && token.slice(0, -1) === token.slice(0, -1).toUpperCase()) continue;
    const upper = [...token].filter((char) => char >= "A" && char <= "Z").length;
    const lower = [...token].filter((char) => char >= "a" && char <= "z").length;
    if (upper >= 2 && lower >= 1 && !mixedCaseAllowlist.has(token)) used.add(token);
  }
  return used;
}

function checkReadability(label, markdown, errors, options = {}) {
  const { checkAcronyms: acronyms = true } = options;
  const body = proseWithoutFences(markdown);
  const lines = body.split(/\r?\n/);
  for (const rawLine of lines) {
    const line = stripInlineForChecks(rawLine);
    if (line.includes(";")) {
      errors.push(`${label}: semicolon joins two ideas; split the sentence: "${line.trim().slice(0, 120)}"`);
    }
    if (/development and operations \(DevOps\)\s+Research and Assessment/i.test(line)) {
      errors.push(`${label}: DORA is DevOps Research and Assessment; do not nest a DevOps expansion inside it: "${line.trim().slice(0, 120)}"`);
    }
    if (/\b(?:will|shall)\b/.test(line)) {
      errors.push(`${label}: avoid future tense 'will/shall': "${line.trim().slice(0, 120)}"`);
    }
    const passive = passivePattern.exec(line);
    if (passive) {
      errors.push(`${label}: passive voice '${passive[0]}'; use active present tense: "${line.trim().slice(0, 120)}"`);
    }
    if (/\([^()\n]*(\([^()\n]*\)[^()\n]*)*\)/.test(line) && /\([^()\n]*\([^()\n]*\)[^()\n]*\)/.test(line)) {
      errors.push(`${label}: nested parentheses make the definition unreadable: "${line.trim().slice(0, 120)}"`);
    }
    const isBullet = /^\s*(?:[-*+]|\d+\.)\s+/.test(rawLine);
    const cleanedLine = line.replace(/^\s*(?:[-*+]|\d+\.)\s+/, "");
    const skipBulletCheck =
      isBullet && (!cleanedLine.trim().endsWith(".") || /^\*\*?[^\s:]+\*\*?:/.test(cleanedLine));
    if (!skipBulletCheck) {
      for (const sentence of stripInlineCode(cleanedLine).replace(/\*\*|__/g, "").split(/(?<=[.!?])\s+/)) {
        const trimmed = sentence.replace(/^[*_`\s]+/, "");
        if (/^[a-z]/.test(trimmed)) {
          errors.push(`${label}: sentence starts with a lowercase letter: "${trimmed.slice(0, 100)}"`);
        }
      }
    }
  }
  if (acronyms) {
    const plain = stripInlineForChecks(body);
    const { defined, counts } = extractDefined(plain);
    const used = extractAcronyms(plain);
    for (const token of [...used].sort()) {
      const base = token.endsWith("s") ? token.slice(0, -1) : token;
      if (!defined.has(token) && !defined.has(base)) {
        errors.push(`${label}: acronym '${token}' has no definition in this answer`);
      }
    }
    for (const [token, count] of counts) {
      const base = token.endsWith("s") ? token.slice(0, -1) : token;
      if (count > 1 && (used.has(token) || used.has(base))) {
        errors.push(`${label}: duplicate definition of '${token}'`);
      }
    }
  }
}

function checkMermaidAcronyms(label, markdown, errors) {
  const plain = stripInlineForChecks(proseWithoutFences(markdown));
  const { defined } = extractDefined(plain);
  for (const match of markdown.matchAll(/```mermaid\s*\n([\s\S]*?)```/g)) {
    const labels = [...match[1].matchAll(/"([^"]+)"/g)].map((item) => item[1]);
    const sequenceText = match[1].includes("sequenceDiagram")
      ? match[1].split(/\r?\n/).filter((line) => line.includes(":")).map((line) => line.slice(line.indexOf(":") + 1))
      : [];
    const used = extractAcronyms([...labels, ...sequenceText].join("\n"));
    for (const token of [...used].sort()) {
      const base = token.endsWith("s") ? token.slice(0, -1) : token;
      if (!defined.has(token) && !defined.has(base)) {
        errors.push(`${label}: diagram label acronym '${token}' has no definition in this answer`);
      }
    }
  }
}

function checkMermaidSafety(label, fence, errors) {
  if (fence.body.includes(";")) {
    errors.push(`${label}: Mermaid label uses a semicolon; remove it or split labels`);
  }
}

function stripInlineCode(text) {
  return text.replace(/`[^`\n]*`/g, " Code ");
}

function splitSentences(text) {
  const normalized = text
    .replace(/\*\*|__/g, "")
    .replace(/\s+/g, " ")
    .trim();
  if (!normalized) return [];
  return normalized
    .split(/(?<=[.!?])\s+/)
    .map((sentence) => sentence.trim())
    .filter(Boolean);
}

function wordCount(text) {
  return text
    .replace(/`/g, "")
    .split(/\s+/)
    .filter((word) => /[A-Za-z0-9]/.test(word)).length;
}

function extractFences(markdown) {
  const fences = [];
  const lines = markdown.split(/\r?\n/);
  let open = null;
  let buffer = [];
  for (let index = 0; index < lines.length; index += 1) {
    const line = lines[index];
    const match = /^```\s*([A-Za-z0-9_-]*)\s*$/.exec(line.trim());
    if (match) {
      if (open === null) {
        open = { lang: match[1].toLowerCase(), startLine: index + 1 };
        buffer = [];
      } else {
        fences.push({ ...open, body: buffer.join("\n"), endLine: index + 1 });
        open = null;
        buffer = [];
      }
      continue;
    }
    if (open !== null) buffer.push(line);
  }
  return { fences, unclosed: open !== null, openLine: open?.startLine };
}

function proseLines(markdown) {
  const withoutFences = markdown.replace(/```[\s\S]*?```/g, "");
  const result = [];
  for (const rawLine of withoutFences.split(/\r?\n/)) {
    const line = rawLine.trim();
    if (!line) continue;
    if (line.startsWith("#")) continue;
    if (/^[-*_]{3,}$/.test(line)) continue;
    if (line.startsWith("|")) {
      if (/^\|?[\s:-]+\|/.test(line)) continue;
      for (const cell of line.split("|")) {
        const text = cell.trim();
        if (text) result.push(text);
      }
      continue;
    }
    result.push(
      line
        .replace(/^([-*+]|\d+\.)\s+/, "")
        .replace(/^\*\*Summary\.\*\*\s*/, ""),
    );
  }
  return result;
}

function validateText(label, markdown, errors, warnings, options = {}) {
  const { requireBlocks = true, requireSummary = true } = options;
  if (typeof markdown !== "string" || markdown.trim().length === 0) {
    errors.push(`${label}: empty text`);
    return null;
  }
  const { fences, unclosed, openLine } = extractFences(markdown);
  if (unclosed) errors.push(`${label}: unclosed code fence starting line ${openLine}`);

  const withoutFences = markdown.replace(/```[\s\S]*?```/g, "");
  const withoutInline = stripInlineCode(withoutFences);
  if (/<\/?[a-zA-Z][^>]*>/.test(withoutInline)) {
    errors.push(`${label}: raw HTML tag is not allowed`);
  }
  if (/\bon[a-z]+\s*=/i.test(withoutInline)) {
    errors.push(`${label}: event-handler style text is not allowed`);
  }

  const lines = proseLines(markdown);
  let proseSentences = 0;
  for (const line of lines) {
    for (const pattern of banned) {
      if (pattern.test(line)) errors.push(`${label}: banned word or phrase '${line.match(pattern)?.[0]}' in "${line.slice(0, 80)}"`);
    }
    const sentences = splitSentences(stripInlineCode(line));
    for (const sentence of sentences) {
      proseSentences += 1;
      const count = wordCount(sentence);
      if (count > 20) {
        errors.push(`${label}: sentence has ${count} words (max 20): "${sentence.slice(0, 110)}"`);
      }
    }
  }

  const summaryMatch = requireSummary
    ? /^\*\*Summary\.\*\*\s*(.+?)(?:\r?\n\r?\n|$)/s.exec(markdown.trim())
    : null;
  if (requireSummary && !summaryMatch) {
    errors.push(`${label}: must start with '**Summary.**' followed by 1-3 sentences`);
  } else if (summaryMatch) {
    const summaryText = summaryMatch[1].replace(/\r?\n/g, " ").trim();
    if (summaryText.includes("```")) {
      errors.push(`${label}: summary must be prose, not a code block`);
    }
    const summarySentences = splitSentences(stripInlineCode(summaryText));
    if (summarySentences.length < 1 || summarySentences.length > 3) {
      errors.push(`${label}: summary has ${summarySentences.length} sentences (must be 1-3)`);
    }
    for (const sentence of summarySentences) {
      const count = wordCount(sentence);
      if (count > 20) errors.push(`${label}: summary sentence has ${count} words (max 20): "${sentence}"`);
    }
    const detailSentences = proseSentences - summarySentences.length;
    if (detailSentences < 1) errors.push(`${label}: needs detail prose after the summary`);
  }

  for (const fence of fences) {
    if (!fence.lang) errors.push(`${label}: code fence at line ${fence.startLine} has no language`);
    else if (!allowedFenceLanguages.has(fence.lang)) {
      errors.push(`${label}: unsupported fence language '${fence.lang}' at line ${fence.startLine}`);
    }
    if (fence.body.trim().length < 4) errors.push(`${label}: empty ${fence.lang} block at line ${fence.startLine}`);
    if (fence.lang !== "mermaid") {
      for (const pattern of secretPatterns) {
        if (pattern.test(fence.body)) {
          errors.push(`${label}: possible secret or personal data in ${fence.lang} block at line ${fence.startLine}`);
          break;
        }
      }
    }
  }

  const csharp = fences.filter((fence) => fence.lang === "csharp");
  const python = fences.filter((fence) => fence.lang === "python");
  const diagrams = fences.filter((fence) => fence.lang === "mermaid");
  if (csharp.length !== python.length) {
    errors.push(`${label}: C# examples (${csharp.length}) and Python examples (${python.length}) must be paired`);
  }
  if (requireBlocks && csharp.length === 0 && diagrams.length === 0) {
    errors.push(`${label}: add a C#/Python example pair or a Mermaid diagram where it helps`);
  }
  for (const fence of csharp) {
    if (!/\busing\s+System\b|\bConsole\.|class |record |namespace /.test(fence.body)) {
      warnings.push(`${label}: C# block at line ${fence.startLine} may not be a complete runnable console sample`);
    }
  }
  for (const fence of python) {
    if (/^\s*(import|from)\s+(requests|numpy|pandas|torch|openai|boto3|azure|anthropic|google)\b/m.test(fence.body)) {
      errors.push(`${label}: Python example at line ${fence.startLine} must use only the standard library`);
    }
    if (/\b(input|while True)\s*\(/.test(fence.body) && !/break/.test(fence.body)) {
      warnings.push(`${label}: Python example at line ${fence.startLine} may block on input or loop forever`);
    }
  }
  return { fences, csharp, python, diagrams };
}

async function loadDrills() {
  const source = await readFile(path.join(repoRoot, "web/src/lib/drills/interview-drills.ts"), "utf8");
  const transpiled = ts.transpileModule(source, {
    compilerOptions: { module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022 },
  });
  const loaded = await import(`data:text/javascript;base64,${Buffer.from(transpiled.outputText).toString("base64")}`);
  return Object.values(loaded.interviewDrills).flat();
}

function validatePlainProse(label, text, errors) {
  if (typeof text !== "string" || text.trim().length === 0) {
    errors.push(`${label}: empty text`);
    return;
  }
  if (/```/.test(text)) errors.push(`${label}: must be plain text, not a code fence`);
  if (/<\/?(script|iframe|img|svg|object|embed|style|link|form|input|a|div|span|p|br|table)\b/i.test(stripInlineCode(text))) {
    errors.push(`${label}: raw HTML is not allowed`);
  }
  for (const pattern of banned) {
    if (pattern.test(text)) errors.push(`${label}: banned word or phrase '${text.match(pattern)?.[0]}'`);
  }
  for (const sentence of splitSentences(stripInlineCode(text))) {
    const count = wordCount(sentence);
    if (count > 20) errors.push(`${label}: sentence has ${count} words (max 20): "${sentence.slice(0, 110)}"`);
  }
  checkReadability(label, text, errors);
}

const requested = process.argv.slice(2);
const allFiles = (await readdir(prepDir)).filter((name) => name.endsWith(".json")).sort();
const validateDrills = requested.length === 0 || requested.includes("drills");
const files = requested.length
  ? allFiles.filter((name) => requested.some((key) => name === key || name === `${key}.json`))
  : allFiles;

let errorCount = 0;
let warningCount = 0;
let itemCount = 0;
let codeItems = 0;
let diagramItems = 0;
let drillCount = 0;

for (const file of files) {
  const bank = JSON.parse(await readFile(path.join(prepDir, file), "utf8"));
  const errors = [];
  const warnings = [];
  for (const item of bank.items) {
    itemCount += 1;
    const answerCheck = validateText(`${item.id} modelAnswer`, item.modelAnswer, errors, warnings);
    if (answerCheck) {
      if (answerCheck.csharp.length > 0) codeItems += 1;
      if (answerCheck.diagrams.length > 0) diagramItems += 1;
      for (const diagram of answerCheck.diagrams) {
        try {
          await mermaid.parse(diagram.body);
        } catch (error) {
          errors.push(`${item.id}: invalid Mermaid diagram at line ${diagram.startLine}: ${String(error.message ?? error).split("\n")[0]}`);
        }
        checkMermaidSafety(item.id, diagram, errors);
        if (/\b(click|style|classDef|linkStyle)\b/.test(diagram.body)) {
          warnings.push(`${item.id}: avoid Mermaid click/style directives for safe rendering`);
        }
      }
    }
    validateText(`${item.id} rubricSignal`, item.rubricSignal, errors, warnings, {
      requireBlocks: false,
      requireSummary: false,
    });
    checkReadability(`${item.id} modelAnswer`, item.modelAnswer, errors);
    checkMermaidAcronyms(item.id, item.modelAnswer, errors);
    checkReadability(`${item.id} rubricSignal`, item.rubricSignal, errors, { checkAcronyms: true });
    for (const pattern of [/```/, /<\/?[a-zA-Z]/]) {
      if (pattern.test(item.rubricSignal)) {
        errors.push(`${item.id}: rubricSignal must be plain prose`);
      }
    }
  }
  for (const message of errors) console.error(`ERROR ${message}`);
  for (const message of warnings) console.warn(`WARN ${message}`);
  errorCount += errors.length;
  warningCount += warnings.length;
  console.log(`${file}: ${bank.items.length} items, ${errors.length} errors, ${warnings.length} warnings`);
}

if (validateDrills) {
  const drills = await loadDrills();
  const errors = [];
  const warnings = [];
  for (const drill of drills) {
    drillCount += 1;
    const label = `drill:${drill.id}`;
    const answerCheck = validateText(`${label} modelAnswer`, drill.modelAnswer, errors, warnings);
    if (answerCheck) {
      if (answerCheck.csharp.length > 0) codeItems += 1;
      if (answerCheck.diagrams.length > 0) diagramItems += 1;
      for (const diagram of answerCheck.diagrams) {
        try {
          await mermaid.parse(diagram.body);
        } catch (error) {
          errors.push(`${label}: invalid Mermaid diagram at line ${diagram.startLine}: ${String(error.message ?? error).split("\n")[0]}`);
        }
        checkMermaidSafety(label, diagram, errors);
        if (/\b(click|style|classDef|linkStyle)\b/.test(diagram.body)) {
          warnings.push(`${label}: avoid Mermaid click/style directives for safe rendering`);
        }
      }
    }
    checkReadability(`${label} modelAnswer`, drill.modelAnswer, errors);
    checkMermaidAcronyms(label, drill.modelAnswer, errors);
    validatePlainProse(`${label} prompt`, drill.prompt, errors);
    if (drill.followUp) validatePlainProse(`${label} followUp`, drill.followUp, errors);
    if (!Array.isArray(drill.keyPoints) || drill.keyPoints.length < 3 || drill.keyPoints.length > 5) {
      errors.push(`${label}: keyPoints must have 3 to 5 items`);
    }
    for (const [index, point] of (drill.keyPoints ?? []).entries()) {
      validatePlainProse(`${label} keyPoints[${index}]`, point, errors);
    }
    if (!Array.isArray(drill.sources) || drill.sources.length === 0) {
      errors.push(`${label}: sources must have at least one entry`);
    }
    for (const source of drill.sources ?? []) {
      if (!/^https?:\/\//.test(source.url ?? "")) errors.push(`${label}: source URL must be http or https`);
      if ((source.url ?? "").includes("example.com")) errors.push(`${label}: source URL must not use example.com`);
      if (!source.title?.trim() || !source.publisher?.trim()) errors.push(`${label}: source needs title and publisher`);
    }
  }
  for (const message of errors) console.error(`ERROR ${message}`);
  for (const message of warnings) console.warn(`WARN ${message}`);
  errorCount += errors.length;
  warningCount += warnings.length;
  console.log(`drills: ${drills.length} drills, ${errors.length} errors, ${warnings.length} warnings`);
}

console.log(`Total: ${files.length} files, ${itemCount} items, ${drillCount} drills, ${codeItems} with code pairs, ${diagramItems} with diagrams, ${errorCount} errors, ${warningCount} warnings`);
if (errorCount > 0) process.exit(1);
