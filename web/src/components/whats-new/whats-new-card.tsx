"use client";

import { X } from "lucide-react";
import Link from "next/link";

import { Button } from "@/components/ui/button";
import { Card, CardAction, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { latestUpdate } from "@/lib/whats-new/updates";

import { useWhatsNew } from "./whats-new-provider";

export function WhatsNewCard() {
  const { unread, markSeen } = useWhatsNew();

  if (!unread) return null;

  return (
    <section aria-label="What's new">
      <Card>
        <CardHeader>
          <CardTitle>{latestUpdate.title}</CardTitle>
          <CardAction>
            <Button
              type="button"
              variant="ghost"
              size="icon"
              aria-label="Dismiss update"
              className="-mt-2.5 -mr-2.5"
              onClick={() => {
                markSeen();
                // The button is about to go, and focus must not fall back to the body.
                document.getElementById("main-content")?.focus();
              }}
            >
              <X aria-hidden />
            </Button>
          </CardAction>
        </CardHeader>
        <CardContent className="flex flex-col items-start gap-1">
          <p className="max-w-2xl leading-relaxed text-text-secondary">{latestUpdate.body}</p>
          <Link
            href="/whats-new"
            className="tap-link inline-flex min-h-11 items-center font-medium text-primary underline-offset-4 hover:underline"
          >
            See all updates
          </Link>
        </CardContent>
      </Card>
    </section>
  );
}
