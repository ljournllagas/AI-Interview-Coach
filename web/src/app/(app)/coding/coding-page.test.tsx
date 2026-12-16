// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";

import CodingPage from "./page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/coding" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  useRouter: () => ({ push: vi.fn(), replace: vi.fn(), refresh: vi.fn() }),
}));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));
vi.mock("@monaco-editor/react", () => ({
  default: ({ path }: { path?: string }) => <div data-testid={`monaco-${path}`} />,
}));

const serverApiJsonMock = vi.mocked(serverApiJson);

beforeEach(() => serverApiJsonMock.mockReset());
afterEach(cleanup);

describe("CodingPage", () => {
  it("renders challenges from the server and connects shell when not ready", async () => {
    serverApiJsonMock.mockResolvedValueOnce([
      {
        key: "top-k-tokens",
        title: "Top K tokens",
        language: "python",
        careerProfileKey: "ai-engineer",
        careerProfileDisplayName: "AI Engineer",
        description: "Implement it.",
        starterCode: "def top_k_tokens(text, k):\n    return []",
      },
    ]);

    render(await CodingPage());

    expect(screen.getByRole("heading", { name: "Coding Lab" })).toBeTruthy();
    expect(screen.getByRole("heading", { name: "AI Engineer" })).toBeTruthy();
    expect(await screen.findByTestId("monaco-coding/top-k-tokens.py")).toBeTruthy();
    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/coding-challenges");

    cleanup();
    serverApiJsonMock.mockRejectedValueOnce(new NotReadyError());
    render(await CodingPage());
    expect(screen.getByRole("status").textContent).toContain("Connecting");
  });

  it("redirects unauthenticated and rethrows other errors", async () => {
    serverApiJsonMock.mockRejectedValueOnce(new UnauthorizedError());
    await expect(CodingPage()).rejects.toThrow("redirect:/signin?returnUrl=%2Fcoding");

    serverApiJsonMock.mockRejectedValueOnce(new ApiError(500, "boom", "SERVER_ERROR"));
    await expect(CodingPage()).rejects.toThrow("boom");
  });
});
