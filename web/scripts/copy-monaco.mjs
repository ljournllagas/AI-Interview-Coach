// Copies the Monaco AMD bundle into public/ so the CSP can stay self-only.
// Runs before dev and build; the copied directory is gitignored.
import { cpSync, existsSync, mkdirSync, rmSync } from "node:fs";
import { dirname, resolve } from "node:path";
import { fileURLToPath } from "node:url";

const here = dirname(fileURLToPath(import.meta.url));
const source = resolve(here, "../node_modules/monaco-editor/min/vs");
const target = resolve(here, "../public/monaco/vs");

if (!existsSync(source)) {
  console.error("monaco-editor is not installed; run npm install first.");
  process.exit(1);
}

rmSync(target, { recursive: true, force: true });
mkdirSync(dirname(target), { recursive: true });
cpSync(source, target, { recursive: true });
