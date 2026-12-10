"use client";

import { useState } from "react";

import { Button } from "@/components/ui/button";
import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";

export type Theme = "light" | "dark" | "system";

const themes: Theme[] = ["light", "dark", "system"];

export function AppearanceForm({ initialTheme }: { initialTheme: Theme }) {
  const [theme, setTheme] = useState<Theme>(initialTheme);
  const [saving, setSaving] = useState(false);
  const [saved, setSaved] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fieldError, setFieldError] = useState<string | null>(null);

  const submit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    setSaving(true);
    setSaved(false);
    setError(null);
    setFieldError(null);

    try {
      const settings = await apiFetch<{ theme: Theme }>("/api/v1/settings", {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ theme }),
      });
      // The server render sets this on the next load; set it here so the change applies now.
      document.documentElement.dataset.theme = settings.theme;
      setSaved(true);
    } catch (caught) {
      if (caught instanceof ApiError && caught.fieldErrors?.theme) {
        setFieldError(caught.fieldErrors.theme[0]);
      } else {
        setError("Couldn't save. Your changes are still here; try again.");
      }
    } finally {
      setSaving(false);
    }
  };

  return (
    <form onSubmit={submit} className="flex flex-col gap-4">
      <div className="flex flex-col gap-2">
        <label htmlFor="theme" className="text-sm font-medium text-text-primary">
          Theme
        </label>
        <select
          id="theme"
          value={theme}
          onChange={(event) => {
            setTheme(event.target.value as Theme);
            setSaved(false);
          }}
          className="h-10 rounded-control border border-border bg-background px-2 text-sm text-text-primary"
        >
          {themes.map((value) => (
            <option key={value} value={value}>
              {value === "system" ? "System" : value === "dark" ? "Dark" : "Light"}
            </option>
          ))}
        </select>
        {fieldError && <p className="text-sm text-danger">{fieldError}</p>}
      </div>

      {saved && (
        <p role="status" className="text-sm text-success">
          Saved
        </p>
      )}
      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}

      <div>
        <Button type="submit" disabled={saving}>
          {saving ? "Saving…" : "Save"}
        </Button>
      </div>
    </form>
  );
}
