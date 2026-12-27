/**
 * Paired code samples in model answers.
 *
 * Prep Bank and drill model answers pair each minimal C# example with the same example in
 * Python (D-097). A learner on a C# track reads the C# sample open and the Python one in a
 * closed "Python version" disclosure, and the other way round on a Python track. Full-Stack
 * drills add a TypeScript sample, which opens for that track (D-169). The content keeps every
 * sample; only the presentation changes.
 */

export type SampleLanguage = "csharp" | "python" | "typescript";

/**
 * The code-sample language of each published Career Profile, from the `codingCapabilities`
 * language in `content/career-profiles/<profileKey>/<latest>.json`. Profiles with no coding
 * track (Engineering Manager) are absent and keep every sample open. Full-Stack reads TypeScript,
 * although its Coding Lab runs C#, because its topics are the browser and React (D-169).
 */
const profileSampleLanguages: Readonly<Record<string, SampleLanguage>> = {
  "dotnet-backend-engineer": "csharp",
  "full-stack-product-engineer": "typescript",
  "ai-engineer": "python",
  "cloud-solutions-architect": "python",
  "data-engineer": "python",
  "data-scientist": "python",
  "forward-deployed-ai-engineer": "python",
  "ml-platform-engineer": "python",
  "platform-sre-engineer": "python",
  "security-engineer": "python",
};

export function profileSampleLanguage(profileKey: string | null | undefined): SampleLanguage | null {
  if (!profileKey) return null;
  return Object.prototype.hasOwnProperty.call(profileSampleLanguages, profileKey)
    ? profileSampleLanguages[profileKey]
    : null;
}

export const sampleLanguageLabels: Readonly<Record<SampleLanguage, string>> = {
  typescript: "TypeScript",
  csharp: "C#",
  python: "Python",
};

export function sampleLanguage(lang: unknown): SampleLanguage | null {
  if (typeof lang !== "string") return null;
  const value = lang.trim().toLowerCase();
  if (value === "csharp" || value === "cs" || value === "c#") return "csharp";
  if (value === "python" || value === "py") return "python";
  if (value === "typescript" || value === "ts") return "typescript";
  return null;
}

type MdastNode = {
  type?: string;
  lang?: string | null;
  children?: MdastNode[];
  data?: Record<string, unknown>;
};

/** hast property that marks the off-track sample of a pair; rendered as `data-alt-sample`. */
export const altSampleProperty = "dataAltSample";

/**
 * What to open when a group has no sample in the learner's language. Full-Stack drills have a
 * TypeScript sample; the Full-Stack Prep Bank does not yet, so its C# sample opens as before.
 */
const fallbackLanguage: Partial<Record<SampleLanguage, SampleLanguage>> = { typescript: "csharp" };

function codeLanguageOf(node: MdastNode | undefined): SampleLanguage | null {
  return node?.type === "code" ? sampleLanguage(node.lang) : null;
}

function markGroups(parent: MdastNode, preferred: SampleLanguage) {
  const children = parent.children;
  if (!Array.isArray(children)) return;
  for (let index = 0; index < children.length; index += 1) {
    // A group is a run of adjacent samples, each in another language.
    const languages: SampleLanguage[] = [];
    for (let next = index; next < children.length; next += 1) {
      const language = codeLanguageOf(children[next]);
      if (!language || languages.includes(language)) break;
      languages.push(language);
    }
    if (languages.length < 2) {
      if (children[index]) markGroups(children[index], preferred);
      continue;
    }
    const fallback = fallbackLanguage[preferred];
    const open = languages.includes(preferred)
      ? preferred
      : fallback && languages.includes(fallback)
        ? fallback
        : null;
    if (open) {
      const group = children.slice(index, index + languages.length);
      const openAt = languages.indexOf(open);
      group.forEach((node, position) => {
        if (position === openAt) return;
        node.data = {
          ...node.data,
          hProperties: {
            ...((node.data?.hProperties as Record<string, unknown> | undefined) ?? {}),
            [altSampleProperty]: languages[position],
          },
        };
      });
      // The learner's language reads first; the other samples follow in their disclosures.
      const [openNode] = group.splice(openAt, 1);
      children.splice(index, languages.length, openNode, ...group);
    }
    index += languages.length - 1;
  }
}

/**
 * Remark plugin: in each group of adjacent code samples in different languages, put the preferred
 * language first and mark the others so the renderer shows each in a closed disclosure. A lone
 * sample, or a pair of the same language, is left as it is.
 */
export function remarkPairedCodeSamples(preferred: SampleLanguage) {
  return function attacher() {
    return function transformer(tree: MdastNode) {
      markGroups(tree, preferred);
    };
  };
}
