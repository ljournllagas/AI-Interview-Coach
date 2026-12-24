/**
 * Paired code samples in model answers.
 *
 * Prep Bank and drill model answers pair each minimal C# example with the same example in
 * Python (D-097). A learner on a C# track reads the C# sample open and the Python one in a
 * closed "Python version" disclosure, and the other way round on a Python track. The content
 * keeps both samples; only the presentation changes.
 */

export type SampleLanguage = "csharp" | "python";

/**
 * The code-sample language of each published Career Profile, from the `codingCapabilities`
 * language in `content/career-profiles/<profileKey>/<latest>.json`. Profiles with no coding
 * track (Engineering Manager) are absent and keep both samples open.
 */
const profileSampleLanguages: Readonly<Record<string, SampleLanguage>> = {
  "dotnet-backend-engineer": "csharp",
  "full-stack-product-engineer": "csharp",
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
  csharp: "C#",
  python: "Python",
};

export function sampleLanguage(lang: unknown): SampleLanguage | null {
  if (typeof lang !== "string") return null;
  const value = lang.trim().toLowerCase();
  if (value === "csharp" || value === "cs" || value === "c#") return "csharp";
  if (value === "python" || value === "py") return "python";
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

function markPairs(parent: MdastNode, preferred: SampleLanguage) {
  const children = parent.children;
  if (!Array.isArray(children)) return;
  for (let index = 0; index < children.length; index += 1) {
    const first = children[index];
    const second = children[index + 1];
    const firstLanguage = first?.type === "code" ? sampleLanguage(first.lang) : null;
    const secondLanguage = second?.type === "code" ? sampleLanguage(second.lang) : null;
    if (firstLanguage && secondLanguage && firstLanguage !== secondLanguage) {
      const [open, alt] = firstLanguage === preferred ? [first, second] : [second, first];
      const altLanguage = firstLanguage === preferred ? secondLanguage : firstLanguage;
      alt.data = {
        ...alt.data,
        hProperties: {
          ...((alt.data?.hProperties as Record<string, unknown> | undefined) ?? {}),
          [altSampleProperty]: altLanguage,
        },
      };
      // The learner's language reads first; the other sample follows in its disclosure.
      children[index] = open;
      children[index + 1] = alt;
      index += 1;
      continue;
    }
    if (first) markPairs(first, preferred);
  }
}

/**
 * Remark plugin: in each pair of adjacent C# and Python code blocks, put the preferred language
 * first and mark the other one so the renderer shows it in a closed disclosure. A lone sample,
 * or a pair of the same language, is left as it is.
 */
export function remarkPairedCodeSamples(preferred: SampleLanguage) {
  return function attacher() {
    return function transformer(tree: MdastNode) {
      markPairs(tree, preferred);
    };
  };
}
