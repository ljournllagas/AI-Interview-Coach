export type NoticeText = {
  heading: string;
  paragraphs: string[];
};

/**
 * Notice texts keyed by the version the API reports in bootstrap (R22). A version with no
 * entry here means the web app and the API disagree; AI features stay off until it deploys.
 */
export const notices: Record<string, NoticeText> = {
  "2026-12-24-leaderboards": {
    heading: "AI Consent",
    paragraphs: [
      "Your content stays private to your account. If you show yourself on leaderboards, other signed-in users see your leaderboard name and results. AI features send your content to Google Gemini using your own API key (the workspace owner may use the app-managed key). Your key is stored encrypted at rest and is never shown back.",
      "The data sent can include your Developer Profile fields, job description and resume content, the interview plan and context, your answers and transcripts, submitted code, and Guided Study workspace topics, mission and notes, any requested lesson focus or style, resource titles, notes and links, learning records, prior lesson content and quiz outcomes, the lesson section, reference document, Prep Bank question, model answer and rubric signal, or interview report evidence, improvement point or stronger answer with its question that you choose to explain, together with the explanation type you select, and optional Career Profile competency and progress evidence.",
      "Free-tier Gemini content may be used by Google to improve its products. Paid-tier content is not used to improve products. If your key's tier cannot be confirmed, we tell you in the app.",
      "If you withdraw consent, your saved history stays available to you and AI features stop. Deleting your data or account removes your stored key.",
    ],
  },
  "2026-12-23-report-explainer": {
    heading: "AI Consent",
    paragraphs: [
      "Each account is isolated. AI features send your content to Google Gemini using your own API key (the workspace owner may use the app-managed key). Your key is stored encrypted at rest and is never shown back.",
      "The data sent can include your Developer Profile fields, job description and resume content, the interview plan and context, your answers and transcripts, submitted code, and Guided Study workspace topics, mission and notes, any requested lesson focus or style, resource titles, notes and links, learning records, prior lesson content and quiz outcomes, the lesson section, reference document, Prep Bank question, model answer and rubric signal, or interview report evidence, improvement point or stronger answer with its question that you choose to explain, together with the explanation type you select, and optional Career Profile competency and progress evidence.",
      "Free-tier Gemini content may be used by Google to improve its products. Paid-tier content is not used to improve products. If your key's tier cannot be confirmed, we tell you in the app.",
      "If you withdraw consent, your saved history stays available to you and AI features stop. Deleting your data or account removes your stored key.",
    ],
  },
  "2026-12-22-grounded-explainer": {
    heading: "AI Consent",
    paragraphs: [
      "Each account is isolated. AI features send your content to Google Gemini using your own API key (the workspace owner may use the app-managed key). Your key is stored encrypted at rest and is never shown back.",
      "The data sent can include your Developer Profile fields, job description and resume content, the interview plan and context, your answers and transcripts, submitted code, and Guided Study workspace topics, mission and notes, any requested lesson focus or style, resource titles, notes and links, learning records, prior lesson content and quiz outcomes, the lesson section, reference document or Prep Bank question, model answer and rubric signal you choose to explain together with the explanation type you select, and optional Career Profile competency and progress evidence.",
      "Free-tier Gemini content may be used by Google to improve its products. Paid-tier content is not used to improve products. If your key's tier cannot be confirmed, we tell you in the app.",
      "If you withdraw consent, your saved history stays available to you and AI features stop. Deleting your data or account removes your stored key.",
    ],
  },
  "2026-12-21-study-focus": {
    heading: "AI Consent",
    paragraphs: [
      "Each account is isolated. AI features send your content to Google Gemini using your own API key (the workspace owner may use the app-managed key). Your key is stored encrypted at rest and is never shown back.",
      "The data sent can include your Developer Profile fields, job description and resume content, the interview plan and context, your answers and transcripts, submitted code, and Guided Study workspace topics, mission and notes, any requested lesson focus or style, resource titles, notes and links, learning records, prior lesson content and quiz outcomes, and optional Career Profile competency and progress evidence.",
      "Free-tier Gemini content may be used by Google to improve its products. Paid-tier content is not used to improve products. If your key's tier cannot be confirmed, we tell you in the app.",
      "If you withdraw consent, your saved history stays available to you and AI features stop. Deleting your data or account removes your stored key.",
    ],
  },
  "2026-12-19-user-keys": {
    heading: "AI Consent",
    paragraphs: [
      "Each account is isolated. AI features send your content to Google Gemini using your own API key (the workspace owner may use the app-managed key). Your key is stored encrypted at rest and is never shown back.",
      "The data sent can include your Developer Profile fields, job description and resume content, the interview plan and context, your answers and transcripts, submitted code, and Guided Study workspace topics, mission and notes, resource titles, notes and links, learning records, prior lesson content and quiz outcomes, and optional Career Profile competency and progress evidence.",
      "Free-tier Gemini content may be used by Google to improve its products. Paid-tier content is not used to improve products. If your key's tier cannot be confirmed, we tell you in the app.",
      "If you withdraw consent, your saved history stays available to you and AI features stop. Deleting your data or account removes your stored key.",
    ],
  },
  "2026-12-19": {
    heading: "AI Consent",
    paragraphs: [
      "AI features send your data to Google Gemini, the AI provider, using its paid tier.",
      "The data sent can include your Developer Profile fields, job description and resume content, the interview plan and context, your answers and transcripts, submitted code, and Guided Study workspace topics, mission and notes, resource titles, notes and links, learning records, prior lesson content and quiz outcomes, and optional Career Profile competency and progress evidence.",
      "If you withdraw consent, your saved history stays available to you.",
    ],
  },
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

export const voiceNotices: Record<string, NoticeText> = {
  "2026-12-19-user-keys": {
    heading: "Voice sessions",
    paragraphs: [
      "A voice interview uses your microphone and sends audio to Google Gemini Live using your Gemini API key (the workspace owner may use the app-managed key) so you can speak with the interviewer.",
      "The app stores the text transcript of the conversation. It does not store audio recordings.",
      "Free-tier Gemini content may be used by Google to improve its products; paid-tier content is not. If your key's tier cannot be confirmed, we tell you in the app.",
      "While session resumption is enabled, Google may temporarily keep Live session context, including audio prompts and model outputs, on its systems. This is separate from the app's 7-day text resume window.",
      "You can withdraw voice consent at any time; existing transcripts stay available and voice sessions stop starting.",
    ],
  },
  "2026-12-13": {
    heading: "Voice sessions",
    paragraphs: [
      "A voice interview uses your microphone and sends audio to Google Gemini Live so you can speak with the interviewer.",
      "The app stores the text transcript of the conversation. It does not store audio recordings.",
      "While session resumption is enabled, Google may temporarily keep Live session context, including audio prompts and model outputs, on its systems. This is separate from the app's 7-day text resume window.",
      "You can withdraw voice consent at any time; existing transcripts stay available and voice sessions stop starting.",
    ],
  },
};

export function getVoiceNotice(version: string): NoticeText | undefined {
  return voiceNotices[version];
}

/** "2026-12-19-user-keys" -> "December 19, 2026"; unknown formats stay as-is. */
export function noticeUpdatedLabel(version: string): string {
  const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(version);
  if (!match) return version;

  const date = new Date(Date.UTC(Number(match[1]), Number(match[2]) - 1, Number(match[3]), 12));
  if (Number.isNaN(date.getTime())) return version;

  return new Intl.DateTimeFormat("en-US", {
    month: "long",
    day: "numeric",
    year: "numeric",
    timeZone: "UTC",
  }).format(date);
}
