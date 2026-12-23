/** Order Career Profile suggestions from the free-text current role entered in step 1. */
const suggestionRules: { pattern: RegExp; keys: string[] }[] = [
  {
    pattern:
      /\b(full[- ]?stack|front[- ]?end|react|typescript|javascript|web (developer|engineer))\b/i,
    keys: ["full-stack-product-engineer"],
  },
  {
    pattern: /(\.net|dotnet|asp\.?net|c#|\bbackend\b|\bback[- ]end\b)/i,
    keys: ["dotnet-backend-engineer"],
  },
  {
    pattern: /\b(data (scientist|science|analyst)|statistician)\b/i,
    keys: ["data-scientist"],
  },
  {
    pattern: /\b(forward[- ]?deployed|fde|(solutions?|customer) engineer|ai consultant)\b/i,
    keys: ["forward-deployed-ai-engineer"],
  },
  {
    pattern: /\b(ai|ml|machine learning|llm|rag|genai|generative ai)\b/i,
    keys: ["ai-engineer", "ml-platform-engineer"],
  },
  {
    pattern: /\b(security|secops|appsec|infosec)\b/i,
    keys: ["security-engineer"],
  },
  {
    pattern: /\b(data|etl|analytics|pipeline|warehouse|bi)\b/i,
    keys: ["data-engineer"],
  },
  {
    pattern:
      /\b(manager|management|lead|leader|director|em|engineering manager|team lead)\b/i,
    keys: ["engineering-manager"],
  },
  {
    pattern: /\b(architect|architecture)\b/i,
    keys: ["cloud-solutions-architect"],
  },
  {
    pattern:
      /\b(cloud|sre|site reliability|platform|devops|infra|infrastructure|kubernetes|k8s|observability)\b/i,
    keys: ["platform-sre-engineer"],
  },
];

/** Keys suggested for a role, in priority order, limited to profiles that exist. */
export function suggestedProfileKeys(
  currentRole: string,
  availableKeys: readonly string[],
  limit = 3,
): string[] {
  const role = currentRole.trim();
  if (!role) return [];

  const available = new Set(availableKeys);
  const result: string[] = [];
  for (const rule of suggestionRules) {
    if (!rule.pattern.test(role)) continue;
    for (const key of rule.keys) {
      if (available.has(key) && !result.includes(key)) result.push(key);
      if (result.length >= limit) return result;
    }
  }

  return result;
}
