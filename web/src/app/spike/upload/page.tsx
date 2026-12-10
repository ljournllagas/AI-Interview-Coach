"use client";

import { useState } from "react";

type ConfirmResult = { exists: boolean; sizeMatches: boolean; hashMatches: boolean };

async function sha256Hex(bytes: ArrayBuffer): Promise<string> {
  const digest = await crypto.subtle.digest("SHA-256", bytes);

  return Array.from(new Uint8Array(digest), (byte) => byte.toString(16).padStart(2, "0")).join("");
}

export default function UploadSpikePage() {
  const [result, setResult] = useState<ConfirmResult | null>(null);
  const [status, setStatus] = useState("");

  async function upload(selected: File) {
    setResult(null);
    setStatus("Hashing and requesting an upload URL...");

    const bytes = await selected.arrayBuffer();
    const sha256 = await sha256Hex(bytes);

    const intentResponse = await fetch("/api/v1/_spike/upload-intent", {
      method: "POST",
      headers: { "content-type": "application/json" },
      body: JSON.stringify({ fileName: selected.name, sizeBytes: selected.size, sha256 }),
    });
    if (!intentResponse.ok) {
      setStatus(`Upload intent failed: ${intentResponse.status}`);
      return;
    }
    const { objectKey, uploadUrl } = (await intentResponse.json()) as {
      objectKey: string;
      uploadUrl: string;
    };

    setStatus("Uploading to R2...");
    const putResponse = await fetch(uploadUrl, { method: "PUT", body: selected });
    if (!putResponse.ok) {
      setStatus(`Upload failed: ${putResponse.status}`);
      return;
    }

    setStatus("Confirming...");
    const confirmResponse = await fetch("/api/v1/_spike/upload-confirm", {
      method: "POST",
      headers: { "content-type": "application/json" },
      body: JSON.stringify({ objectKey, sizeBytes: selected.size, sha256 }),
    });
    if (!confirmResponse.ok) {
      setStatus(`Confirm failed: ${confirmResponse.status}`);
      return;
    }

    setResult((await confirmResponse.json()) as ConfirmResult);
    setStatus("Done.");
  }

  return (
    <main className="p-8 font-mono text-sm">
      <h1 className="mb-4 text-base font-bold">R2 upload spike</h1>
      <input
        type="file"
        onChange={(event) => {
          const selected = event.target.files?.[0] ?? null;
          if (selected) void upload(selected);
        }}
      />
      <p className="mt-4">{status}</p>
      {result && (
        <ul className="mt-2">
          <li>exists: {String(result.exists)}</li>
          <li>sizeMatches: {String(result.sizeMatches)}</li>
          <li>hashMatches: {String(result.hashMatches)}</li>
        </ul>
      )}
    </main>
  );
}
