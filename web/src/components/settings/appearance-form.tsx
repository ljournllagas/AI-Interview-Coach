"use client";

import { CheckCircle2 } from "lucide-react";
import { useEffect, useState } from "react";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import {
  applyThemePreference,
  isTheme,
  themeChangeEvent,
  type Theme,
} from "@/lib/theme-preference";

export type { Theme } from "@/lib/theme-preference";

const themes: { value: Theme; label: string; hint: string }[] = [
  { value: "light", label: "Light", hint: "Bright surfaces" },
  { value: "dark", label: "Dark", hint: "Low-light comfort" },
  { value: "system", label: "System", hint: "Follows your OS" },
];

export function AppearanceForm({ initialTheme }: { initialTheme: Theme }) {
  const [theme, setTheme] = useState<Theme>(initialTheme);
  const [saving, setSaving] = useState(false);
  const [saved, setSaved] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [fieldError, setFieldError] = useState<string | null>(null);

  // The header switch changes the same preference; follow it so the radios never go stale.
  useEffect(() => {
    const sync = () => {
      const current = document.documentElement.dataset.theme;
      if (!isTheme(current)) return;
      setTheme(current);
      setSaved(false);
    };

    window.addEventListener(themeChangeEvent, sync);
    return () => window.removeEventListener(themeChangeEvent, sync);
  }, []);

  const save = async (next: Theme) => {
    setTheme(next);
    setSaving(true);
    setSaved(false);
    setError(null);
    setFieldError(null);

    try {
      const settings = await apiFetch<{ theme: Theme }>("/api/v1/settings", {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ theme: next }),
      });
      // The server render sets this on the next load; set it here so the change applies now.
      applyThemePreference(settings.theme);
      setSaved(true);
    } catch (caught) {
      const current = document.documentElement.dataset.theme;
      if (isTheme(current)) setTheme(current);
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
    <div className="flex flex-col gap-3">
      <fieldset disabled={saving}>
        <legend className="field-label mb-2">Theme</legend>
        <div className="grid gap-2 sm:grid-cols-3 lg:grid-cols-1 xl:grid-cols-3">
          {themes.map((option) => {
            const selected = theme === option.value;

            return (
              <label
                key={option.value}
                className={`flex cursor-pointer items-start gap-2.5 rounded-field border px-3 py-2.5 transition-colors ${
                  selected
                    ? "border-primary bg-primary-subtle"
                    : "border-border-control bg-surface hover:border-border-strong"
                }`}
              >
                <input
                  type="radio"
                  name="theme"
                  value={option.value}
                  checked={selected}
                  onChange={() => void save(option.value)}
                  className="radio mt-0.5"
                />
                <span className="flex flex-col">
                  <span className="text-sm font-medium text-text-primary">{option.label}</span>
                  <span className="text-xs text-text-secondary">{option.hint}</span>
                </span>
              </label>
            );
          })}
        </div>
      </fieldset>

      {saving && <p className="text-sm text-text-secondary">Saving…</p>}

      {fieldError && (
        <p role="alert" className="text-sm text-danger">
          {fieldError}
        </p>
      )}
      {saved && (
        <p role="status" className="flex items-center gap-1.5 text-sm text-success">
          <CheckCircle2 aria-hidden className="size-4" />
          Saved
        </p>
      )}
      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}
    </div>
  );
}
