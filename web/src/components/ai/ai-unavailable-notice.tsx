"use client";

import { AlertTriangle, ChevronRight, ExternalLink, Info } from "lucide-react";
import Link from "next/link";

import { useAiAccess } from "@/components/ai/ai-access-provider";
import { SampleReportLink } from "@/components/sample-report/sample-report-link";
import { LinkButton } from "@/components/ui/button";
import {
  addKeyHref,
  aiAccessBlockers,
  GEMINI_KEY_URL,
  keyUnavailableMessage,
  tierDisclosure,
  type AiConsentStateValue,
} from "@/lib/ai/key-state";
import type { AiAccess } from "@/lib/api/client";

const consentMessages: Record<Exclude<AiConsentStateValue, "current">, string> = {
  never: "AI features also need your consent. Review the privacy notice and accept it to turn them on.",
  outdated:
    "The AI privacy notice was updated. Review and accept the current notice to use AI features.",
  withdrawn:
    "AI consent was withdrawn. Review and accept the current privacy notice to use AI features again.",
};

const compactConsentMessages: Record<Exclude<AiConsentStateValue, "current">, string> = {
  never: "AI features need your consent.",
  outdated: "The AI privacy notice was updated.",
  withdrawn: "AI consent was withdrawn.",
};

function compactKeyMessage(aiAccess: AiAccess): string {
  if (aiAccess.limitedMode) return "AI features need your own Gemini API key.";
  if (aiAccess.keyState === "invalid") return "Your Gemini API key was rejected by Google.";
  if (aiAccess.keyState === "revoked") return "You revoked your Gemini API key.";
  return "AI features need your own Gemini API key.";
}

/** Canvas-token notice for unavailable AI features; safe on paper surfaces only. */
export function AiAccessNotice({
  aiAccess,
  aiConsentState = "current",
  feature,
  fromOnboarding = false,
  showAction = true,
  actionVariant = "default",
  compact = false,
  id,
}: {
  aiAccess: AiAccess;
  aiConsentState?: AiConsentStateValue;
  feature?: string;
  fromOnboarding?: boolean;
  /** False keeps only the status line and the external key help link. */
  showAction?: boolean;
  /** Outline when the surface already owns a solid primary task action (e.g. Run tests). */
  actionVariant?: "default" | "outline";
  /** One compact row with a short message and a single internal settings link. */
  compact?: boolean;
  id?: string;
}) {
  if (aiAccess.aiAvailable) return null;

  const { needsKey, needsConsent } = aiAccessBlockers(aiAccess, aiConsentState);

  if (compact) {
    const consentOnly = needsConsent && !needsKey;
    const href = consentOnly ? "/settings#privacy" : addKeyHref(fromOnboarding);
    const message = needsKey
      ? compactKeyMessage(aiAccess)
      : compactConsentMessages[
          aiConsentState === "current" ? "never" : aiConsentState
        ];

    return (
      <div
        id={id}
        role="status"
        data-feature={feature}
        className="flex items-start gap-2 rounded-field border border-warning/30 bg-warning/5 px-3 py-1.5 text-sm text-text-secondary"
      >
        <AlertTriangle aria-hidden className="mt-0.5 size-4 shrink-0 text-warning" />
        <p className="min-w-0 flex-1 text-sm leading-relaxed">
          {message}{" "}
          <Link
            href={href}
            className="tap-link font-medium text-primary-hover underline underline-offset-2 hover:text-primary focus-visible:rounded focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--color-focus-ring)]"
          >
            {consentOnly ? "Review AI consent" : "Add Gemini API key"}
          </Link>
          {needsKey && feature === "report" && (
            <>
              {" · "}
              <SampleReportLink
                href="/sample-report?from=key"
                className="inline min-h-0 text-primary-hover underline hover:text-primary"
              />
            </>
          )}
        </p>
      </div>
    );
  }

  const messages: string[] = [];

  if (needsKey) {
    messages.push(keyUnavailableMessage(aiAccess.keyState, aiAccess.limitedMode, aiAccess.keySource));
  }
  if (needsConsent && aiConsentState !== "current") {
    messages.push(consentMessages[aiConsentState]);
  }

  return (
    <div
      id={id}
      role="status"
      data-feature={feature}
      className="flex flex-col gap-3 rounded-tile border border-warning/30 bg-warning/5 p-4 text-sm text-text-secondary"
    >
      <div className="flex items-start gap-2.5">
        <span
          aria-hidden
          className="mt-0.5 grid size-8 shrink-0 place-items-center rounded-field bg-warning/10 text-warning"
        >
          <AlertTriangle className="size-4" />
        </span>
        <div className="flex min-w-0 flex-col gap-1">
          {messages.map((message) => (
            <p key={message} className="leading-relaxed">
              {message}
            </p>
          ))}
        </div>
      </div>
      {(needsKey || (showAction && needsConsent)) && (
        <div className="flex flex-wrap items-center gap-2.5 sm:pl-[2.625rem]">
          {showAction && needsKey && (
            <LinkButton href={addKeyHref(fromOnboarding)} variant={actionVariant}>
              Add Gemini API key
            </LinkButton>
          )}
          {showAction && needsConsent && (
            <LinkButton
              href="/settings#privacy"
              variant={needsKey ? "outline" : actionVariant}
            >
              {needsKey ? "Review AI consent" : "Accept AI consent"}
            </LinkButton>
          )}
          {needsKey && (
            <a
              href={GEMINI_KEY_URL}
              target="_blank"
              rel="noreferrer noopener"
              className="tap-link inline-flex min-h-11 items-center gap-1 text-sm font-medium text-primary-hover underline-offset-2 hover:underline focus-visible:rounded focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[var(--color-focus-ring)]"
            >
              Get a Gemini API key
              <ExternalLink aria-hidden className="size-3.5" />
            </a>
          )}
          {needsKey && (feature === "interview" || feature === "report") && (
            <SampleReportLink href="/sample-report?from=key" className="text-primary-hover" />
          )}
        </div>
      )}
    </div>
  );
}

