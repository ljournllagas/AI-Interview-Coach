// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch, invalidateBootstrap } from "@/lib/api/client";

import { CareerProfilesSection, type SelectedProfileRow } from "./career-profiles-section";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);
const invalidateBootstrapMock = vi.mocked(invalidateBootstrap);

const selected: SelectedProfileRow[] = [
  {
    profileKey: "dotnet-backend-engineer",
    displayName: ".NET Backend Engineer",
    description: "Backend.",
    isPrimary: true,
    selectedAt: "2026-12-19T00:00:00Z",
  },
  {
    profileKey: "ai-engineer",
    displayName: "AI Engineer",
    description: "AI.",
    isPrimary: false,
    selectedAt: "2026-12-19T00:00:00Z",
  },
];
const allProfiles = [
  ...selected.map((row) => ({ key: row.profileKey, displayName: row.displayName, description: row.description })),
  { key: "data-engineer", displayName: "Data Engineer", description: "Data." },
];

beforeEach(() => {
  apiFetchMock.mockReset();
  invalidateBootstrapMock.mockReset();
});
afterEach(cleanup);

function bodyOf(call: number) {
  return JSON.parse(apiFetchMock.mock.calls[call][1]!.body as string);
}

describe("CareerProfilesSection", () => {
  it("makes another profile primary with the full selection set", async () => {
    apiFetchMock.mockResolvedValue({
      profiles: selected.map((row) => ({ ...row, isPrimary: row.profileKey === "ai-engineer" })),
    } as never);
    render(<CareerProfilesSection initialProfiles={selected} allProfiles={allProfiles} />);

    fireEvent.click(screen.getByRole("button", { name: "Make primary" }));

    await waitFor(() => expect(apiFetchMock).toHaveBeenCalled());
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/career-profile-selections", {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        profileKeys: ["dotnet-backend-engineer", "ai-engineer"],
        primaryProfileKey: "ai-engineer",
      }),
    });
    expect(invalidateBootstrapMock).toHaveBeenCalled();
    expect(await screen.findByRole("status")).toBeTruthy();
  });

  it("adds and removes profiles, keeping one primary and disabling removal of the last", async () => {
    apiFetchMock.mockResolvedValue({ profiles: selected } as never);
    render(<CareerProfilesSection initialProfiles={selected} allProfiles={allProfiles} />);

    fireEvent.change(screen.getByLabelText("Add a Career Profile"), {
      target: { value: "data-engineer" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Add profile" }));
    await waitFor(() => expect(apiFetchMock).toHaveBeenCalledTimes(1));
    expect(bodyOf(0)).toEqual({
      profileKeys: ["dotnet-backend-engineer", "ai-engineer", "data-engineer"],
      primaryProfileKey: "dotnet-backend-engineer",
    });

    fireEvent.click(screen.getAllByRole("button", { name: "Remove" })[0]);
    await waitFor(() => expect(apiFetchMock).toHaveBeenCalledTimes(2));
    expect(bodyOf(1)).toEqual({
      profileKeys: ["ai-engineer"],
      primaryProfileKey: "ai-engineer",
    });

    cleanup();
    render(<CareerProfilesSection initialProfiles={[selected[0]]} allProfiles={allProfiles} />);
    expect((screen.getByRole("button", { name: "Remove" }) as HTMLButtonElement).disabled).toBe(true);
  });
});
