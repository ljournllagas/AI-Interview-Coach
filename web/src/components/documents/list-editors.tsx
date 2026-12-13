"use client";

import { Button } from "@/components/ui/button";
import type { CatalogueSkill, Skill } from "@/lib/documents/types";

const fieldClass = "field-input min-w-0 flex-1";

export function StringListEditor({
  label,
  items,
  onChange,
  max,
}: {
  label: string;
  items: string[];
  onChange: (items: string[]) => void;
  max?: number;
}) {
  return (
    <div className="flex flex-col gap-2">
      {items.map((item, index) => (
        <div key={index} className="flex gap-2">
          <input
            aria-label={`${label} ${index + 1}`}
            value={item}
            maxLength={500}
            onChange={(event) =>
              onChange(items.map((current, position) => (position === index ? event.target.value : current)))
            }
            className={fieldClass}
          />
          <Button
            type="button"
            variant="ghost"
            onClick={() => onChange(items.filter((_, position) => position !== index))}
            aria-label={`Remove ${label.toLowerCase()} ${index + 1}`}
          >
            Remove
          </Button>
        </div>
      ))}
      {(max === undefined || items.length < max) && (
        <div>
          <Button type="button" variant="outline" onClick={() => onChange([...items, ""])}>
            Add {label.toLowerCase()}
          </Button>
        </div>
      )}
    </div>
  );
}

export function SkillListEditor({
  label,
  skills,
  catalogue,
  onChange,
}: {
  label: string;
  skills: Skill[];
  catalogue: CatalogueSkill[];
  onChange: (skills: Skill[]) => void;
}) {
  return (
    <div className="flex flex-col gap-2">
      <div className="hidden grid-cols-[minmax(0,1fr)_minmax(0,1fr)_auto] gap-2 text-xs font-medium text-text-muted sm:grid">
        <span>Label</span>
        <span>Catalogue match</span>
        <span />
      </div>
      {skills.map((skill, index) => (
        <div key={index} className="grid grid-cols-2 items-center gap-2 sm:grid-cols-[minmax(0,1fr)_minmax(0,1fr)_auto]">
          <input
            aria-label={`${label} ${index + 1}`}
            value={skill.name}
            maxLength={500}
            onChange={(event) =>
              onChange(
                skills.map((current, position) =>
                  position === index ? { ...current, name: event.target.value } : current,
                ),
              )
            }
            className={fieldClass}
          />
          <select
            aria-label={`Skill ${index + 1} catalogue`}
            value={skill.skillKey ?? ""}
            onChange={(event) =>
              onChange(
                skills.map((current, position) =>
                  position === index
                    ? { ...current, skillKey: event.target.value || null }
                    : current,
                ),
              )
            }
            className={fieldClass}
          >
            <option value="">No catalogue skill</option>
            {catalogue.map(({ key, displayName }) => (
              <option key={key} value={key}>
                {displayName}
              </option>
            ))}
          </select>
          <Button
            type="button"
            variant="ghost"
            className="col-span-2 justify-self-start sm:col-span-1"
            onClick={() => onChange(skills.filter((_, position) => position !== index))}
            aria-label={`Remove ${label.toLowerCase()} ${index + 1}`}
          >
            Remove
          </Button>
        </div>
      ))}
      <div>
        <Button
          type="button"
          variant="outline"
          onClick={() => onChange([...skills, { name: "", skillKey: null }])}
        >
          Add {label.toLowerCase()}
        </Button>
      </div>
    </div>
  );
}
