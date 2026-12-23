export type ExplainerMode = "simpler" | "example" | "why";

export type ReportExplainerItem =
  | { itemKind: "report_dimension"; dimensionKey: string }
  | { itemKind: "priority_improvement"; itemIndex: number }
  | { itemKind: "turn_improvement"; turnId: string; itemIndex: number }
  | { itemKind: "stronger_answer"; turnId: string };

export type ExplainerCitation = {
  kind: string;
  sourceId: string;
  label: string;
};

export type ExplainerResult = {
  mode: ExplainerMode;
  explanation: string;
  citations: ExplainerCitation[];
};

export const explainerModes: ReadonlyArray<{ mode: ExplainerMode; label: string }> = [
  { mode: "simpler", label: "Explain this simply" },
  { mode: "example", label: "Give another example" },
  { mode: "why", label: "Why does this matter?" },
];

export type ExplainerSection = {
  index: number;
  label: string;
};

export const ExplainerExplanationMaxLength = 2000;

export const explainerSectionLabelMaxLength = 120;
