import {
  Activity,
  BrainCircuit,
  Cloud,
  Database,
  Layers,
  Server,
  ShieldCheck,
  Sparkles,
  Users,
  type LucideIcon,
} from "lucide-react";

export type ProfileAccent = "mint" | "sky" | "indigo" | "lime";

export type ProfilePresentation = {
  icon: LucideIcon;
  accent: ProfileAccent;
  hook: string;
};

const fallback: ProfilePresentation = {
  icon: Layers,
  accent: "mint",
  hook: "Explore this career path",
};

const presentations: Record<string, ProfilePresentation> = {
  "dotnet-backend-engineer": {
    icon: Server,
    accent: "mint",
    hook: "Build reliable .NET services",
  },
  "ai-engineer": {
    icon: Sparkles,
    accent: "sky",
    hook: "Ship LLM apps and RAG",
  },
  "cloud-solutions-architect": {
    icon: Cloud,
    accent: "indigo",
    hook: "Design secure cloud architecture",
  },
  "data-engineer": {
    icon: Database,
    accent: "lime",
    hook: "Build pipelines and streaming data",
  },
  "engineering-manager": {
    icon: Users,
    accent: "sky",
    hook: "Lead teams, delivery and hiring",
  },
  "ml-platform-engineer": {
    icon: BrainCircuit,
    accent: "indigo",
    hook: "Run MLOps and model serving",
  },
  "platform-sre-engineer": {
    icon: Activity,
    accent: "lime",
    hook: "Own reliability and observability",
  },
  "security-engineer": {
    icon: ShieldCheck,
    accent: "mint",
    hook: "Harden apps, cloud and identity",
  },
};

/** Stable visual identity and a short orientation hook for each Career Profile. */
export function profilePresentation(key: string | null | undefined): ProfilePresentation {
  return (key && presentations[key]) || fallback;
}

/** Coverage weight as a short percent label, e.g. 0.05 → "5%". */
export function formatWeight(weight: number): string {
  const percent = Math.round(weight * 1000) / 10;
  return Number.isInteger(percent) ? `${percent}%` : `${percent.toFixed(1)}%`;
}

export function languageLabel(value: string): string {
  if (value === "csharp") return "C#";
  if (value === "python") return "Python";
  return value;
}

export function difficultyLabel(value: string): string {
  if (value === "easy") return "Easy";
  if (value === "medium") return "Medium";
  if (value === "hard") return "Hard";
  return value;
}
