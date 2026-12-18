// Shapes for /api/v1/career-profiles, its detail/competencies views and the learning map.

export type LearningLevel = "junior" | "mid" | "senior" | "architect";

export const learningLevels: readonly { value: LearningLevel; label: string }[] = [
  { value: "junior", label: "Junior" },
  { value: "mid", label: "Mid-level" },
  { value: "senior", label: "Senior" },
  { value: "architect", label: "Architect" },
];

export function isLearningLevel(value: unknown): value is LearningLevel {
  return value === "junior" || value === "mid" || value === "senior" || value === "architect";
}

export type CareerProfileSummary = {
  key: string;
  displayName: string;
  description: string;
  currentVersion: number;
};

// The API returns codingCapabilities as untyped JSON, so entries stay unknown until narrowed.
export type CodingCapability = {
  language?: unknown;
  editorMode?: unknown;
  staticReview?: unknown;
  execution?: unknown;
};

export type CareerProfileDetail = {
  key: string;
  displayName: string;
  description: string;
  currentVersion: number;
  publishedAt: string;
  codingCapabilities: unknown;
  rubricVersion: string;
};

export type CompetencySkillView = {
  key: string;
  displayName: string;
  category: string;
};

export type CompetencyView = {
  key: string;
  category: string;
  displayName: string;
  description: string;
  coverageWeight: number;
  levelExpectations: Record<string, string | null | undefined>;
  skills: CompetencySkillView[];
};

export type RubricDimensionView = {
  key: string;
  displayName: string;
  weight: number;
};

export type CareerProfileCompetencies = {
  key: string;
  version: number;
  rubricVersion: string;
  competencies: CompetencyView[];
  rubricDimensions: RubricDimensionView[];
};

export type RubricAnchorView = {
  band: string;
  description: string;
};

export type RubricStudyDimensionView = {
  key: string;
  displayName: string;
  weight: number;
  evidenceRequirement: string;
  anchors: RubricAnchorView[];
};

export type CareerProfileRubricStudy = {
  key: string;
  version: number;
  rubricVersion: string;
  dimensions: RubricStudyDimensionView[];
};
