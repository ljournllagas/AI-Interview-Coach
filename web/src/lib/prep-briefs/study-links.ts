import type { PrepBriefStudyLink, PrepBriefView } from "@/lib/prep-briefs/types";

function listFor(brief: PrepBriefView, section: PrepBriefStudyLink["section"]): readonly unknown[] {
  switch (section) {
    case "gap":
      return brief.content.gaps;
    case "requirement":
      return brief.content.requirements;
    case "study_action":
      return brief.content.studyActions;
  }
}

export function normalizeStudyLinks(brief: PrepBriefView): Map<string, PrepBriefStudyLink> {
  const links = new Map<string, PrepBriefStudyLink>();
  const raw = (brief as { studyLinks?: unknown }).studyLinks;
  if (!Array.isArray(raw)) return links;

  for (const entry of raw) {
    if (typeof entry !== "object" || entry === null) continue;
    const candidate = entry as Record<string, unknown>;
    const section = candidate.section;
    if (section !== "gap" && section !== "requirement" && section !== "study_action") continue;
    const index = candidate.index;
    if (typeof index !== "number" || !Number.isInteger(index) || index < 0) continue;
    if (index >= listFor(brief, section).length) continue;
    const competencyKey = candidate.competencyKey;
    const competencyDisplayName = candidate.competencyDisplayName;
    if (typeof competencyKey !== "string" || competencyKey.trim() === "") continue;
    if (typeof competencyDisplayName !== "string" || competencyDisplayName.trim() === "") continue;
    const key = `${section}:${index}`;
    if (links.has(key)) continue;
    links.set(key, { section, index, competencyKey, competencyDisplayName });
  }

  return links;
}
