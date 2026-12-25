"use client";

import { ArrowRight } from "lucide-react";
import Link from "next/link";
import { useEffect, useRef, useState } from "react";

import { Button, LinkButton } from "@/components/ui/button";
import { Card, CardAction, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { apiFetch } from "@/lib/api/client";
import { renderInlineCode } from "@/lib/glossary/inline-code";
import {
  formatReviewBreakdown,
  formatReviewEmptyCopy,
  normalizeReviewQueue,
  reviewSourceLabel,
  type ReviewQueueView,
} from "@/lib/review/types";

export function ReviewQueueCard({ initialQueue }: { initialQueue: ReviewQueueView | null }) {
  const [queue, setQueue] = useState<ReviewQueueView | null>(() =>
    initialQueue ? normalizeReviewQueue(initialQueue) : null,
  );
  const [loading, setLoading] = useState(false);
  const requestRef = useRef(0);
  const mountedRef = useRef(true);

  useEffect(() => {
    mountedRef.current = true;
    return () => {
      mountedRef.current = false;
      requestRef.current += 1;
    };
  }, []);

  const retry = async () => {
    const requestId = ++requestRef.current;
    setLoading(true);
    try {
      const next = await apiFetch<ReviewQueueView>("/api/v1/review");
      if (!mountedRef.current || requestRef.current !== requestId) return;
      setQueue(normalizeReviewQueue(next));
    } catch {
      if (!mountedRef.current || requestRef.current !== requestId) return;
      setQueue(null);
    } finally {
      if (mountedRef.current && requestRef.current === requestId) setLoading(false);
    }
  };

  const items = queue?.items ?? [];
  const showHeaderAction = !loading && queue !== null && items.length > 0;

  return (
    <Card>
      <CardHeader className="flex flex-wrap items-center justify-between gap-2">
        <CardTitle>Due for review</CardTitle>
        {showHeaderAction && (
          <CardAction>
            <LinkButton href="/review" variant="outline" size="sm" className="min-h-11">
              {"Open today's review"}
              <ArrowRight aria-hidden className="size-4" />
            </LinkButton>
          </CardAction>
        )}
      </CardHeader>
      <CardContent className="flex flex-col gap-3">
        {loading ? (
          <p role="status" className="text-sm text-text-secondary">
            {"Loading today's review…"}
          </p>
        ) : queue === null ? (
          <div role="alert" className="flex flex-col items-start gap-3">
            <p className="text-sm text-text-secondary">
              {"Couldn't load today's review. Try again."}
            </p>
            <Button
              type="button"
              variant="outline"
              size="sm"
              className="min-h-11"
              onClick={retry}
            >
              Retry
            </Button>
          </div>
        ) : items.length === 0 ? (
          <p className="text-sm leading-relaxed text-text-secondary">
            {formatReviewEmptyCopy(queue.nextReviewAt)}
          </p>
        ) : (
          <>
            <div className="flex flex-col gap-1">
              <p className="font-medium text-text-primary">{`${queue.totalCount} due today`}</p>
              <p className="text-sm text-text-secondary">{formatReviewBreakdown(queue.counts)}</p>
            </div>
            <ul className="grid grid-cols-1 gap-2 lg:grid-cols-3">
              {items.slice(0, 3).map((item) => (
                <li key={`${item.source}:${item.itemKey}`} className="min-w-0">
                  <Link
                    href="/review"
                    className="flex h-full min-h-11 min-w-0 flex-col justify-center gap-0.5 rounded-field outline-none hover:bg-primary-subtle focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background"
                  >
                    <span className="line-clamp-2 min-w-0 break-words text-sm font-medium text-text-primary">
                      {renderInlineCode(item.title)}
                    </span>
                    <span className="text-xs text-text-muted">{reviewSourceLabel(item.source)}</span>
                  </Link>
                </li>
              ))}
            </ul>
          </>
        )}
      </CardContent>
    </Card>
  );
}
