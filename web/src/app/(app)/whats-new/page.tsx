import Link from "next/link";

import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { PageHeader } from "@/components/ui/page-header";
import { MarkSeen } from "@/components/whats-new/mark-seen";
import { formatManilaDate } from "@/lib/dates";
import { updates } from "@/lib/whats-new/updates";

export default function WhatsNewPage() {
  return (
    <div className="flex flex-col gap-6">
      <MarkSeen />
      <PageHeader title="What's new" description="New features and changes, newest first." />
      <div className="flex max-w-3xl flex-col gap-4">
        {updates.map((update) => (
          <article key={update.id}>
            <Card>
              <CardHeader>
                <time dateTime={update.publishedAt} className="text-sm text-text-muted">
                  {formatManilaDate(update.publishedAt)}
                </time>
                <CardTitle>{update.title}</CardTitle>
              </CardHeader>
              <CardContent className="flex flex-col items-start gap-1">
                <p className="max-w-lg leading-relaxed text-text-secondary">{update.body}</p>
                {update.link && (
                  <Link
                    href={update.link.href}
                    className="tap-link inline-flex min-h-11 items-center font-medium text-primary underline-offset-4 hover:underline"
                  >
                    {update.link.label}
                  </Link>
                )}
              </CardContent>
            </Card>
          </article>
        ))}
      </div>
    </div>
  );
}
