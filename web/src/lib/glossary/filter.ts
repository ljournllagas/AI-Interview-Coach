import type { GlossaryEntryView, GlossaryLevel } from "./types";

export { stripInlineCodeDelimiters } from "./inline-code";

export const glossaryAllOption = "all";

type GlossaryFilters = {
  query?: string;
  profileKey?: string;
  competencyKey?: string;
};

export type GlossaryProfileOption = {
  profileKey: string;
  profileDisplayName: string;
};

export type GlossaryCompetencyOption = {
  profileKey: string;
  competencyKey: string;
  profileDisplayName: string;
  competencyDisplayName: string;
  value: string;
  label: string;
};

export type GlossaryLetterGroup = {
  letter: string;
  entries: GlossaryEntryView[];
};

function compareText(left: string, right: string): number {
  return left < right ? -1 : left > right ? 1 : 0;
}

export function glossaryLevelLabel(level: GlossaryLevel): string {
  if (level === "junior") return "Junior";
  if (level === "mid") return "Mid-level";
  if (level === "senior") return "Senior";
  return "Architect";
}

function competencyOptionValue(profileKey: string, competencyKey: string): string {
  return `${profileKey}:${competencyKey}`;
}

export function filterGlossaryEntries(
  entries: readonly GlossaryEntryView[],
  filters: GlossaryFilters = {},
): GlossaryEntryView[] {
  const query = (filters.query ?? "").trim().toLowerCase();
  const profileKey = filters.profileKey ?? glossaryAllOption;
  const competencyKey = filters.competencyKey ?? glossaryAllOption;

  return entries.filter((entry) => {
    if (query) {
      const matchesQuery =
        entry.term.toLowerCase().includes(query) ||
        entry.aliases.some((alias) => alias.toLowerCase().includes(query)) ||
        entry.definition.toLowerCase().includes(query);
      if (!matchesQuery) return false;
    }

    if (profileKey !== glossaryAllOption) {
      if (!entry.relatedCompetencies.some((item) => item.profileKey === profileKey)) {
        return false;
      }
    }

    if (competencyKey !== glossaryAllOption) {
      const matchesCompetency = entry.relatedCompetencies.some(
        (item) => competencyOptionValue(item.profileKey, item.competencyKey) === competencyKey,
      );
      if (!matchesCompetency) return false;
    }

    return true;
  });
}

export function glossaryProfileOptions(
  entries: readonly GlossaryEntryView[],
): GlossaryProfileOption[] {
  const profiles = new Map<string, GlossaryProfileOption>();
  for (const entry of entries) {
    for (const related of entry.relatedCompetencies) {
      if (!profiles.has(related.profileKey)) {
        profiles.set(related.profileKey, {
          profileKey: related.profileKey,
          profileDisplayName: related.profileDisplayName,
        });
      }
    }
  }
  return [...profiles.values()].sort(
    (left, right) =>
      compareText(left.profileDisplayName, right.profileDisplayName) ||
      compareText(left.profileKey, right.profileKey),
  );
}

export function glossaryCompetencyOptions(
  entries: readonly GlossaryEntryView[],
  profileKey: string = glossaryAllOption,
): GlossaryCompetencyOption[] {
  const options = new Map<string, GlossaryCompetencyOption>();
  for (const entry of entries) {
    for (const related of entry.relatedCompetencies) {
      if (profileKey !== glossaryAllOption && related.profileKey !== profileKey) continue;
      const value = competencyOptionValue(related.profileKey, related.competencyKey);
      if (options.has(value)) continue;
      options.set(value, {
        profileKey: related.profileKey,
        competencyKey: related.competencyKey,
        profileDisplayName: related.profileDisplayName,
        competencyDisplayName: related.competencyDisplayName,
        value,
        label: `${related.competencyDisplayName} — ${related.profileDisplayName}`,
      });
    }
  }
  return [...options.values()].sort(
    (left, right) =>
      compareText(left.profileDisplayName, right.profileDisplayName) ||
      compareText(left.competencyDisplayName, right.competencyDisplayName) ||
      compareText(left.profileKey, right.profileKey) ||
      compareText(left.competencyKey, right.competencyKey),
  );
}

export function glossaryLetterGroups(
  entries: readonly GlossaryEntryView[],
): GlossaryLetterGroup[] {
  const groups = new Map<string, GlossaryEntryView[]>();
  for (const entry of entries) {
    const first = [...entry.term.trim()][0]?.toUpperCase() ?? "#";
    const existing = groups.get(first);
    if (existing) {
      existing.push(entry);
    } else {
      groups.set(first, [entry]);
    }
  }
  return [...groups.entries()]
    .sort(([left], [right]) => compareText(left, right))
    .map(([letter, groupedEntries]) => ({ letter, entries: groupedEntries }));
}
