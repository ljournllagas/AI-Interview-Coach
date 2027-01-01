"use client";

import { useRouter } from "next/navigation";
import { useRef, useState } from "react";

import { DeleteDialog } from "@/components/deletion/delete-dialog";
import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { copyLine } from "@/lib/certificates/texts";
import type { CertificateView } from "@/lib/certificates/types";

import { NameForm } from "./name-form";

export function CertificateActions({ certificate }: { certificate: CertificateView }) {
  const router = useRouter();
  const [renaming, setRenaming] = useState(false);
  const [copy, setCopy] = useState<"copied" | "failed" | null>(null);
  const [saved, setSaved] = useState(false);
  const renameButton = useRef<HTMLButtonElement>(null);
  const path = `/api/v1/certificates/${certificate.id}`;
  const line = copyLine(certificate);

  async function copyForCv() {
    setCopy(null);
    try {
      await navigator.clipboard.writeText(line);
      setCopy("copied");
    } catch {
      setCopy("failed");
    }
  }

  function closeRename() {
    setRenaming(false);
    // The form is going: without this, focus falls to the top of the page.
    // Leave focus alone if the learner moved on during a slow save.
    const active = document.activeElement;
    if (active === document.body || active?.closest("form")) renameButton.current?.focus();
  }

  async function rename(holderName: string) {
    await apiFetch(`${path}/name`, {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ holderName }),
    });
    closeRename();
    setSaved(true);
    router.refresh();
  }

  return (
    <div className="flex flex-col items-start gap-3">
      <div className="flex flex-wrap items-center gap-2">
        <Button type="button" onClick={() => window.print()}>
          Print or save as PDF
        </Button>
        <Button type="button" variant="outline" onClick={() => void copyForCv()}>
          Copy a line for your CV
        </Button>
        <Button
          ref={renameButton}
          type="button"
          variant="outline"
          onClick={() => {
            setSaved(false);
            setCopy(null);
            setRenaming(true);
          }}
        >
          Change name
        </Button>
        <DeleteDialog
          path={path}
          title="Delete this certificate?"
          body={`This removes the certificate, your name on it and its code. Your ${certificate.kind === "knowledge_check" ? "Knowledge Check result stays" : "Coding Lab results stay"}.`}
          onDeleted={() =>
            router.push(`/certificates?profile=${encodeURIComponent(certificate.careerProfileKey)}`)
          }
        />
      </div>
      {copy === "copied" && (
        <p role="status" className="text-sm text-text-secondary">
          Copied.
        </p>
      )}
      {copy === "failed" && (
        <div className="flex flex-col gap-1 text-sm">
          <p role="alert" className="text-danger">
            Couldn&apos;t copy. Copy this line yourself:
          </p>
          <p className="break-words text-text-primary select-all">{line}</p>
        </div>
      )}
      {saved && (
        <p role="status" className="text-sm text-text-secondary">
          Name saved.
        </p>
      )}
      {renaming && (
        <NameForm
          initialName={certificate.holderName}
          submitLabel="Save name"
          onSubmit={rename}
          onCancel={closeRename}
        />
      )}
    </div>
  );
}
