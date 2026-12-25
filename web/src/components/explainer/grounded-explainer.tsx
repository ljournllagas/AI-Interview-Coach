"use client";

import { useEffect, useId, useRef, useState } from "react";

import { useAiAccess } from "@/components/ai/ai-access-provider";
import { AiUnavailableNotice } from "@/components/ai/ai-unavailable-notice";
import { Button } from "@/components/ui/button";
import { aiErrorMessage, isKeyStateError } from "@/lib/api/ai-errors";
import { ApiError } from "@/lib/api/errors";
import {
  explainerModes,
  type ExplainerMode,
  type ExplainerResult,
  type ExplainerSection,
} from "@/lib/explainer/types";

export type GroundedExplainerRequest = {
  mode: ExplainerMode;
  sectionIndex: number | null;
};

function describeError(caught: unknown): string {
  if (caught instanceof ApiError) {
    if (
      caught.code === "STUDY_LESSON_NOT_FOUND" ||
      caught.code === "STUDY_REFERENCE_DOC_NOT_FOUND"
    ) {
      return "This content is no longer available for an explanation.";
    }

    if (
      caught.code === "CAREER_PROFILE_NOT_FOUND" ||
      (Array.isArray(caught.fieldErrors?.questionId) && caught.fieldErrors.questionId.length > 0)
    ) {
      return "This Prep Bank question is no longer available for an explanation.";
    }

    if (
      caught.code === "INTERVIEW_NOT_FOUND" ||
      caught.code === "REPORT_NOT_FOUND" ||
      (["itemKind", "dimensionKey", "turnId", "itemIndex"] as const).some((field) => {
        const errors = caught.fieldErrors?.[field];
        return Array.isArray(errors) && errors.length > 0;
      })
    ) {
      return "This report item is no longer available for an explanation.";
    }
  }

  return aiErrorMessage(caught, "Couldn't explain this content. Try again.");
}

