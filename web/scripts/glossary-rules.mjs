export function glossaryAliasesRepeatingTerm(term, aliases) {
  if (typeof term !== "string" || !Array.isArray(aliases)) return [];
  const termLower = term.toLowerCase();
  return aliases.filter(
    (alias) => typeof alias === "string" && alias.toLowerCase() === termLower,
  );
}
