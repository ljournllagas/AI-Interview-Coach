"use client";

import Link from "next/link";
import { useState } from "react";

import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";
import type { LearningPlanView } from "@/lib/progress/types";

/** Saves the server's top suggested priorities from the Learning Map into the persisted plan. */
export function SaveLearningPlanButton({ careerProfileKey }: { careerProfileKey: string }) {
  const [saving, setSaving] = useState(false);
  const [saved, setSaved] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const save = async () => {
    setError(null);
    setSaving(true);
    try {
      await apiFetch<LearningPlanView>(
        `/api/v1/learning-plan/sync?careerProfileKey=${encodeURIComponent(careerProfileKey)}`,
        { method: "POST" },
      );
      setSaved(true);
    } catch (caught) {
      setError(userMessage(caught, "Couldn't save the learning plan. Try again."));
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="flex flex-col gap-2">
      {error && (
        <p
          role="alert"
          className="rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger"
        >
          {error}
        </p>
      )}
      {saved ? (
        <p role="status" className="text-sm text-text-secondary">
          Saved to your learning plan.{" "}
          <Link
            href={`/progress?profile=${encodeURIComponent(careerProfileKey)}`}
            className="tap-link inline-flex min-h-11 items-center font-medium text-primary hover:underline"
          >
            Open learning plan
          </Link>
        </p>
      ) : (
        <div>
          <Button
            type="button"
            variant="outline"
            size="sm"
            disabled={saving}
            onClick={() => void save()}
          >
            {saving ? "Saving…" : "Save suggested priorities"}
          </Button>
        </div>
      )}
    </div>
  );
}
