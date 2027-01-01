"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";

import { Button, LinkButton } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { setArrival } from "@/lib/arrival";
import type { CertificateView } from "@/lib/certificates/types";
import { formatManilaDateTime } from "@/lib/dates";
import type { KnowledgeCheckAttemptView, KnowledgeCheckStatusView } from "@/lib/knowledge-check/types";

import { HowEarned } from "./how-earned";
import { NameForm } from "./name-form";

const attemptPath = (id: string) => `/certificates/attempts/${id}`;

function sentence({ state, openAttempt, lastAttempt, nextAttemptAt }: KnowledgeCheckStatusView) {
  const correct = lastAttempt?.correctCount;

  switch (state) {
    case "not_started":
      return "Answer 30 questions. Get 24 right to earn a certificate. You do not need an AI key.";
    case "in_progress":
      return `${openAttempt?.answered ?? 0} of 30 answered.`;
    case "waiting":
      return nextAttemptAt
        ? `You got ${correct} of 30. You can try again after ${formatManilaDateTime(nextAttemptAt)}.`
        : `You got ${correct} of 30.`;
    case "passed":
      return `You passed with ${correct} of 30.`;
    // The list above holds the certificate.
    case "created":
      return null;
  }
}

export function KnowledgeCheckPart({
  profileKey,
  status,
}: {
  profileKey: string;
  status: KnowledgeCheckStatusView;
}) {
  const router = useRouter();
  const [naming, setNaming] = useState(false);
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState(false);
  const { offered, state, openAttempt, lastAttempt, nextAttemptAt } = status;

  if (!offered && !lastAttempt) return null;

  async function start() {
    if (busy) return;
    setBusy(true);
    setFailed(false);
    try {
      const attempt = await apiFetch<KnowledgeCheckAttemptView>(
        `/api/v1/knowledge-checks/${encodeURIComponent(profileKey)}/attempts`,
        { method: "POST" },
      );
      // Stays busy: the attempt page replaces this one.
      router.push(attemptPath(attempt.id));
    } catch (error) {
      setFailed(true);
      setBusy(false);
      // The state changed on the server, for example in another tab.
      if (error instanceof ApiError && error.status === 409) router.refresh();
    }
  }

  async function create(holderName: string) {
    const certificate = await apiFetch<CertificateView>("/api/v1/certificates", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ kind: "knowledge_check", careerProfileKey: profileKey, holderName }),
    });
    const path = `/certificates/${certificate.id}`;
    setArrival(path);
    router.push(path);
  }

  const startLabel =
    state === "not_started"
      ? "Start the Knowledge Check"
      : state === "waiting" && !nextAttemptAt
        ? "Try again"
        : null;
  const text = offered ? sentence(status) : null;

  return (
    <Card>
      <CardHeader>
        <CardTitle>Knowledge Check</CardTitle>
      </CardHeader>
      <CardContent className="flex flex-col items-start gap-3">
        {text && <p className="max-w-prose text-text-secondary">{text}</p>}
        <div className="flex flex-wrap gap-2">
          {offered && startLabel && (
            <Button
              type="button"
              onClick={() => void start()}
              aria-disabled={busy}
              className={busy ? "opacity-50" : undefined}
            >
              {startLabel}
            </Button>
          )}
          {offered && state === "in_progress" && openAttempt && (
            <LinkButton href={attemptPath(openAttempt.id)}>Continue</LinkButton>
          )}
          {offered && state === "passed" && !naming && (
            <Button type="button" onClick={() => setNaming(true)}>
              Create my certificate
            </Button>
          )}
          {lastAttempt && (!offered || state !== "in_progress") && (
            <LinkButton href={attemptPath(lastAttempt.id)} variant="outline">
              See your answers
            </LinkButton>
          )}
        </div>
        {failed && (
          <p role="alert" className="text-sm text-danger">
            Couldn&apos;t start the Knowledge Check. Try again.
          </p>
        )}
        {offered && state === "passed" && naming && (
          <NameForm initialName="" submitLabel="Create my certificate" onSubmit={create} />
        )}
        {offered && <HowEarned kind="knowledge_check" />}
      </CardContent>
    </Card>
  );
}
