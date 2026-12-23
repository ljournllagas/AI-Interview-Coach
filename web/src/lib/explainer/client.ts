import { apiFetch } from "@/lib/api/client";

import type {
  ExplainerCitation,
  ExplainerMode,
  ExplainerResult,
  ReportExplainerItem,
} from "./types";

const maxCitations = 4;

function invalidResponse(): Error {
  return new Error("Invalid explainer response.");
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

function normalizeResponse(payload: unknown, mode: ExplainerMode): ExplainerResult {
  if (!isRecord(payload) || payload.mode !== mode) {
    throw invalidResponse();
  }

  if (typeof payload.explanation !== "string" || payload.explanation.trim().length === 0) {
    throw invalidResponse();
  }

  if (!Array.isArray(payload.citations)) {
    throw invalidResponse();
  }

  const citations: ExplainerCitation[] = [];
  for (const entry of payload.citations) {
    if (!isRecord(entry)) {
      continue;
    }

    const { kind, sourceId, label } = entry;
    if (typeof kind !== "string" || typeof sourceId !== "string" || typeof label !== "string") {
      continue;
    }

    const trimmedKind = kind.trim();
    const trimmedSourceId = sourceId.trim();
    const trimmedLabel = label.trim();
    if (trimmedKind.length === 0 || trimmedSourceId.length === 0 || trimmedLabel.length === 0) {
      continue;
    }

    citations.push({ kind: trimmedKind, sourceId: trimmedSourceId, label: trimmedLabel });
    if (citations.length === maxCitations) {
      break;
    }
  }

  if (citations.length === 0) {
    throw invalidResponse();
  }

  return {
    mode,
    explanation: payload.explanation.trim(),
    citations,
  };
}

async function requestExplainer(
  url: string,
  mode: ExplainerMode,
  body: Record<string, unknown>,
): Promise<ExplainerResult> {
  const payload = await apiFetch<unknown>(url, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body),
  });
  return normalizeResponse(payload, mode);
}

export function requestStudyLessonExplainer(
  lessonId: string,
  mode: ExplainerMode,
  sectionIndex: number | null,
): Promise<ExplainerResult> {
  const body = sectionIndex === null ? { mode } : { mode, sectionIndex };
  return requestExplainer(
    `/api/v1/explainer/study-lessons/${encodeURIComponent(lessonId)}`,
    mode,
    body,
  );
}

export function requestStudyReferenceExplainer(
  referenceId: string,
  mode: ExplainerMode,
): Promise<ExplainerResult> {
  return requestExplainer(
    `/api/v1/explainer/study-reference-docs/${encodeURIComponent(referenceId)}`,
    mode,
    { mode },
  );
}

export function requestPrepBankExplainer(
  profileKey: string,
  questionId: string,
  mode: ExplainerMode,
): Promise<ExplainerResult> {
  return requestExplainer(
    `/api/v1/explainer/prep-bank/${encodeURIComponent(profileKey)}/${encodeURIComponent(questionId)}`,
    mode,
    { mode },
  );
}

export function requestReportItemExplainer(
  interviewId: string,
  mode: ExplainerMode,
  item: ReportExplainerItem,
): Promise<ExplainerResult> {
  return requestExplainer(
    `/api/v1/explainer/interviews/${encodeURIComponent(interviewId)}/report-items`,
    mode,
    { mode, ...item },
  );
}
