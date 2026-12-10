export type NoticeText = {
  heading: string;
  paragraphs: string[];
};

/**
 * Notice texts keyed by the version the API reports in bootstrap (R22). A version with no
 * entry here means the web app and the API disagree; AI features stay off until it deploys.
 */
export const notices: Record<string, NoticeText> = {
  "2026-12-10": {
    heading: "AI Consent",
    paragraphs: [
      "AI features send your data to Google Gemini, the AI provider, using its paid tier.",
      "The data sent can include your Developer Profile fields, job description and resume content, the interview plan and context, your answers and transcripts, and submitted code.",
      "If you withdraw consent, your saved history stays available to you.",
    ],
  },
};

export function getNotice(version: string): NoticeText | undefined {
  return notices[version];
}
