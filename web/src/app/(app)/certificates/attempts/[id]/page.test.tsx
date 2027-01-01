// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { ApiError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";
import type { KnowledgeCheckAttemptView } from "@/lib/knowledge-check/types";

import AttemptPage from "./page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/certificates/attempts/a1" }),
}));
vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  notFound: () => {
    throw new Error("notFound");
  },
}));
vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));

const serverMock = vi.mocked(serverApiJson);
const page = () => AttemptPage({ params: Promise.resolve({ id: "a1" }) });

const closed: KnowledgeCheckAttemptView = {
  id: "a1",
  careerProfileKey: "data-engineer",
  profileName: "Data Engineer",
  offered: false,
  submittedAt: null,
  questions: [{ id: "q-1", competencyName: "SQL", text: "Question 1?", options: ["a", "b", "c", "d"] }],
  answers: {},
  result: null,
};

afterEach(cleanup);

describe("AttemptPage", () => {
  it("shows no question for an open attempt that is not offered", async () => {
    serverMock.mockResolvedValueOnce(closed as never);
    render(await page());

    expect(
      screen.getByText("The Knowledge Check is not available right now. Answers that were saved stay."),
    ).toBeTruthy();
    expect(screen.queryByRole("radio")).toBeNull();
    expect(screen.queryByText("Question 1?")).toBeNull();
    expect(screen.getByRole("link", { name: "Back to Certificates" }).getAttribute("href")).toBe(
      "/certificates?profile=data-engineer",
    );
  });

  it("shows the not found page for an unknown attempt", async () => {
    serverMock.mockRejectedValueOnce(new ApiError(404, "Attempt not found."));

    await expect(page()).rejects.toThrow("notFound");
  });

  it("sends a signed-out learner to sign in and back", async () => {
    serverMock.mockRejectedValueOnce(new UnauthorizedError());

    await expect(page()).rejects.toThrow("redirect:/signin?returnUrl=%2Fcertificates%2Fattempts%2Fa1");
  });
});
