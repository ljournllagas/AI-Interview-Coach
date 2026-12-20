// @vitest-environment jsdom
import { readFile, readdir } from "node:fs/promises";
import path from "node:path";
import mermaid from "mermaid";
import { describe, expect, it } from "vitest";

import { interviewDrills } from "./interview-drills";

mermaid.initialize({ startOnLoad: false, securityLevel: "strict" });

function mermaidBlocks(markdown: string): string[] {
  return [...markdown.matchAll(/```mermaid\s*\n([\s\S]*?)```/g)].map((match) => match[1]);
}

describe("content Mermaid diagrams", () => {
  it("curated drills use valid, plain, safe Mermaid diagrams", async () => {
    for (const drill of Object.values(interviewDrills).flat()) {
      for (const block of mermaidBlocks(drill.modelAnswer)) {
        await expect(mermaid.parse(block), `drill:${drill.id}`).resolves.toBeTruthy();
        expect(block, `drill:${drill.id}`).not.toMatch(/\b(click|style|classDef|linkStyle)\b/);
        expect(block, `drill:${drill.id}`).not.toContain("<");
      }
    }
  });

  it("interview prep bank answers use valid, plain, safe Mermaid diagrams", async () => {
    const prepDir = path.resolve(process.cwd(), "../content/interview-prep");
    const files = (await readdir(prepDir)).filter((name) => name.endsWith(".json")).sort();
    let diagramCount = 0;
    for (const file of files) {
      const bank = JSON.parse(await readFile(path.join(prepDir, file), "utf8")) as {
        items: { id: string; modelAnswer: string }[];
      };
      for (const item of bank.items) {
        for (const block of mermaidBlocks(item.modelAnswer)) {
          diagramCount += 1;
          await expect(mermaid.parse(block), item.id).resolves.toBeTruthy();
          expect(block, item.id).not.toMatch(/\b(click|style|classDef|linkStyle)\b/);
          expect(block, item.id).not.toContain("<");
        }
      }
    }
    expect(diagramCount).toBeGreaterThan(0);
  });
});
