// @vitest-environment jsdom
import { render, screen } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";

import { NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";

import AppLayout from "./layout";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/settings?x=1" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
}));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));

const serverApiJsonMock = vi.mocked(serverApiJson);

beforeEach(() => {
  serverApiJsonMock.mockReset();
  vi.stubGlobal(
    "fetch",
    vi.fn(async () => ({ ok: false, status: 503 }) as Response),
  );
});

describe("AppLayout", () => {
  it("unauthorized_redirects_to_signin_with_return_url", async () => {
    serverApiJsonMock.mockRejectedValue(new UnauthorizedError());

    await expect(AppLayout({ children: null })).rejects.toThrow(
      "redirect:/signin?returnUrl=%2Fsettings%3Fx%3D1",
    );
  });

  it("not_ready_renders_connecting_shell", async () => {
    serverApiJsonMock.mockRejectedValue(new NotReadyError());

    render(await AppLayout({ children: null }));

    expect(screen.getByText("Connecting")).toBeTruthy();
  });
});
