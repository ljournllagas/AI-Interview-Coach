import type { GlossaryEntryView } from "./types";

export type GlossarySegment = {
  text: string;
  entryId: string | null;
};

type Surface = {
  entryId: string;
  lower: string;
  acronym: string | null;
};

const wordCharacter = /[\p{L}\p{N}_]/u;

// DI lifetime keywords are also everyday words ("scoped token", "transient failure"), so they
// link only when the text also says "singleton" or "lifetime".
// shortcut: two hard-coded words; move this into the catalog schema if more terms need context.
const lifetimeKeywords = new Set(["scoped", "transient"]);
const lifetimeContext = /\b(singleton|lifetimes?)\b/i;

/** A short surface with two or more capitals (DiD, RAG, CI/CD) is an acronym: case matters. */
function isAcronym(surface: string): boolean {
  return /^\S{2,5}$/.test(surface) && (surface.match(/\p{Lu}/gu)?.length ?? 0) >= 2;
}

function compareText(left: string, right: string): number {
  return left < right ? -1 : left > right ? 1 : 0;
}

function isWordCharacter(char: string): boolean {
  return char.length > 0 && wordCharacter.test(char);
}

function charBefore(text: string, index: number): string {
  if (index <= 0) return "";
  const code = text.charCodeAt(index - 1);
  if (code >= 0xdc00 && code <= 0xdfff && index >= 2) {
    return text.slice(index - 2, index);
  }
  return text.slice(index - 1, index);
}

function charAfter(text: string, index: number): string {
  if (index >= text.length) return "";
  const code = text.charCodeAt(index);
  if (code >= 0xd800 && code <= 0xdbff && index + 2 <= text.length) {
    return text.slice(index, index + 2);
  }
  return text.slice(index, index + 1);
}

function collectSurfaces(entries: readonly GlossaryEntryView[]): Surface[] {
  const surfaces: Surface[] = [];
  const seenSurfaces = new Set<string>();
  for (const entry of entries) {
    for (const raw of [entry.term, ...entry.aliases]) {
      const lower = raw.toLowerCase();
      if (!lower) continue;
      const key = `${entry.id}\u0000${lower}`;
      if (seenSurfaces.has(key)) continue;
      seenSurfaces.add(key);
      surfaces.push({ entryId: entry.id, lower, acronym: isAcronym(raw) ? raw : null });
    }
  }
  return surfaces.sort(
    (left, right) =>
      right.lower.length - left.lower.length ||
      compareText(left.entryId, right.entryId) ||
      compareText(left.lower, right.lower),
  );
}

/**
 * Segments one text node into plain text and matched glossary terms. Later occurrences of an
 * already seen entry id stay plain while still consuming the matched span. `context` is the whole
 * prompt when `text` is only a piece of it.
 */
export function segmentGlossaryText(
  text: string,
  entries: readonly GlossaryEntryView[],
  seen: Set<string> = new Set<string>(),
  context: string = text,
): GlossarySegment[] {
  if (!text) return [];
  const surfaces = collectSurfaces(entries);
  if (surfaces.length === 0) return [{ text, entryId: null }];

  const lowerText = text.toLowerCase();
  const segments: GlossarySegment[] = [];
  let plainStart = 0;
  let index = 0;

  const pushPlain = (value: string) => {
    if (!value) return;
    const last = segments[segments.length - 1];
    if (last && last.entryId === null) {
      last.text += value;
    } else {
      segments.push({ text: value, entryId: null });
    }
  };

  while (index < text.length) {
    if (isWordCharacter(charBefore(text, index))) {
      index += 1;
      continue;
    }

    let matched: Surface | null = null;
    let matchedEnd = index;
    for (const surface of surfaces) {
      if (!lowerText.startsWith(surface.lower, index)) continue;
      const end = index + surface.lower.length;
      if (isWordCharacter(charAfter(text, end))) continue;
      // All caps also counts, so "NDCG" still finds nDCG while "did" never finds DiD.
      const found = text.slice(index, end);
      if (surface.acronym && found !== surface.acronym && found !== found.toUpperCase()) continue;
      if (lifetimeKeywords.has(surface.lower) && !lifetimeContext.test(context)) continue;
      matched = surface;
      matchedEnd = end;
      break;
    }

    if (!matched) {
      index += 1;
      continue;
    }

    pushPlain(text.slice(plainStart, index));
    const matchedText = text.slice(index, matchedEnd);
    if (seen.has(matched.entryId)) {
      pushPlain(matchedText);
    } else {
      seen.add(matched.entryId);
      segments.push({ text: matchedText, entryId: matched.entryId });
    }
    index = matchedEnd;
    plainStart = matchedEnd;
  }

  pushPlain(text.slice(plainStart));
  return segments;
}