export function GroundedExplainer({
  sourceLabel,
  sections,
  request,
}: {
  sourceLabel: string;
  sections?: ExplainerSection[];
  request: (input: GroundedExplainerRequest) => Promise<ExplainerResult>;
}) {
  const { aiAccess, refreshAiAccess } = useAiAccess();
  const [sectionIndex, setSectionIndex] = useState<number | null>(null);
  const [pendingMode, setPendingMode] = useState<ExplainerMode | null>(null);
  const [result, setResult] = useState<ExplainerResult | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [lastRequest, setLastRequest] = useState<GroundedExplainerRequest | null>(null);
  const mountedRef = useRef(true);
  const epochRef = useRef(0);
  const inFlightRef = useRef(false);
  const helperId = useId();
  const sectionSelectId = useId();

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
    };
  }, []);

  const start = async (next: GroundedExplainerRequest) => {
    if (inFlightRef.current) {
      return;
    }

    inFlightRef.current = true;
    const epoch = ++epochRef.current;
    setPendingMode(next.mode);
    setError(null);
    setResult(null);
    setLastRequest(next);

    try {
      const response = await request(next);
      if (!mountedRef.current || epochRef.current !== epoch) {
        return;
      }

      inFlightRef.current = false;
      setResult(response);
      setPendingMode(null);
    } catch (caught) {
      if (!mountedRef.current || epochRef.current !== epoch) {
        return;
      }

      inFlightRef.current = false;
      setPendingMode(null);
      setError(describeError(caught));
      if (
        isKeyStateError(caught) ||
        (caught instanceof ApiError && caught.code === "CONSENT_REQUIRED")
      ) {
        void refreshAiAccess();
      }
    }
  };

  const dismiss = () => {
    epochRef.current += 1;
    inFlightRef.current = false;
    setResult(null);
    setError(null);
    setLastRequest(null);
    setPendingMode(null);
  };

  const changeSection = (value: string) => {
    setSectionIndex(value === "" ? null : Number(value));
    setResult(null);
    setError(null);
    epochRef.current += 1;
  };

  return (
    <section
      aria-label="Explain this"
      className="flex min-w-0 flex-col gap-3 rounded-tile border border-border bg-surface p-4"
    >
      <p className="text-sm font-semibold text-text-primary">Explain this</p>
      <p id={helperId} className="max-w-[60ch] text-sm leading-relaxed text-text-muted">
        Uses your Gemini API key and monthly AI budget. The selected content and your chosen explanation type are sent to Gemini only when you choose one. Explanations are not saved.
      </p>
      {!aiAccess.aiAvailable && (
        <AiUnavailableNotice feature="explainer" actionVariant="outline" compact />
      )}
      {sections && sections.length > 1 && (
        <div className="flex flex-col gap-1.5">
          <label htmlFor={sectionSelectId} className="text-sm font-medium text-text-primary">
            Lesson section
          </label>
          <select
            id={sectionSelectId}
            value={sectionIndex === null ? "" : String(sectionIndex)}
            onChange={(event) => changeSection(event.target.value)}
            disabled={pendingMode !== null}
            className="field-input min-h-11 text-sm"
          >
            <option value="">Whole lesson</option>
            {sections.map((section) => (
              <option key={section.index} value={String(section.index)}>
                {section.label}
              </option>
            ))}
          </select>
        </div>
      )}
      <div className="flex flex-wrap items-center gap-2">
        {explainerModes.map(({ mode, label }) => (
          <Button
            key={mode}
            type="button"
            variant="outline"
            className="min-h-11"
            aria-label={`${label} for ${sourceLabel}`}
            aria-describedby={helperId}
            aria-busy={pendingMode === mode || undefined}
            disabled={pendingMode !== null || !aiAccess.aiAvailable}
            onClick={() => void start({ mode, sectionIndex })}
          >
            {label}
          </Button>
        ))}
      </div>
      {pendingMode !== null && (
        <p role="status" className="text-sm text-text-muted">
          Explaining this content.
        </p>
      )}
      {error !== null && (
        <div className="flex flex-col gap-2">
          <p role="alert" className="text-sm text-danger">
            {error}
          </p>
          <div className="flex flex-wrap items-center gap-2">
            <Button
              type="button"
              variant="outline"
              className="min-h-11"
              aria-label={`Retry explanation for ${sourceLabel}`}
              disabled={pendingMode !== null}
              onClick={() => {
                if (lastRequest) {
                  void start(lastRequest);
                }
              }}
            >
              Retry
            </Button>
            <Button
              type="button"
              variant="ghost"
              className="min-h-11"
              aria-label={`Dismiss explanation for ${sourceLabel}`}
              onClick={dismiss}
            >
              Dismiss
            </Button>
          </div>
        </div>
      )}
      {result !== null && (
        <section
          aria-label="Explanation"
          className="flex min-w-0 flex-col gap-2 border-t border-border pt-3"
        >
          <p className="text-sm font-semibold text-text-primary">Explanation</p>
          <p className="text-sm leading-relaxed whitespace-pre-wrap break-words text-text-secondary">
            {result.explanation}
          </p>
          <p className="text-xs font-semibold text-text-muted">Citations</p>
          <ul aria-label={`Citations for ${sourceLabel}`} className="flex flex-wrap gap-2">
            {result.citations.map((citation, index) => (
              <li
                key={`${citation.kind}-${citation.sourceId}-${index}`}
                className="rounded-field border border-border bg-background px-2.5 py-1 text-xs leading-snug text-text-secondary"
              >
                {citation.label}
              </li>
            ))}
          </ul>
          <div>
            <Button
              type="button"
              variant="ghost"
              className="min-h-11"
              aria-label={`Dismiss explanation for ${sourceLabel}`}
              onClick={dismiss}
            >
              Dismiss
            </Button>
          </div>
        </section>
      )}
    </section>
  );
}
