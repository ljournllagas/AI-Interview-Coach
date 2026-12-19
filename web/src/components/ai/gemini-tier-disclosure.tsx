import { tierDisclosure, type KeyTier } from "@/lib/ai/key-state";

export function GeminiTierDisclosure({ tier }: { tier: KeyTier }) {
  const copy = tierDisclosure(tier);
  if (!copy) return null;
  return (
    <p
      role="note"
      className="rounded-field border border-info/30 bg-info/5 px-3 py-2 text-sm leading-relaxed text-text-secondary dark:bg-info/10"
    >
      {copy}
    </p>
  );
}
