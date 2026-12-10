// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { NotReadyError } from "@/lib/api/errors";
import { serverApiJson } from "@/lib/api/server-fetch";

import SettingsPage from "@/app/(app)/settings/page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/settings" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  useRouter: () => ({ push: vi.fn(), refresh: vi.fn() }),
}));

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn() }));

const serverApiJsonMock = vi.mocked(serverApiJson);

beforeEach(() => {
  serverApiJsonMock.mockReset();
});

afterEach(cleanup);

describe("SettingsPage", () => {
  it("renders_connecting_shell_when_not_ready", async () => {
    serverApiJsonMock.mockRejectedValue(new NotReadyError());

    render(await SettingsPage());

    expect(screen.getByText("Connecting")).toBeTruthy();
  });
});
