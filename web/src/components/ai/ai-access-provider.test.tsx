// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { getBootstrap, invalidateBootstrap, type AiAccess } from "@/lib/api/client";

import { AiAccessProvider, useAiAccess } from "./ai-access-provider";

vi.mock("@/lib/api/client", () => ({
  getBootstrap: vi.fn(),
  invalidateBootstrap: vi.fn(),
}));

const getBootstrapMock = vi.mocked(getBootstrap);
const invalidateBootstrapMock = vi.mocked(invalidateBootstrap);

const missing: AiAccess = {
  keyState: "missing",
  keySource: "none",
  maskedKey: null,
  tier: null,
  limitedMode: true,
  aiAvailable: false,
};

function Probe() {
  const { aiAccess, aiConsentState, refreshAiAccess } = useAiAccess();
  return (
    <div>
      <span data-testid="state">{`${aiAccess.keyState}:${aiAccess.aiAvailable}`}</span>
      <span data-testid="consent">{aiConsentState}</span>
      <button type="button" onClick={() => void refreshAiAccess()}>
        refresh
      </button>
    </div>
  );
}

beforeEach(() => {
  getBootstrapMock.mockReset();
  invalidateBootstrapMock.mockReset();
});
afterEach(cleanup);

describe("AiAccessProvider", () => {
  it("defaults to available outside a provider for isolated component tests", () => {
    render(<Probe />);
    expect(screen.getByTestId("state").textContent).toBe("active:true");
    expect(screen.getByTestId("consent").textContent).toBe("current");
  });

  it("refreshes access and consent state from bootstrap after invalidation", async () => {
    getBootstrapMock.mockResolvedValue({
      aiConsentState: "outdated",
      aiAccess: {
        keyState: "active",
        keySource: "personal",
        maskedKey: "••••••••1234",
        tier: "paid",
        limitedMode: false,
        aiAvailable: true,
      },
    } as never);
    render(
      <AiAccessProvider initialAiAccess={missing} initialAiConsentState="withdrawn">
        <Probe />
      </AiAccessProvider>,
    );
    expect(screen.getByTestId("state").textContent).toBe("missing:false");
    expect(screen.getByTestId("consent").textContent).toBe("withdrawn");

    fireEvent.click(screen.getByRole("button", { name: "refresh" }));

    await waitFor(() => expect(screen.getByTestId("state").textContent).toBe("active:true"));
    expect(screen.getByTestId("consent").textContent).toBe("outdated");
    expect(invalidateBootstrapMock).toHaveBeenCalled();
    expect(getBootstrapMock).toHaveBeenCalled();
  });
});
