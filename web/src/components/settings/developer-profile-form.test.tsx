// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError, NotReadyError } from "@/lib/api/errors";

import { DeveloperProfileForm } from "./developer-profile-form";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

const profile = {
  displayName: "Ada",
  currentRole: "Engineer",
  yearsExperience: 4.5,
  defaultCareerProfileKey: null,
  defaultTargetLevel: "senior",
};

const location = { href: "" };

beforeEach(() => {
  apiFetchMock.mockReset();
  location.href = "";
  Object.defineProperty(window, "location", { value: location, writable: true, configurable: true });
});

afterEach(cleanup);

describe("DeveloperProfileForm", () => {
  it("shows_field_errors_from_400", async () => {
    apiFetchMock.mockRejectedValue(
      new ApiError(400, "One or more validation errors occurred.", undefined, {
        displayName: ["Display name must be 120 characters or fewer."],
      }),
    );

    render(<DeveloperProfileForm initialProfile={profile} />);
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() =>
      expect(screen.getByText("Display name must be 120 characters or fewer.")).toBeTruthy(),
    );
  });

  it("server_error_keeps_input", async () => {
    apiFetchMock.mockRejectedValue(new ApiError(500, "Something failed."));

    render(<DeveloperProfileForm initialProfile={profile} />);
    fireEvent.change(screen.getByLabelText("Current role"), { target: { value: "Staff Engineer" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() =>
      expect(
        screen.getByText("Couldn't save. Your changes are still here; try again."),
      ).toBeTruthy(),
    );
    expect((screen.getByLabelText("Current role") as HTMLInputElement).value).toBe("Staff Engineer");
  });

  it("not_ready_on_save_keeps_input_no_reload", async () => {
    apiFetchMock.mockRejectedValue(new NotReadyError());

    render(<DeveloperProfileForm initialProfile={profile} />);
    fireEvent.change(screen.getByLabelText("Current role"), { target: { value: "Staff Engineer" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() =>
      expect(
        screen.getByText("Couldn't save. Your changes are still here; try again."),
      ).toBeTruthy(),
    );
    expect((screen.getByLabelText("Current role") as HTMLInputElement).value).toBe("Staff Engineer");
    expect(location.href).toBe("");
  });

  it("career_profile_select_disabled", () => {
    render(<DeveloperProfileForm initialProfile={profile} />);

    const select = screen.getByLabelText("Default Career Profile") as HTMLSelectElement;

    expect(select.disabled).toBe(true);
    expect(select.value).toBe("");
    expect(screen.getByText("Career Profiles arrive in a later update.")).toBeTruthy();
  });
});
