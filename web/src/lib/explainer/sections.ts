import {
  explainerSectionLabelMaxLength,
  type ExplainerSection,
} from "./types";

const headingPattern = /^#{1,6}[ \t]+\S/;

function headingText(line: string): string {
  let index = 0;
  while (index < line.length && line[index] === "#") {
    index++;
  }

  while (index < line.length && (line[index] === " " || line[index] === "\t")) {
    index++;
  }

  let text = line.slice(index).trimEnd();
  let runStart = text.length;
  while (runStart > 0 && text[runStart - 1] === "#") {
    runStart--;
  }

  if (
    runStart < text.length &&
    runStart > 0 &&
    (text[runStart - 1] === " " || text[runStart - 1] === "\t")
  ) {
    text = text.slice(0, runStart).trimEnd();
  }

  return text;
}

function clipLabel(label: string): string {
  if (label.length <= explainerSectionLabelMaxLength) {
    return label;
  }

  let length = explainerSectionLabelMaxLength - 1;
  const code = label.charCodeAt(length - 1);
  if (code >= 0xd800 && code <= 0xdbff) {
    length--;
  }

  return `${label.slice(0, length)}…`;
}

export function lessonSections(bodyMarkdown: string): ExplainerSection[] {
  const normalized = bodyMarkdown.replace(/\r\n/g, "\n").replace(/\r/g, "\n");
  let inFence = false;
  let introHasContent = false;
  const labels: string[] = [];

  for (const line of normalized.split("\n")) {
    const trimmedStart = line.trimStart();
    const isFence = trimmedStart.startsWith("```") || trimmedStart.startsWith("~~~");
    if (isFence) {
      inFence = !inFence;
      if (labels.length === 0 && line.trim().length > 0) {
        introHasContent = true;
      }
      continue;
    }

    if (!inFence && headingPattern.test(line)) {
      labels.push(clipLabel(headingText(line)));
      continue;
    }

    if (labels.length === 0 && line.trim().length > 0) {
      introHasContent = true;
    }
  }

  if (labels.length === 0) {
    return [];
  }

  const sections: ExplainerSection[] = [];
  if (introHasContent) {
    sections.push({ index: sections.length, label: "Introduction" });
  }

  for (const label of labels) {
    sections.push({ index: sections.length, label });
  }

  return sections;
}
