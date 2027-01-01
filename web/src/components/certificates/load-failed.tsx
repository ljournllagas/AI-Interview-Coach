"use client";

import { useRouter } from "next/navigation";

import { Button } from "@/components/ui/button";

export function LoadFailed({ text }: { text: string }) {
  const router = useRouter();

  return (
    <div className="flex flex-col items-start gap-2">
      <p role="alert" className="text-sm text-danger">
        {text}
      </p>
      <Button type="button" variant="outline" onClick={() => router.refresh()}>
        Try again
      </Button>
    </div>
  );
}
