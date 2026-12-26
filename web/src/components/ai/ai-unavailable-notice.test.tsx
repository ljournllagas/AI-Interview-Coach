// @vitest-environment jsdom
import { cleanup, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import type { AiAccess } from "@/lib/api/client";
import type { AiConsentStateValue } from "@/lib/ai/key-state";

import { AiAccessProvider } from "./ai-access-provider";
import { AiAccessNotice, AiTierNotice, AiUnavailableNotice } from "./ai-unavailable-notice";

afterEach(cleanup);

function renderNotice(
  access: AiAccess,
  consent: AiConsentStateValue = "current",
  fromOnboarding = false,
) {
  return render(
    <AiAccessProvider initialAiAccess={access} initialAiConsentState={consent}>
      <AiUnavailableNotice feature="analysis" fromOnboarding={fromOnboarding} />
    </AiAccessProvider>,
  );
}

const missingKey: AiAccess = {
  keyState: "missing",
  keySource: "none",
  maskedKey: null,
  tier: null,
  limitedMode: false,
  aiAvailable: false,
};

describe("AiUnavailableNotice", () => {
  it("shows missing guidance with a 44px Add Gemini API key CTA and help link", () => {
    renderNotice(missingKey);

    expect(screen.getByRole("status").textContent).toContain("AI features need your own Gemini API key");
    const add = screen.getByRole("link", { name: "Add Gemini API key" });
    expect(add.getAttribute("href")).toBe("/settings#gemini-key");
    expect(add.className).toContain("h-11");
    const help = screen.getByRole("link", { name: "Get a Gemini API key" });
    expect(help.getAttribute("href")).toBe("https://aistudio.google.com/apikey");
    expect(help.getAttribute("target")).toBe("_blank");
    expect(help.getAttribute("rel")).toBe("noreferrer noopener");
    expect(help.className).toContain("min-h-11");
  });

  it("can render the key CTA as an outline so a task action stays the one solid primary", () => {
    render(
      <AiAccessProvider initialAiAccess={missingKey} initialAiConsentState="current">
        <AiUnavailableNotice feature="coding" actionVariant="outline" />
      </AiAccessProvider>,
    );

    const add = screen.getByRole("link", { name: "Add Gemini API key" });
    expect(add.className).toContain("h-11");
    expect(add.className).toContain("bg-surface");
    expect(add.className.split(/\s+/)).not.toContain("bg-primary");
    expect(screen.getByRole("link", { name: "Get a Gemini API key" })).toBeTruthy();
  });

  it("defaults the key CTA to the solid primary treatment", () => {
    renderNotice(missingKey);

    const add = screen.getByRole("link", { name: "Add Gemini API key" });
    expect(add.className.split(/\s+/)).toContain("bg-primary");
  });

  it("points onboarding notices at the key step", () => {
    renderNotice(missingKey, "current", true);

    expect(screen.getByRole("link", { name: "Add Gemini API key" }).getAttribute("href")).toBe(
      "/onboarding?step=gemini-key",
    );
  });

  it("passes showAction through the provider-backed notice while keeping key help", () => {
    render(
      <AiAccessProvider initialAiAccess={missingKey} initialAiConsentState="current">
        <AiUnavailableNotice feature="coding" showAction={false} />
      </AiAccessProvider>,
    );

    const status = screen.getByRole("status");
    expect(status.textContent).toContain("key-free Study tools");
    expect(screen.queryByRole("link", { name: "Add Gemini API key" })).toBeNull();
    expect(screen.getByRole("link", { name: "Get a Gemini API key" })).toBeTruthy();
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

  it("routes outdated or withdrawn consent to the privacy settings", () => {
    const activeKey: AiAccess = {
      keyState: "active",
      keySource: "personal",
      maskedKey: "••••••••1234",
      tier: "paid",
      limitedMode: false,
      aiAvailable: false,
    };
    renderNotice(activeKey, "outdated");

    expect(screen.getByText(/privacy notice was updated/)).toBeTruthy();
    expect(screen.getByRole("link", { name: "Accept AI consent" }).getAttribute("href")).toBe(
      "/settings#privacy",
    );
    expect(screen.queryByRole("link", { name: "Add Gemini API key" })).toBeNull();

    cleanup();
    renderNotice(activeKey, "withdrawn");

    expect(screen.getByText(/AI consent was withdrawn/)).toBeTruthy();
    expect(screen.getByRole("link", { name: "Accept AI consent" }).getAttribute("href")).toBe(
      "/settings#privacy",
    );
  });

  it("shows both the key and consent actions when consent is withdrawn and the key is missing", () => {
    renderNotice(missingKey, "withdrawn");

    expect(screen.getByRole("link", { name: "Add Gemini API key" }).getAttribute("href")).toBe(
      "/settings#gemini-key",
    );
    expect(screen.getByRole("link", { name: "Review AI consent" }).getAttribute("href")).toBe(
      "/settings#privacy",
    );
    expect(screen.getByText(/AI consent was withdrawn/)).toBeTruthy();
  });

  it("keeps only the status line and external key help when showAction is false", () => {
    const { container, unmount } = render(
      <AiAccessNotice
        aiAccess={missingKey}
        aiConsentState="withdrawn"
        feature="dashboard"
        showAction={false}
      />,
    );

    const status = screen.getByRole("status");
    expect(status.getAttribute("data-feature")).toBe("dashboard");
    expect(status.textContent).toContain("AI features need your own Gemini API key");
    expect(status.textContent).toContain("AI consent was withdrawn");
    expect(screen.queryByRole("link", { name: "Add Gemini API key" })).toBeNull();
    expect(screen.queryByRole("link", { name: "Review AI consent" })).toBeNull();
    const help = screen.getByRole("link", { name: "Get a Gemini API key" });
    expect(help.getAttribute("href")).toBe("https://aistudio.google.com/apikey");
    expect(container.querySelector("[data-feature='dashboard']")).toBeTruthy();

    unmount();
    render(
      <AiAccessNotice
        aiAccess={{
          keyState: "active",
          keySource: "personal",
          maskedKey: "••••••••1234",
          tier: "paid",
          limitedMode: false,
          aiAvailable: false,
        }}
        aiConsentState="outdated"
        feature="dashboard"
        showAction={false}
      />,
    );
    expect(screen.queryByRole("link", { name: "Accept AI consent" })).toBeNull();
    expect(screen.queryByRole("link", { name: "Get a Gemini API key" })).toBeNull();
  });

  it("renders a compact one-row notice with one internal link, even when actions are hidden", () => {
    const { container } = render(
      <AiAccessProvider initialAiAccess={missingKey} initialAiConsentState="current">
        <AiUnavailableNotice feature="answer-coach" compact showAction={false} />
      </AiAccessProvider>,
    );

    const status = screen.getByRole("status");
    expect(status.getAttribute("data-feature")).toBe("answer-coach");
    expect(status.textContent).toContain("AI features need your own Gemini API key.");
    expect(status.className).toContain("items-start");
    expect(status.className).not.toContain("flex-wrap");
    expect(status.firstElementChild?.tagName.toLowerCase()).toBe("svg");
    const message = status.querySelector("p");
    expect(message?.className).toContain("text-sm");
    expect(message?.className).toContain("flex-1");
    expect(message?.textContent).toContain("AI features need your own Gemini API key.");
    const links = within(status).getAllByRole("link");
    expect(links).toHaveLength(1);
    expect(message?.contains(links[0])).toBe(true);
    expect(links[0].textContent).toBe("Add Gemini API key");
    expect(links[0].getAttribute("href")).toBe("/settings#gemini-key");
    expect(links[0].className).toContain("text-primary-hover");
    expect(links[0].className).toContain("tap-link");
    expect(links[0].className.split(/\s+/)).not.toContain("text-primary");
    expect(links[0].className.split(/\s+/)).not.toContain("min-h-11");
    expect(links[0].className.split(/\s+/)).not.toContain("inline-flex");
    expect(container.querySelector('a[href="https://aistudio.google.com/apikey"]')).toBeNull();
  });

  it("links a compact notice to the key settings when both key and consent are missing", () => {
    render(
      <AiAccessProvider initialAiAccess={missingKey} initialAiConsentState="withdrawn">
        <AiUnavailableNotice feature="answer-coach" compact />
      </AiAccessProvider>,
    );

    const links = within(screen.getByRole("status")).getAllByRole("link");
    expect(links).toHaveLength(1);
    expect(links[0].textContent).toBe("Add Gemini API key");
    expect(links[0].getAttribute("href")).toBe("/settings#gemini-key");
    expect(screen.queryByRole("link", { name: "Accept AI consent" })).toBeNull();
  });

  it("links a consent-only compact notice to privacy settings", () => {
    render(
      <AiAccessProvider
        initialAiAccess={{
          keyState: "active",
          keySource: "personal",
          maskedKey: "••••••••1234",
          tier: "paid",
          limitedMode: false,
          aiAvailable: false,
        }}
        initialAiConsentState="outdated"
      >
        <AiUnavailableNotice feature="answer-coach" compact />
      </AiAccessProvider>,
    );

    const status = screen.getByRole("status");
    expect(status.textContent).toContain("The AI privacy notice was updated.");
    const links = within(status).getAllByRole("link");
    expect(links).toHaveLength(1);
    expect(links[0].textContent).toBe("Review AI consent");
    expect(links[0].getAttribute("href")).toBe("/settings#privacy");
    expect(screen.queryByRole("link", { name: "Add Gemini API key" })).toBeNull();
  });

  it("renders nothing when AI is available and makes the tier notice a compact disclosure", () => {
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
    const details = container.querySelector("details");
    expect(details).toBeTruthy();
    expect(screen.getByText("Gemini key is on the free tier")).toBeTruthy();
    expect(details?.textContent).toContain("free tier");
  });
});

describe("sample report link", () => {
  function renderFeature(feature: string, compact: boolean, access = missingKey, consent: AiConsentStateValue = "current") {
    return render(
      <AiAccessProvider initialAiAccess={access} initialAiConsentState={consent}>
        <AiUnavailableNotice feature={feature} compact={compact} />
      </AiAccessProvider>,
    );
  }

  it.each([
    ["interview", false],
    ["report", false],
    ["report", true],
  ])("R29 is in the %s notice (compact: %s) when a key is missing", (feature, compact) => {
    renderFeature(feature, compact);

    expect(screen.getByRole("link", { name: "See a sample report" }).getAttribute("href")).toBe(
      "/sample-report?from=key",
    );
  });

  it.each([
    ["analysis", false],
    ["interview", true],
  ])("R29 is not in the %s notice (compact: %s)", (feature, compact) => {
    renderFeature(feature, compact);

    expect(screen.queryByRole("link", { name: "See a sample report" })).toBeNull();
  });

  it.each([false, true])("R29 is not offered when only consent is missing (compact: %s)", (compact) => {
    renderFeature("report", compact, { ...missingKey, keyState: "active", keySource: "personal" }, "never");

    expect(screen.getByRole("status")).toBeTruthy();
    expect(screen.queryByRole("link", { name: "See a sample report" })).toBeNull();
  });
});
