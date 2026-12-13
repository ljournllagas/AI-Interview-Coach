"use client";

import { Upload } from "lucide-react";
import { useRouter } from "next/navigation";
import { useState } from "react";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { sha256Hex } from "@/lib/documents/sha256";
import type { ResumeDetail } from "@/lib/documents/types";
import { cn } from "@/lib/utils";

const PDF = "application/pdf";
const DOCX = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
const MAX_BYTES = 5_242_880;

type UploadIntent = {
  uploadId: string;
  uploadUrl: string;
  requiredHeaders: Record<string, string>;
};

class UploadFailed extends Error {}

function expectedType(fileName: string): string | null {
  const lower = fileName.toLowerCase();
  if (lower.endsWith(".pdf")) return PDF;
  if (lower.endsWith(".docx")) return DOCX;
  return null;
}

function messageFor(caught: unknown): string {
  if (caught instanceof ApiError) {
    const fieldError = Object.values(caught.fieldErrors ?? {}).flat()[0];
    return fieldError ?? caught.message;
  }
  return "Upload failed. Try again.";
}

/** Direct-to-R2 resume upload: intent, PUT with the presigned URL, then completion (R22). */
export function UploadResume({
  label,
  resumeId,
  emphasis = false,
}: {
  label: string;
  resumeId?: string;
  emphasis?: boolean;
}) {
  const router = useRouter();
  const [busy, setBusy] = useState<"uploading" | "analysing" | null>(null);
  const [error, setError] = useState<string | null>(null);

  const upload = async (file: File) => {
    const type = expectedType(file.name);
    if (!type || file.type !== type) {
      setError("Upload a PDF or DOCX file.");
      return;
    }
    if (file.size < 1 || file.size > MAX_BYTES) {
      setError("Files can be at most 5 MB.");
      return;
    }

    setError(null);
    setBusy("uploading");

    try {
      const intent = await apiFetch<UploadIntent>("/api/v1/resumes/upload-intents", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          fileName: file.name,
          contentType: file.type,
          sizeBytes: file.size,
          sha256: await sha256Hex(file),
          resumeId,
        }),
      });

      let response: Response;
      try {
        response = await fetch(intent.uploadUrl, {
          method: "PUT",
          headers: intent.requiredHeaders,
          body: file,
        });
      } catch {
        throw new UploadFailed();
      }
      if (!response.ok) throw new UploadFailed();

      setBusy("analysing");
      const detail = await apiFetch<ResumeDetail>("/api/v1/resumes/complete-upload", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ uploadId: intent.uploadId }),
      });
      router.push(`/resumes/${detail.id}`);
    } catch (caught) {
      setError(caught instanceof UploadFailed ? "Upload failed. Try again." : messageFor(caught));
    } finally {
      setBusy(null);
    }
  };

  return (
    <div className="flex flex-col gap-1">
      <label
        className={cn(
          "inline-flex h-11 cursor-pointer items-center justify-center gap-2 whitespace-nowrap rounded-[var(--radius-control)] px-3 text-sm font-medium transition-colors focus-within:ring-2 focus-within:ring-[var(--color-focus-ring)] focus-within:ring-offset-2 has-disabled:cursor-not-allowed has-disabled:opacity-60",
          emphasis
            ? "bg-primary text-primary-foreground hover:bg-primary-hover dark:[background-image:linear-gradient(100deg,var(--palette-mint-400),var(--palette-cyan-400))] dark:text-[var(--palette-neutral-950)] dark:hover:brightness-110"
            : "border border-border bg-surface text-text-primary hover:border-border-strong hover:bg-primary-subtle",
        )}
      >
        <Upload aria-hidden className="size-4" />
        {label}
        <input
          type="file"
          accept=".pdf,.docx"
          aria-label={label}
          disabled={busy !== null}
          onChange={(event) => {
            const file = event.target.files?.[0];
            // Clear it so retrying the same file fires change again.
            event.target.value = "";
            if (file) void upload(file);
          }}
          className="sr-only"
        />
      </label>
      {busy && (
        <p role="status" className="text-xs text-text-secondary">
          {busy === "uploading" ? "Uploading…" : "Analysing…"}
        </p>
      )}
      {error && (
        <p role="alert" className="text-xs text-danger">
          {error}
        </p>
      )}
    </div>
  );
}

