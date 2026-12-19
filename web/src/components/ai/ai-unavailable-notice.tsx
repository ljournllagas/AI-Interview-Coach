"use client";

import Link from "next/link";

import { useAiAccess } from "@/components/ai/ai-access-provider";
import { GeminiTierDisclosure } from "@/components/ai/gemini-tier-disclosure";
import { addKeyHref, keyUnavailableMessage } from "@/lib/ai/key-state";

export function AiUnavailableNotice({
  feature,
  fromOnboarding = false,
}: {
  feature?: string;
  fromOnboarding?: boolean;
}) {
  const { aiAccess } = useAiAccess();
  if (aiAccess.aiAvailable) return null;
  const canAddKey =
    aiAccess.keyState === "missing" ||
    aiAccess.keyState === "revoked" ||
    aiAccess.keyState === "invalid";
  return (
    <div
      role="status"
      data-feature={feature}
      className="flex flex-col gap-2 rounded-field border border-warning/30 bg-warning/5 px-3 py-2 text-sm text-text-secondary"
    >
      <p>{keyUnavailableMessage(aiAccess.keyState, aiAccess.limitedMode, aiAccess.keySource)}</p>
      {canAddKey && (
        <Link
          href={addKeyHref(fromOnboarding)}
          className="w-fit font-medium text-primary underline-offset-2 hover:underline"
        >
          Add API key
        </Link>
      )}
    </div>
  );
}

export function AiTierNotice() {
  const { aiAccess } = useAiAccess();
  if (!aiAccess.aiAvailable) return null;
  return <GeminiTierDisclosure tier={aiAccess.tier} />;
}
