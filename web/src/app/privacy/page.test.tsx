// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import PrivacyPage from "./page";

afterEach(cleanup);

describe("PrivacyPage", () => {
  it("renders_ai_and_voice_notices_with_human_dates_and_plain_language_owner_note", () => {
    const { container } = render(<PrivacyPage />);

    expect(screen.getByRole("heading", { level: 1, name: "Privacy & data use" })).toBeTruthy();
    expect(screen.getAllByText("Privacy & data use")).toHaveLength(1);
    expect(container.querySelector(".eyebrow")).toBeNull();
    expect(screen.getByRole("heading", { name: "AI Consent" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "Voice sessions" })).toBeTruthy();
    expect(screen.getByText("Updated December 24, 2026")).toBeTruthy();
    expect(screen.getByText("Updated December 19, 2026")).toBeTruthy();
    expect(screen.getByText(/any requested lesson focus or style/)).toBeTruthy();
    expect(
      screen.getByText(
        /the lesson section, reference document, Prep Bank question, model answer and rubric signal, or interview report evidence, improvement point or stronger answer with its question that you choose to explain, together with the explanation type you select/,
      ),
    ).toBeTruthy();
    expect(screen.queryByText(/Notice version/)).toBeNull();
    expect(screen.queryByText(/legacy owner/)).toBeNull();
    expect(screen.getAllByText(/the workspace owner may use the app-managed key/)).toHaveLength(2);
    expect(screen.getByText(/own API key/)).toBeTruthy();
    expect(screen.getAllByText(/Free-tier Gemini content may be used by Google/).length).toBe(2);
    expect(screen.getByText(/encrypted at rest/)).toBeTruthy();
    expect(screen.getByText(/Guided Study workspace topics/)).toBeTruthy();
    expect(screen.getByText(/resource titles, notes and links/)).toBeTruthy();
    expect(container.querySelector("#voice")).toBeTruthy();

    expect(
      screen.getByText(
        "While session resumption is enabled, Google may temporarily keep Live session context, including audio prompts and model outputs, on its systems. This is separate from the app's 7-day text resume window.",
      ),
    ).toBeTruthy();
    expect(screen.getByText(/does not retain audio recordings/)).toBeTruthy();
    expect(
      screen.getByText(
        "Leaderboards are optional, and nobody sees you there until you turn them on. Other signed-in users can see these details of a leaderboard member: Leaderboard Name, the Career Profiles where you are visible, points, tier and rank, counts of counted coding passes and interviews, the month you joined, and the number of kudos you received this week. Your points can reveal an interview score and its target level. They see your email or Google name only if you choose it as your Leaderboard Name. A member that you challenge sees your Leaderboard Name and the challenge. You can hide yourself in Settings.",
      ),
    ).toBeTruthy();
    expect(screen.queryByText(/Audio recordings are never retained/)).toBeNull();
  });
});
