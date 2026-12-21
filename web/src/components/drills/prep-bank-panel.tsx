"use client";

import { ExternalLink, Lightbulb } from "lucide-react";
import { useEffect, useRef, useState } from "react";

import { MarkdownView } from "@/components/markdown/markdown-view";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader } from "@/components/ui/card";
import { StatusPill } from "@/components/ui/status-pill";
import type { PrepBank } from "@/lib/prep-bank/types";
import { cn } from "@/lib/utils";

const levelFilters = ["all", "junior", "mid", "senior"] as const;
type LevelFilter = (typeof levelFilters)[number];

function levelLabel(level: string): string {
  const normalized = level.toLowerCase();
  if (normalized === "junior" || normalized === "mid" || normalized === "senior") {
    return normalized[0].toUpperCase() + normalized.slice(1);
  }
  return level;
}

function resolveInitialPrefill(
  bank: PrepBank,
  competencyKey: string | null,
  questionId: string | null,
): { competency: string; selectedId: string | null } {
  const competencyKeys = bank.items.map((item) => item.competencyKey);
  const competency = competencyKey && competencyKeys.includes(competencyKey) ? competencyKey : "all";
  const matching = bank.items.filter(
    (item) => competency === "all" || item.competencyKey === competency,
  );
  const selectedId =
    questionId && matching.some((item) => item.id === questionId) ? questionId : null;
  return { competency, selectedId };
}

