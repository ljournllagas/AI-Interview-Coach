// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import type { AiAccess } from "@/lib/api/client";

import { AiAccessProvider } from "./ai-access-provider";
import { AiTierNotice, AiUnavailableNotice } from "./ai-unavailable-notice";

afterEach(cleanup);

function renderNotice(access: AiAccess) {
  return render(
    <AiAccessProvider initialAiAccess={access}>
      <AiUnavailableNotice feature="analysis" />
    </AiAccessProvider>,
  );
}

describe("AiUnavailableNotice", () => {
  it("shows missing guidance with an Add API key CTA", () => {
    renderNotice({
      keyState: "missing",
      keySource: "none",
      maskedKey: null,
      tier: null,
      limitedMode: false,
      aiAvailable: false,
    });

    expect(screen.getByRole("status").textContent).toContain("AI features need your own Gemini API key");
    expect(screen.getByRole("link", { name: "Add API key" }).getAttribute("href")).toBe(
      "/settings#gemini-key",
    );
  });

  it("shows distinct invalid and revoked guidance", () => {
    renderNotice({
      keyState: "invalid",
      keySource: "personal",
      maskedKey: null,
      tier: null,
      limitedMode: false,
      aiAvailable: false,
    });
    expect(screen.getByText(/rejected by Google/)).toBeTruthy();

    cleanup();
    renderNotice({
      keyState: "revoked",
      keySource: "personal",
      maskedKey: null,
      tier: null,
      limitedMode: false,
      aiAvailable: false,
    });
    expect(screen.getByText(/You revoked your Gemini API key/)).toBeTruthy();
  });

  it("renders nothing when AI is available and shows tier disclosure when it is", () => {
    const { container } = render(
      <AiAccessProvider
        initialAiAccess={{
          keyState: "active",
          keySource: "personal",
          maskedKey: null,
          tier: "free",
          limitedMode: false,
          aiAvailable: true,
        }}
      >
        <AiUnavailableNotice feature="analysis" />
        <AiTierNotice />
      </AiAccessProvider>,
    );

    expect(container.querySelector("[role='status']")).toBeNull();
    expect(screen.getByText(/free tier/)).toBeTruthy();
  });
});
