// Shapes for /api/v1/interview-prep/{profileKey}, matching camelCase JSON.

export type PrepBankLevel = "junior" | "mid" | "senior";

export type PrepBankSource = {
  title: string;
  publisher: string;
  url: string;
};

export type PrepBankItem = {
  id: string;
  competencyKey: string;
  competencyDisplayName: string;
  level: PrepBankLevel | string;
  question: string;
  modelAnswer: string;
  rubricSignal: string;
  source: PrepBankSource;
};

export type PrepBank = {
  profileKey: string;
  profileVersion: number;
  items: PrepBankItem[];
};