export function PrepBankPanel({
  profileName,
  bank,
  loading,
  error,
  onRetry,
  initialCompetencyKey = null,
  initialQuestionId = null,
  onInitialPrefillApplied,
}: {
  profileName: string;
  bank: PrepBank | null;
  loading: boolean;
  error: string | null;
  onRetry: () => void;
  initialCompetencyKey?: string | null;
  initialQuestionId?: string | null;
  onInitialPrefillApplied?: () => void;
}) {
  const initialPending =
    initialCompetencyKey || initialQuestionId
      ? { competencyKey: initialCompetencyKey, questionId: initialQuestionId }
      : null;
  const initialResolved =
    bank && initialPending
      ? resolveInitialPrefill(bank, initialPending.competencyKey, initialPending.questionId)
      : null;
  const [levelFilter, setLevelFilter] = useState<LevelFilter>("all");
  const [competencyFilter, setCompetencyFilter] = useState(initialResolved?.competency ?? "all");
  const [selectedId, setSelectedId] = useState<string | null>(initialResolved?.selectedId ?? null);
  const [revealedId, setRevealedId] = useState<string | null>(null);
  const [pendingPrefill, setPendingPrefill] = useState(
    initialResolved || !initialPending ? null : initialPending,
  );
  const [mountPrefillResolved] = useState(initialResolved !== null);
  const notifiedMountPrefill = useRef(false);

  const items = bank?.items ?? [];

  useEffect(() => {
    if (!mountPrefillResolved || notifiedMountPrefill.current) return;
    notifiedMountPrefill.current = true;
    onInitialPrefillApplied?.();
  }, [mountPrefillResolved, onInitialPrefillApplied]);

  useEffect(() => {
    if (!pendingPrefill || !bank) return;
    let cancelled = false;
    queueMicrotask(() => {
      if (cancelled) return;
      const resolved = resolveInitialPrefill(
        bank,
        pendingPrefill.competencyKey,
        pendingPrefill.questionId,
      );
      setLevelFilter("all");
      setCompetencyFilter(resolved.competency);
      setSelectedId(resolved.selectedId);
      setRevealedId(null);
      setPendingPrefill(null);
      onInitialPrefillApplied?.();
    });

    return () => {
      cancelled = true;
    };
  }, [bank, pendingPrefill, onInitialPrefillApplied]);
  const competencyOptions = items.reduce<{ key: string; displayName: string }[]>((options, item) => {
    if (!options.some((option) => option.key === item.competencyKey)) {
      options.push({
        key: item.competencyKey,
        displayName: item.competencyDisplayName || item.competencyKey,
      });
    }
    return options;
  }, []);
  const filteredItems = items.filter(
    (item) =>
      (levelFilter === "all" || item.level === levelFilter) &&
      (competencyFilter === "all" || item.competencyKey === competencyFilter),
  );
  const filteredIndex = selectedId ? filteredItems.findIndex((item) => item.id === selectedId) : -1;
  const selected = filteredIndex >= 0 ? filteredItems[filteredIndex] : (filteredItems[0] ?? null);
  const revealed = selected !== null && revealedId === selected.id;

  return (
    <section
      id="prep-bank"
      aria-label="Interview Prep Bank"
      className="flex scroll-mt-32 flex-col gap-4 border-t border-border pt-5"
    >
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div className="flex flex-col gap-1">
          <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
            Source-validated questions
          </p>
          <h2 className="font-heading text-xl leading-snug font-semibold tracking-[-0.03em] text-text-primary sm:text-2xl">
            Interview Prep Bank for {profileName}
          </h2>
          <p className="text-sm leading-relaxed text-text-secondary">
            {loading
              ? "Loading prep questions for this Career Profile."
              : error
                ? "The prep bank could not be loaded for this Career Profile."
                : bank && items.length > 0
                  ? `${items.length} questions across ${competencyOptions.length} competencies and junior, mid and senior levels. Reveal the model answer, rubric signal and source for each question.`
                  : "No prep questions are available for this Career Profile yet."}
          </p>
        </div>

        {bank && items.length > 0 && (
          <div
            role="group"
            aria-label="Filter prep questions by level"
            className="flex flex-wrap items-center gap-2"
          >
            {levelFilters.map((level) => {
              const count =
                level === "all" ? items.length : items.filter((item) => item.level === level).length;
              const active = levelFilter === level;
              return (
                <button
                  key={level}
                  type="button"
                  aria-pressed={active}
                  onClick={() => {
                    setLevelFilter(level);
                    setSelectedId(null);
                    setRevealedId(null);
                  }}
                  className={cn(
                    "inline-flex min-h-11 items-center gap-1 rounded-full border px-3.5 py-1.5 text-xs font-medium transition-colors outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background",
                    active
                      ? "border-primary bg-primary-subtle text-primary shadow-[inset_0_0_0_1px_var(--color-primary)]"
                      : "border-border bg-background/40 text-text-secondary hover:border-border-strong hover:text-text-primary",
                  )}
                >
                  {level === "all" ? "All levels" : levelLabel(level)} ({count})
                </button>
              );
            })}
          </div>
        )}
      </div>

      {error && !bank ? (
        <Card>
          <CardContent className="flex flex-col items-start gap-3 pt-5">
            <p role="alert" className="text-sm text-danger">
              {error}
            </p>
            <Button type="button" variant="outline" onClick={onRetry}>
              Retry prep bank
            </Button>
          </CardContent>
        </Card>
      ) : loading && !bank ? (
        <Card>
          <CardContent className="pt-5">
            <p aria-busy="true" className="text-sm text-text-secondary">
              Loading prep questions...
            </p>
          </CardContent>
        </Card>
      ) : bank && items.length > 0 ? (
        <>
          <div className="flex flex-col gap-1.5 sm:max-w-sm">
            <label
              htmlFor={`prep-competency-${bank.profileKey}`}
              className="text-sm font-medium text-text-primary"
            >
              Competency
            </label>
            <select
              id={`prep-competency-${bank.profileKey}`}
              value={competencyFilter}
              onChange={(event) => {
                setCompetencyFilter(event.target.value);
                setSelectedId(null);
                setRevealedId(null);
              }}
              className="field-input min-h-11 text-sm"
            >
              <option value="all">All competencies ({competencyOptions.length})</option>
              {competencyOptions.map((option) => (
                <option key={option.key} value={option.key}>
                  {option.displayName}
                </option>
              ))}
            </select>
          </div>

          <p className="text-sm text-text-secondary">
            Showing {filteredItems.length} of {items.length} questions for {profileName}.
          </p>

          {selected ? (
            <div className="grid gap-5 xl:grid-cols-[22rem_minmax(0,1fr)] xl:items-start">
              <aside
                aria-label="Prep question list"
                className="flex max-h-80 min-w-0 flex-col gap-2 overflow-y-auto pr-1 xl:sticky xl:top-24 xl:max-h-[44rem]"
              >
                <ol className="flex flex-col gap-2">
                  {filteredItems.map((item, index) => {
                    const current = item.id === selected.id;
                    return (
                      <li key={item.id}>
                        <button
                          type="button"
                          aria-pressed={current}
                          onClick={() => {
                            setSelectedId(item.id);
                            setRevealedId(null);
                          }}
                          className={cn(
                            "flex min-h-11 w-full flex-col gap-1.5 rounded-tile border p-3 text-left transition-colors outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background",
                            current
                              ? "border-primary bg-primary-subtle shadow-[inset_0_0_0_1px_var(--color-primary)]"
                              : "border-border bg-surface hover:border-border-strong hover:bg-background",
                          )}
                        >
                          <span className="flex items-start justify-between gap-2">
                            <span className="line-clamp-2 text-sm leading-snug font-medium text-text-primary">
                              {index + 1}. {item.question}
                            </span>
                          </span>
                          <span className="flex flex-wrap items-center gap-2">
                            <StatusPill tone="neutral">{levelLabel(item.level)}</StatusPill>
                            <span className="text-xs leading-relaxed text-text-secondary">
                              {item.competencyDisplayName || item.competencyKey}
                            </span>
                          </span>
                        </button>
                      </li>
                    );
                  })}
                </ol>
              </aside>

              <Card className="min-w-0">
                <CardHeader>
                  <div className="flex flex-wrap items-center gap-2">
                    <StatusPill tone="neutral">{levelLabel(selected.level)}</StatusPill>
                    <span className="text-xs text-text-secondary">
                      {selected.competencyDisplayName || selected.competencyKey}
                    </span>
                  </div>
                </CardHeader>
                <CardContent className="flex min-w-0 flex-col gap-4">
                  <div className="rounded-tile border border-border bg-background/50 p-4">
                    <p className="text-xs font-semibold tracking-[0.12em] text-text-muted uppercase">
                      Interview question
                    </p>
                    <h3 className="mt-1.5 font-heading text-lg leading-relaxed font-semibold tracking-[-0.02em] text-text-primary sm:text-xl">
                      {selected.question}
                    </h3>
                    {!revealed && (
                      <p className="mt-3 text-sm leading-relaxed text-text-secondary">
                        Draft your answer out loud or in notes before revealing the model answer and
                        rubric signal.
                      </p>
                    )}
                  </div>

                  {!revealed ? (
                    <div>
                      <Button
                        type="button"
                        variant="outline"
                        onClick={() => setRevealedId(selected.id)}
                      >
                        <Lightbulb aria-hidden />
                        Reveal model answer
                      </Button>
                    </div>
                  ) : (
                    <div className="flex flex-col gap-4">
                      <section
                        aria-label="Model answer"
                        className="flex flex-col gap-1.5 rounded-tile border border-primary/20 bg-primary-subtle/50 p-3.5"
                      >
                        <h4 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
                          Model answer
                        </h4>
                        <MarkdownView markdown={selected.modelAnswer} />
                      </section>

                      <section
                        aria-label="Rubric signal"
                        className="flex flex-col gap-1.5 rounded-tile border border-border bg-surface p-3.5"
                      >
                        <h4 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
                          Rubric signal
                        </h4>
                        <p className="text-sm leading-relaxed text-text-secondary">
                          {selected.rubricSignal}
                        </p>
                      </section>

                      <section
                        aria-label="Source"
                        className="flex flex-col gap-1.5 border-t border-border pt-4"
                      >
                        <h4 className="font-heading text-base font-semibold tracking-[-0.02em] text-text-primary">
                          Source
                        </h4>
                        <a
                          href={selected.source.url}
                          target="_blank"
                          rel="noopener noreferrer"
                          className="inline-flex min-h-11 items-center gap-1.5 text-sm font-medium text-primary underline-offset-4 hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
                        >
                          {selected.source.title}
                          <ExternalLink aria-hidden className="size-4 shrink-0" />
                          <span className="sr-only"> (opens in a new tab)</span>
                        </a>
                        <p className="text-xs text-text-muted">{selected.source.publisher}</p>
                      </section>

                      <div>
                        <Button
                          type="button"
                          variant="outline"
                          onClick={() => setRevealedId(null)}
                        >
                          Hide answer
                        </Button>
                      </div>
                    </div>
                  )}
                </CardContent>
              </Card>
            </div>
          ) : (
            <Card>
              <CardContent className="pt-5">
                <p className="text-sm text-text-secondary">
                  No prep questions match these filters. Choose another level or competency.
                </p>
              </CardContent>
            </Card>
          )}
        </>
      ) : (
        <Card>
          <CardContent className="pt-5">
            <p className="text-sm text-text-secondary">
              No prep questions are published for {profileName} yet.
            </p>
          </CardContent>
        </Card>
      )}
    </section>
  );
}
