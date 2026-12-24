import { describe, expect, it } from "vitest";

import { getNotice, getVoiceNotice, noticeUpdatedLabel } from "./notices";

const oldParagraphs = [
  "Each account is isolated. AI features send your content to Google Gemini using your own API key (the workspace owner may use the app-managed key). Your key is stored encrypted at rest and is never shown back.",
  "The data sent can include your Developer Profile fields, job description and resume content, the interview plan and context, your answers and transcripts, submitted code, and Guided Study workspace topics, mission and notes, any requested lesson focus or style, resource titles, notes and links, learning records, prior lesson content and quiz outcomes, and optional Career Profile competency and progress evidence.",
  "Free-tier Gemini content may be used by Google to improve its products. Paid-tier content is not used to improve products. If your key's tier cannot be confirmed, we tell you in the app.",
  "If you withdraw consent, your saved history stays available to you and AI features stop. Deleting your data or account removes your stored key.",
];

const newParagraphs = [
  oldParagraphs[0],
  "The data sent can include your Developer Profile fields, job description and resume content, the interview plan and context, your answers and transcripts, submitted code, and Guided Study workspace topics, mission and notes, any requested lesson focus or style, resource titles, notes and links, learning records, prior lesson content and quiz outcomes, the lesson section, reference document or Prep Bank question, model answer and rubric signal you choose to explain together with the explanation type you select, and optional Career Profile competency and progress evidence.",
  oldParagraphs[2],
  oldParagraphs[3],
];

const reportParagraphs = [
  oldParagraphs[0],
  "The data sent can include your Developer Profile fields, job description and resume content, the interview plan and context, your answers and transcripts, submitted code, and Guided Study workspace topics, mission and notes, any requested lesson focus or style, resource titles, notes and links, learning records, prior lesson content and quiz outcomes, the lesson section, reference document, Prep Bank question, model answer and rubric signal, or interview report evidence, improvement point or stronger answer with its question that you choose to explain, together with the explanation type you select, and optional Career Profile competency and progress evidence.",
  oldParagraphs[2],
  oldParagraphs[3],
];

describe("consent notices", () => {
  it("keeps the previous study-focus notice unchanged", () => {
    const notice = getNotice("2026-12-21-study-focus");
    expect(notice).toEqual({ heading: "AI Consent", paragraphs: oldParagraphs });
    expect(notice!.paragraphs.join(" ")).toContain("any requested lesson focus or style");
    expect(notice!.paragraphs.join(" ")).not.toContain(
      "the lesson section, reference document or Prep Bank",
    );
  });

  it("adds the grounded explainer category in the current notice", () => {
    const notice = getNotice("2026-12-22-grounded-explainer");
    expect(notice).toEqual({ heading: "AI Consent", paragraphs: newParagraphs });
    expect(notice!.paragraphs[0]).toBe(oldParagraphs[0]);
    expect(notice!.paragraphs[2]).toBe(oldParagraphs[2]);
    expect(notice!.paragraphs[3]).toBe(oldParagraphs[3]);
    expect(noticeUpdatedLabel("2026-12-22-grounded-explainer")).toBe("December 22, 2026");
  });

  it("adds the report explainer category in the current notice", () => {
    const notice = getNotice("2026-12-23-report-explainer");
    const previous = getNotice("2026-12-22-grounded-explainer");
    expect(notice).toBeDefined();
    expect(previous).toBeDefined();
    expect(notice!.paragraphs).toEqual(reportParagraphs);
    notice!.paragraphs.forEach((paragraph, index) => {
      if (index !== 1) expect(paragraph).toBe(previous!.paragraphs[index]);
    });
    expect(notice!.paragraphs[1]).toContain(
      "the lesson section, reference document, Prep Bank question, model answer and rubric signal, or interview report evidence, improvement point or stronger answer with its question that you choose to explain, together with the explanation type you select,",
    );
    expect(noticeUpdatedLabel("2026-12-23-report-explainer")).toBe("December 23, 2026");
  });

  it("says who sees leaderboard results in the current notice", () => {
    const notice = getNotice("2026-12-24-leaderboards")!;
    const previous = getNotice("2026-12-23-report-explainer")!;
    expect(notice.paragraphs[0]).toBe(previous.paragraphs[0].replace("Each account is isolated.", "Your content stays private to your account. If you show yourself on leaderboards, other signed-in users see your leaderboard name and results."));
    expect(notice.paragraphs[0]).not.toContain("Each account is isolated");
    expect(notice.paragraphs.slice(1)).toEqual(previous.paragraphs.slice(1));
    expect(noticeUpdatedLabel("2026-12-24-leaderboards")).toBe("December 24, 2026");
  });

  it("keeps older notice entries resolvable", () => {
    for (const version of ["2026-12-19-user-keys", "2026-12-19", "2026-12-10"]) {
      expect(getNotice(version)?.heading).toBe("AI Consent");
      expect(getNotice(version)?.paragraphs.length).toBeGreaterThan(0);
    }

    expect(getNotice("2026-12-19-user-keys")?.paragraphs).not.toBe(newParagraphs);
    expect(getNotice("2026-12-19-user-keys")).not.toEqual(getNotice("2026-12-21-study-focus"));
  });

  it("keeps voice notices and dates separate", () => {
    const voice = getVoiceNotice("2026-12-19-user-keys");
    expect(voice?.heading).toBe("Voice sessions");
    expect(noticeUpdatedLabel("2026-12-19-user-keys")).toBe("December 19, 2026");
  });
});
