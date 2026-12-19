"use client";

import { useState } from "react";

import { Button } from "@/components/ui/button";
import { apiFetch, invalidateBootstrap } from "@/lib/api/client";
import { userMessage } from "@/lib/api/errors";

export type SelectedProfileRow = {
  profileKey: string;
  displayName: string;
  description: string;
  isPrimary: boolean;
  selectedAt: string;
};

export type ProfileOption = { key: string; displayName: string; description: string };

export function CareerProfilesSection({
  initialProfiles,
  allProfiles,
}: {
  initialProfiles: SelectedProfileRow[];
  allProfiles: ProfileOption[];
}) {
  const [rows, setRows] = useState<SelectedProfileRow[]>(initialProfiles);
  const [toAdd, setToAdd] = useState("");
  const [busy, setBusy] = useState(false);
  const [status, setStatus] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const save = async (next: SelectedProfileRow[], primaryKey?: string) => {
    setBusy(true);
    setStatus(null);
    setError(null);
    try {
      const primary = primaryKey ?? next.find((row) => row.isPrimary)?.profileKey ?? next[0]?.profileKey ?? "";
      const response = await apiFetch<{ profiles: SelectedProfileRow[] }>("/api/v1/career-profile-selections", {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          profileKeys: next.map((row) => row.profileKey),
          primaryProfileKey: primary,
        }),
      });
      setRows(response.profiles);
      invalidateBootstrap();
      setStatus("Saved");
    } catch (caught) {
      setError(userMessage(caught, "Couldn't save Career Profiles. Try again."));
    } finally {
      setBusy(false);
    }
  };

  const add = () => {
    const option = allProfiles.find((profile) => profile.key === toAdd);
    if (!option || rows.some((row) => row.profileKey === option.key)) return;
    const next = [
      ...rows,
      {
        profileKey: option.key,
        displayName: option.displayName,
        description: option.description,
        isPrimary: rows.length === 0,
        selectedAt: new Date().toISOString(),
      },
    ];
    setToAdd("");
    void save(next);
  };

  const remove = (key: string) => {
    if (rows.length <= 1) return;
    const next = rows.filter((row) => row.profileKey !== key);
    if (!next.some((row) => row.isPrimary)) next[0] = { ...next[0], isPrimary: true };
    void save(next);
  };

  const makePrimary = (key: string) => {
    const next = rows.map((row) => ({ ...row, isPrimary: row.profileKey === key }));
    void save(next, key);
  };

  const available = allProfiles.filter((profile) => !rows.some((row) => row.profileKey === profile.key));

  return (
    <div className="flex flex-col gap-3">
      <ul className="flex flex-col gap-2">
        {rows.map((row) => (
          <li key={row.profileKey} className="flex flex-wrap items-center justify-between gap-2 rounded-field border border-border px-3 py-2">
            <span className="text-sm text-text-primary">
              {row.displayName} {row.isPrimary && <span className="ml-1 rounded-full bg-primary-subtle px-2 py-0.5 text-xs text-primary">Primary</span>}
            </span>
            <span className="flex gap-2">
              {!row.isPrimary && (
                <Button variant="outline" disabled={busy} onClick={() => makePrimary(row.profileKey)}>Make primary</Button>
              )}
              <Button variant="outline" disabled={busy || rows.length <= 1} onClick={() => remove(row.profileKey)}>Remove</Button>
            </span>
          </li>
        ))}
      </ul>
      <div className="flex flex-wrap items-center gap-2">
        <select aria-label="Add a Career Profile" className="field-input max-w-xs" value={toAdd} onChange={(event) => setToAdd(event.target.value)}>
          <option value="">Choose a profile to add</option>
          {available.map((profile) => (
            <option key={profile.key} value={profile.key}>{profile.displayName}</option>
          ))}
        </select>
        <Button variant="outline" disabled={busy || toAdd === ""} onClick={add}>Add profile</Button>
      </div>
      {status && <p role="status" className="text-sm text-success">{status}</p>}
      {error && <p role="alert" className="text-sm text-danger">{error}</p>}
    </div>
  );
}