export function AiUnavailableNotice({
  feature,
  fromOnboarding = false,
  showAction = true,
  actionVariant = "default",
  compact = false,
}: {
  feature?: string;
  fromOnboarding?: boolean;
  showAction?: boolean;
  actionVariant?: "default" | "outline";
  compact?: boolean;
}) {
  const { aiAccess, aiConsentState } = useAiAccess();
  return (
    <AiAccessNotice
      aiAccess={aiAccess}
      aiConsentState={aiConsentState}
      feature={feature}
      fromOnboarding={fromOnboarding}
      showAction={showAction}
      actionVariant={actionVariant}
      compact={compact}
    />
  );
}

/** Compact disclosure so the key-tier explanation stays available without a page banner. */
export function AiTierNotice() {
  const { aiAccess } = useAiAccess();
  if (!aiAccess.aiAvailable) return null;
  const copy = tierDisclosure(aiAccess.tier);
  if (!copy) return null;

  const label =
    aiAccess.tier === "unknown"
      ? "Gemini key billing tier unconfirmed"
      : aiAccess.tier === "free"
        ? "Gemini key is on the free tier"
        : "Gemini key billing tier: paid";

  return (
    <details className="group rounded-field border border-border bg-surface/60 px-3 py-0.5 text-sm text-text-secondary">
      <summary className="inline-flex min-h-11 cursor-pointer list-none items-center gap-2 outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
        <Info aria-hidden className="size-4 shrink-0 text-info" />
        <span className="font-medium text-text-primary">{label}</span>
        <span>Details</span>
        <ChevronRight
          aria-hidden
          className="size-4 transition-transform group-open:rotate-90"
        />
      </summary>
      <p className="pb-2.5 text-sm leading-relaxed text-text-secondary">{copy}</p>
    </details>
  );
}
