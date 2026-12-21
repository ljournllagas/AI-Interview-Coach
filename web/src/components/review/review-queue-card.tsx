"use client";

import { ArrowRight } from "lucide-react";
import Link from "next/link";
import { useEffect, useRef, useState } from "react";

import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { apiFetch } from "@/lib/api/client";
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

  return (
    <Card>
      <CardHeader>
        <CardTitle>Due for review</CardTitle>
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
            <ul className="flex flex-col gap-2">
              {items.slice(0, 3).map((item) => (
                <li key={`${item.source}:${item.itemKey}`} className="flex flex-col gap-0.5">
                  <span className="text-sm font-medium text-text-primary">{item.title}</span>
                  <span className="text-xs text-text-muted">{reviewSourceLabel(item.source)}</span>
                </li>
              ))}
            </ul>
            <Link
              href="/review"
              className="tap-link inline-flex min-h-11 items-center gap-1 text-sm font-medium text-primary hover:underline"
            >
              {"Open today's review"}
              <ArrowRight aria-hidden className="size-4" />
            </Link>
          </>
        )}
      </CardContent>
    </Card>
  );
}
