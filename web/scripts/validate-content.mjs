// Validates plain-language model answers in content/interview-prep/*.json.
// Usage: node scripts/validate-content.mjs [profile-key ...]
import { readFile, readdir } from "node:fs/promises";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { JSDOM } from "jsdom";
import ts from "typescript";

import { glossaryAliasesRepeatingTerm } from "./glossary-rules.mjs";

const here = path.dirname(fileURLToPath(import.meta.url));
const repoRoot = path.resolve(here, "../..");
const prepDir = path.join(repoRoot, "content/interview-prep");
const designDir = path.join(repoRoot, "content/design-problems");
const projectDir = path.join(repoRoot, "content/projects");
const glossaryPath = path.join(repoRoot, "content/glossary/glossary.json");
const glossaryDelimiters = ["*", "_", "~", "`", "[", "]", "(", ")", "<", ">", "|", "#", "\\"];
const glossaryPlaceholderPatterns = ["{{", "}}", "${", "<%", "%>", "example.com"];
const glossaryPlaceholderToken = /\b(?:TBD|TODO|FIXME|TBA|placeholder|lorem|ipsum)\b/i;
const glossaryAllowedPattern = /^[\p{L}\p{N} .,:\-/+&'"?!%@$=]+$/u;
const glossarySlugPattern = /^[a-z0-9]+(?:-[a-z0-9]+)*$/;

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

const allowedFenceLanguages = new Set(["csharp", "python", "typescript", "mermaid"]);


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
  const typescript = fences.filter((fence) => fence.lang === "typescript");
  const diagrams = fences.filter((fence) => fence.lang === "mermaid");
  if (csharp.length !== python.length) {
    errors.push(`${label}: C# examples (${csharp.length}) and Python examples (${python.length}) must be paired`);
  }
  if (typescript.length > 0 && typescript.length !== csharp.length) {
    errors.push(`${label}: each TypeScript example (${typescript.length}) must come with a C#/Python pair (${csharp.length})`);
  }
  for (const fence of typescript) {
    if (/^\s*import\s.*from\s+["'](?!node:)/m.test(fence.body)) {
      errors.push(`${label}: TypeScript example at line ${fence.startLine} must use only Node built-in modules`);
    }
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

function validateGlossaryText(label, text, errors) {
  if (typeof text !== "string" || text.trim().length === 0) {
    errors.push(`${label}: empty text`);
    return;
  }
  if (text !== text.trim()) errors.push(`${label}: text is not trimmed`);
  if (/[\r\n]/.test(text)) errors.push(`${label}: text must be a single line`);
  if (/[\p{Cc}\p{Cf}]/u.test(text)) errors.push(`${label}: text contains a control or format character`);
  if (glossaryDelimiters.some((delimiter) => text.includes(delimiter))) {
    errors.push(`${label}: text contains a rejected delimiter character`);
  }
  if (glossaryPlaceholderToken.test(text)) errors.push(`${label}: text contains a placeholder token`);
  for (const pattern of glossaryPlaceholderPatterns) {
    if (text.toLowerCase().includes(pattern)) {
      errors.push(`${label}: text contains a rejected placeholder pattern`);
      break;
    }
  }
  for (const pattern of secretPatterns) {
    if (pattern.test(text)) {
      errors.push(`${label}: text looks like a secret or personal data`);
      break;
    }
  }
  if (!glossaryAllowedPattern.test(text)) errors.push(`${label}: text contains an unsupported character`);
  if (text.length < 2 || text.length > 80) errors.push(`${label}: text length must be between 2 and 80`);
  if (!/^[\p{L}\p{N}]/u.test(text) || !/[\p{L}\p{N}]$/u.test(text)) {
    errors.push(`${label}: text must begin and end with a letter or digit`);
  }
}

function validateGlossaryProse(label, text, kind, errors) {
  const definition = kind === "definition";
  const minLength = 20;
  const maxLength = definition ? 320 : 240;
  const minSentences = 1;
  const maxSentences = definition ? 3 : 2;
  if (typeof text !== "string" || text.trim().length === 0) {
    errors.push(`${label}: empty text`);
    return;
  }
  if (text !== text.trim()) errors.push(`${label}: text is not trimmed`);
  if (/[\r\n]/.test(text)) errors.push(`${label}: text must be a single line`);
  if (/[\p{Cc}\p{Cf}]/u.test(text)) errors.push(`${label}: text contains a control or format character`);
  if (glossaryDelimiters.some((delimiter) => text.includes(delimiter))) {
    errors.push(`${label}: text contains a rejected delimiter character`);
  }
  if (glossaryPlaceholderToken.test(text)) errors.push(`${label}: text contains a placeholder token`);
  for (const pattern of glossaryPlaceholderPatterns) {
    if (text.toLowerCase().includes(pattern)) {
      errors.push(`${label}: text contains a rejected placeholder pattern`);
      break;
    }
  }
  for (const pattern of secretPatterns) {
    if (pattern.test(text)) {
      errors.push(`${label}: text looks like a secret or personal data`);
      break;
    }
  }
  if (!glossaryAllowedPattern.test(text)) errors.push(`${label}: text contains an unsupported character`);
  if (text.length < minLength || text.length > maxLength) {
    errors.push(`${label}: text length must be between ${minLength} and ${maxLength}`);
  }
  const sentences = splitSentences(text);
  if (sentences.length < minSentences || sentences.length > maxSentences) {
    errors.push(`${label}: sentence count must be between ${minSentences} and ${maxSentences}`);
  }
  for (const sentence of sentences) {
    const count = wordCount(sentence);
    if (count < 1 || count > 20) errors.push(`${label}: sentence has ${count} words (max 20): "${sentence.slice(0, 110)}"`);
  }
  for (const pattern of banned) {
    if (pattern.test(text)) errors.push(`${label}: banned word or phrase '${text.match(pattern)?.[0]}'`);
  }
  checkReadability(label, text, errors, { checkAcronyms: false });
}

async function loadLatestCareerProfiles() {
  const root = path.join(repoRoot, "content/career-profiles");
  const profiles = new Map();
  const entries = await readdir(root, { withFileTypes: true });
  for (const entry of entries) {
    if (!entry.isDirectory()) continue;
    const dir = path.join(root, entry.name);
    const files = (await readdir(dir)).filter((name) => /^v[1-9][0-9]*\.json$/.test(name));
    let latest = null;
    let latestVersion = -1;
    for (const name of files) {
      const version = Number(name.slice(1, -5));
      if (version > latestVersion) {
        latestVersion = version;
        latest = name;
      }
    }
    if (!latest) continue;
    const parsed = JSON.parse(await readFile(path.join(dir, latest), "utf8"));
    profiles.set(parsed.profileKey ?? entry.name, parsed);
  }
  return profiles;
}

async function loadPrepBankItems() {
  const items = new Map();
  const files = (await readdir(prepDir)).filter((name) => name.endsWith(".json")).sort();
  for (const file of files) {
    const bank = JSON.parse(await readFile(path.join(prepDir, file), "utf8"));
    for (const item of bank.items ?? []) {
      items.set(item.id, { profileKey: bank.profileKey, competencyKey: item.competencyKey });
    }
  }
  return items;
}

// The R2 rules for content/design-problems; tests/InterviewCoach.UnitTests checks them too.
async function validateDesignProblems() {
  const errors = [];
  const levels = ["mid", "senior", "architect"];
  const stages = ["requirements", "high_level", "deep_dive", "failure", "summary"];
  const profiles = await loadLatestCareerProfiles();
  const ids = new Set();
  let count = 0;
  for (const file of (await readdir(designDir)).filter((name) => name.endsWith(".json")).sort()) {
    const bank = JSON.parse(await readFile(path.join(designDir, file), "utf8"));
    const keys = new Set((profiles.get(bank.profileKey)?.competencies ?? []).map((competency) => competency.key));
    for (const level of levels) {
      if (bank.problems.filter((problem) => problem.levels.includes(level)).length < 2) {
        errors.push(`${file}: fewer than 2 problems for ${level}`);
      }
    }
    for (const problem of bank.problems) {
      count += 1;
      const label = `design:${problem.id}`;
      if (ids.has(problem.id)) errors.push(`${label}: duplicate id`);
      ids.add(problem.id);
      if (!["draft", "released", "reviewed"].includes(problem.reviewStatus)) errors.push(`${label}: unknown reviewStatus`);
      const own = [problem.leadCompetencyKey, ...problem.supportCompetencyKeys];
      if (problem.supportCompetencyKeys.length < 1) errors.push(`${label}: needs a support competency`);
      for (const key of own) if (!keys.has(key)) errors.push(`${label}: unknown competency '${key}'`);
      for (const level of problem.levels) {
        if (!levels.includes(level)) errors.push(`${label}: unknown level '${level}'`);
        const items = problem.checklist.filter((item) => item.levels.includes(level)).length;
        if (items < 6 || items > 10) errors.push(`${label}: ${items} checklist items for ${level} (6 to 10)`);
      }
      const itemIds = new Set(problem.checklist.map((item) => item.id));
      if (itemIds.size !== problem.checklist.length) errors.push(`${label}: duplicate checklist item id`);
      for (const item of problem.checklist) {
        if (!stages.includes(item.stage)) errors.push(`${label} ${item.id}: unknown stage '${item.stage}'`);
        if (item.levels.some((level) => !problem.levels.includes(level))) errors.push(`${label} ${item.id}: level outside the problem`);
        if (!own.includes(item.competencyKey)) errors.push(`${label} ${item.id}: competency is not the lead or a support`);
      }
      if (!problem.sources?.length) errors.push(`${label}: needs a source`);
      for (const source of problem.sources ?? []) {
        if (!/^https:\/\//.test(source.url ?? "")) errors.push(`${label}: source URL must be https`);
      }
      const prose = [problem.goal, problem.context, ...problem.constraints, ...problem.checklist.map((item) => item.text)];
      for (const text of prose) {
        for (const pattern of banned) if (pattern.test(text)) errors.push(`${label}: banned word or phrase '${text.match(pattern)?.[0]}'`);
        for (const sentence of splitSentences(text)) {
          if (wordCount(sentence) > 20) errors.push(`${label}: sentence has more than 20 words: "${sentence.slice(0, 80)}"`);
        }
        checkReadability(label, text, errors, { checkAcronyms: false });
      }
    }
  }
  return { count, errors };
}

// A project must never say that the app checked the learner's code.
const projectClaims =
  /\b(verified|completed course|certified|certification|qualified|accredited|expert|passed the interview|ready to be hired|job-ready|hired|guaranteed|official|score)\b/i;

async function validateProjects() {
  const errors = [];
  const profiles = await loadLatestCareerProfiles();
  const prepItems = await loadPrepBankItems();
  let count = 0;
  for (const file of (await readdir(projectDir)).filter((name) => name.endsWith(".json")).sort()) {
    const project = JSON.parse(await readFile(path.join(projectDir, file), "utf8"));
    const label = `project:${project.projectKey}`;
    const keys = new Set((profiles.get(project.profileKey)?.competencies ?? []).map((competency) => competency.key));
    count += 1;
    if (!["draft", "released", "reviewed"].includes(project.reviewStatus)) errors.push(`${label}: unknown reviewStatus`);
    const ids = [...project.steps.flatMap((step) => step.checks), ...project.questions].map((item) => item.id);
    if (new Set(ids).size !== ids.length) errors.push(`${label}: duplicate check or question id`);
    const stepIds = new Set(project.steps.map((step) => step.id));
    if (!stepIds.has(project.questionsOpenAfter)) errors.push(`${label}: questionsOpenAfter names no step`);
    const prose = [project.title, project.cvLine, project.story, ...project.rules, project.tools, project.aiNote];
    for (const step of project.steps) {
      if (step.checks.length < 2 || step.checks.length > 5) errors.push(`${label} ${step.id}: needs 2 to 5 checks`);
      if (!step.hint?.trim()) errors.push(`${label} ${step.id}: needs a hint`);
      prose.push(step.title, step.build, step.safety ?? "", step.hint, ...step.checks.map((check) => check.text));
      for (const link of step.links ?? []) {
        if (!/^https:\/\//.test(link.url ?? "")) errors.push(`${label} ${step.id}: link URL must be https`);
      }
      for (const reading of [...step.readFirst, ...(step.readAfter ? [step.readAfter] : [])]) {
        if (!keys.has(reading.competencyKey)) errors.push(`${label} ${step.id}: unknown competency '${reading.competencyKey}'`);
        if (prepItems.get(reading.questionId)?.competencyKey !== reading.competencyKey) {
          errors.push(`${label} ${step.id}: no Prep Bank question '${reading.questionId}' for that competency`);
        }
      }
    }
    for (const question of project.questions) {
      if (question.stepId && !stepIds.has(question.stepId)) errors.push(`${label} ${question.id}: unknown step`);
      if (question.points.length !== 3) errors.push(`${label} ${question.id}: needs 3 points`);
      prose.push(question.text, ...question.points);
    }
    for (const text of prose) {
      for (const pattern of [...banned, projectClaims]) {
        if (pattern.test(text)) errors.push(`${label}: banned word or phrase '${text.match(pattern)?.[0]}'`);
      }
      for (const sentence of splitSentences(text)) {
        if (wordCount(sentence) > 25) errors.push(`${label}: sentence has more than 25 words: "${sentence.slice(0, 80)}"`);
      }
    }
  }
  return { count, errors };
}

async function validateGlossary() {
  const errors = [];
  const warnings = [];
  let text;
  try {
    text = await readFile(glossaryPath, "utf8");
  } catch {
    errors.push("glossary: content/glossary/glossary.json is missing");
    return { count: 0, errors, warnings };
  }
  let document;
  try {
    document = JSON.parse(text);
  } catch (error) {
    errors.push(`glossary: invalid JSON: ${String(error.message ?? error).split("\n")[0]}`);
    return { count: 0, errors, warnings };
  }
  if (typeof document !== "object" || document === null || Array.isArray(document)) {
    errors.push("glossary: root must be an object");
    return { count: 0, errors, warnings };
  }
  const rootKeys = Object.keys(document);
  for (const key of rootKeys) {
    if (key !== "version" && key !== "entries") errors.push(`glossary: unknown top-level key '${key}'`);
  }
  if (document.version !== 1) errors.push("glossary: version must be 1");
  if (!Array.isArray(document.entries) || document.entries.length === 0) {
    errors.push("glossary: entries must be a non-empty array");
    return { count: 0, errors, warnings };
  }
  const profiles = await loadLatestCareerProfiles();
  const prepItems = await loadPrepBankItems();
  const entryKeys = [
    "id",
    "term",
    "aliases",
    "definition",
    "example",
    "relatedTermIds",
    "relatedCompetencies",
    "sourceQuestionIds",
  ];
  const requiredKeys = entryKeys.filter((key) => key !== "example");
  const ids = new Set();
  const surfaces = new Map();
  const coveredPairs = new Set();
  const entries = document.entries;
  for (const [index, entry] of entries.entries()) {
    if (typeof entry !== "object" || entry === null || Array.isArray(entry)) {
      errors.push(`glossary entry ${index}: must be an object`);
      continue;
    }
    for (const key of Object.keys(entry)) {
      if (!entryKeys.includes(key)) errors.push(`glossary entry ${index}: unknown key '${key}'`);
    }
    for (const key of requiredKeys) {
      if (!(key in entry)) errors.push(`glossary entry ${index}: missing required key '${key}'`);
    }
    const id = typeof entry.id === "string" ? entry.id : "";
    const label = `glossary:${id || index}`;
    if (typeof entry.id !== "string" || !glossarySlugPattern.test(entry.id) || entry.id.length < 2 || entry.id.length > 64) {
      errors.push(`${label}: id must be a lowercase slug of 2 to 64 characters`);
    }
    if (id) {
      if (ids.has(id)) errors.push(`${label}: duplicate id`);
      ids.add(id);
    }
    if (typeof entry.term === "string") {
      validateGlossaryText(`${label} term`, entry.term, errors);
      addGlossarySurface(surfaces, entry.term, label, errors);
    } else {
      errors.push(`${label}: term must be a string`);
    }
    if (!Array.isArray(entry.aliases) || entry.aliases.length > 6) {
      errors.push(`${label}: aliases must be an array of 0 to 6 strings`);
    } else {
      for (const alias of glossaryAliasesRepeatingTerm(entry.term, entry.aliases)) {
        errors.push(`${label}: alias '${alias}' must differ from the term '${entry.term}'`);
      }
      const seenAliases = new Set();
      for (const alias of entry.aliases) {
        if (typeof alias !== "string") {
          errors.push(`${label}: alias must be a string`);
          continue;
        }
        validateGlossaryText(`${label} alias`, alias, errors);
        const lowered = alias.toLowerCase();
        if (seenAliases.has(lowered)) errors.push(`${label}: duplicate alias '${alias}'`);
        seenAliases.add(lowered);
        addGlossarySurface(surfaces, alias, label, errors);
      }
    }
    if (typeof entry.definition === "string") {
      validateGlossaryProse(`${label} definition`, entry.definition, "definition", errors);
    } else {
      errors.push(`${label}: definition must be a string`);
    }
    if (entry.example !== undefined && entry.example !== null) {
      if (typeof entry.example === "string") {
        validateGlossaryProse(`${label} example`, entry.example, "example", errors);
      } else {
        errors.push(`${label}: example must be a string or null`);
      }
    }
    if (!Array.isArray(entry.relatedTermIds) || entry.relatedTermIds.length > 6 || entry.relatedTermIds.some((item) => typeof item !== "string")) {
      errors.push(`${label}: relatedTermIds must be an array of 0 to 6 strings`);
    } else {
      if (new Set(entry.relatedTermIds).size !== entry.relatedTermIds.length) {
        errors.push(`${label}: relatedTermIds must be unique`);
      }
      for (const relatedId of entry.relatedTermIds) {
        if (relatedId === id) errors.push(`${label}: relatedTermIds must not include itself`);
      }
    }
    const pairs = [];
    if (!Array.isArray(entry.relatedCompetencies) || entry.relatedCompetencies.length < 1 || entry.relatedCompetencies.length > 6) {
      errors.push(`${label}: relatedCompetencies must be an array of 1 to 6 items`);
    } else {
      const seenPairs = new Set();
      for (const related of entry.relatedCompetencies) {
        if (typeof related !== "object" || related === null || Array.isArray(related)) {
          errors.push(`${label}: relatedCompetencies item must be an object`);
          continue;
        }
        for (const key of Object.keys(related)) {
          if (key !== "profileKey" && key !== "competencyKey") {
            errors.push(`${label}: unknown related competency key '${key}'`);
          }
        }
        if (typeof related.profileKey !== "string" || typeof related.competencyKey !== "string") {
          errors.push(`${label}: relatedCompetencies item needs profileKey and competencyKey`);
          continue;
        }
        const pairKey = `${related.profileKey}\u0000${related.competencyKey}`;
        if (seenPairs.has(pairKey)) errors.push(`${label}: duplicate related competency ${related.profileKey}/${related.competencyKey}`);
        seenPairs.add(pairKey);
        pairs.push(pairKey);
        coveredPairs.add(pairKey);
        const profile = profiles.get(related.profileKey);
        if (!profile) {
          errors.push(`${label}: unknown profile '${related.profileKey}'`);
        } else if (!(profile.competencies ?? []).some((competency) => competency.key === related.competencyKey)) {
          errors.push(`${label}: unknown competency '${related.profileKey}/${related.competencyKey}'`);
        }
      }
    }
    if (!Array.isArray(entry.sourceQuestionIds) || entry.sourceQuestionIds.length < 1 || entry.sourceQuestionIds.length > 3 || entry.sourceQuestionIds.some((item) => typeof item !== "string")) {
      errors.push(`${label}: sourceQuestionIds must be an array of 1 to 3 strings`);
    } else {
      if (new Set(entry.sourceQuestionIds).size !== entry.sourceQuestionIds.length) {
        errors.push(`${label}: sourceQuestionIds must be unique`);
      }
      for (const sourceId of entry.sourceQuestionIds) {
        const item = prepItems.get(sourceId);
        if (!item) {
          errors.push(`${label}: unknown source question '${sourceId}'`);
          continue;
        }
        const pairKey = `${item.profileKey}\u0000${item.competencyKey}`;
        if (!pairs.includes(pairKey)) {
          errors.push(`${label}: source question '${sourceId}' is outside relatedCompetencies`);
        }
      }
    }
  }
  for (const entry of entries) {
    if (!entry || !Array.isArray(entry.relatedTermIds)) continue;
    const label = `glossary:${entry.id ?? "?"}`;
    for (const relatedId of entry.relatedTermIds) {
      if (typeof relatedId === "string" && !ids.has(relatedId)) {
        errors.push(`${label}: unknown related term '${relatedId}'`);
      }
    }
  }
  let competencyCount = 0;
  for (const [profileKey, profile] of [...profiles.entries()].sort(([left], [right]) => left.localeCompare(right))) {
    const competencyKeys = profile.competencies ?? [];
    competencyCount += competencyKeys.length;
    if (!competencyKeys.some((competency) => coveredPairs.has(`${profileKey}\u0000${competency.key}`))) {
      errors.push(`glossary coverage: profile '${profileKey}' has no related competency entry`);
    }
    for (const competency of competencyKeys) {
      if (!coveredPairs.has(`${profileKey}\u0000${competency.key}`)) {
        errors.push(`glossary coverage: competency '${profileKey}/${competency.key}' has no entry`);
      }
    }
  }
  return { count: entries.length, profileCount: profiles.size, competencyCount, errors, warnings };
}

function addGlossarySurface(surfaces, surface, label, errors) {
  const key = surface.toLowerCase();
  if (surfaces.has(key) && surfaces.get(key) !== label) {
    errors.push(`${label}: duplicate term or alias '${surface}' already used by ${surfaces.get(key)}`);
  } else {
    surfaces.set(key, label);
  }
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
let glossaryCount = 0;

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
    if (!Array.isArray(drill.sources) || drill.sources.length < 2) {
      errors.push(`${label}: sources must have at least two entries`);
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

if (requested.length === 0 || requested.includes("design-problems")) {
  const design = await validateDesignProblems();
  for (const message of design.errors) console.error(`ERROR ${message}`);
  errorCount += design.errors.length;
  console.log(`design problems: ${design.count} problems, ${design.errors.length} errors`);
}

if (requested.length === 0 || requested.includes("projects")) {
  const projects = await validateProjects();
  for (const message of projects.errors) console.error(`ERROR ${message}`);
  errorCount += projects.errors.length;
  console.log(`projects: ${projects.count} projects, ${projects.errors.length} errors`);
}

const validateGlossaryFile = requested.length === 0 || requested.includes("glossary");
if (validateGlossaryFile) {
  const glossary = await validateGlossary();
  glossaryCount = glossary.count;
  for (const message of glossary.errors) console.error(`ERROR ${message}`);
  for (const message of glossary.warnings) console.warn(`WARN ${message}`);
  errorCount += glossary.errors.length;
  warningCount += glossary.warnings.length;
  console.log(`glossary: ${glossary.count} entries, ${glossary.profileCount} profiles, ${glossary.competencyCount} competencies, ${glossary.errors.length} errors, ${glossary.warnings.length} warnings`);
}

console.log(`Total: ${files.length} files, ${itemCount} items, ${drillCount} drills, ${glossaryCount} glossary entries, ${codeItems} with code pairs, ${diagramItems} with diagrams, ${errorCount} errors, ${warningCount} warnings`);
if (errorCount > 0) process.exit(1);
