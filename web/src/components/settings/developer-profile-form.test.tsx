// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError, NotReadyError } from "@/lib/api/errors";
import { writeDraft } from "@/lib/unsaved-drafts";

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

const profiles = [
  { key: "ai-engineer", displayName: "AI Engineer" },
  { key: "dotnet-backend-engineer", displayName: ".NET Backend Engineer" },
];

const account = "ada@example.com";

const location = { href: "" };

beforeEach(() => {
  apiFetchMock.mockReset();
  sessionStorage.clear();
  location.href = "";
  Object.defineProperty(window, "location", { value: location, writable: true, configurable: true });
});

afterEach(cleanup);

describe("DeveloperProfileForm", () => {
  it("labels_the_mid_target_level_consistently", () => {
    render(<DeveloperProfileForm initialProfile={profile} careerProfiles={profiles} account={account} />);

    expect(screen.getByRole("option", { name: "Mid-level" })).toBeTruthy();
    expect(screen.queryByRole("option", { name: "Mid" })).toBeNull();
  });

  it("brings_back_edits_left_unsaved_in_this_tab", async () => {
    writeDraft(`settings-profile:${account}`, {
      displayName: "Ada Lovelace",
      currentRole: "Engineer",
      yearsExperience: "4.5",
      careerProfileKey: "",
      defaultTargetLevel: "senior",
    });

    render(<DeveloperProfileForm initialProfile={profile} careerProfiles={profiles} account={account} />);

    await waitFor(() =>
      expect((screen.getByLabelText("Display name") as HTMLInputElement).value).toBe(
        "Ada Lovelace",
      ),
    );
    expect(screen.getByText("Unsaved changes")).toBeTruthy();
    expect(screen.getByText("Restored your unsaved changes")).toBeTruthy();
  });

  it("clears_the_restored_status_after_saving", async () => {
    apiFetchMock.mockResolvedValue(undefined as never);
    writeDraft(`settings-profile:${account}`, {
      displayName: "Ada Lovelace",
      currentRole: "Engineer",
      yearsExperience: "4.5",
      careerProfileKey: "",
      defaultTargetLevel: "senior",
    });

    render(<DeveloperProfileForm initialProfile={profile} careerProfiles={profiles} account={account} />);

    expect(screen.getByText("Restored your unsaved changes")).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Save profile" }));

    await waitFor(() => expect(screen.queryByText("Restored your unsaved changes")).toBeNull());
  });

  it("ignores_a_draft_written_for_another_account", async () => {
    writeDraft("settings-profile:other@example.com", {
      displayName: "Someone Else",
      currentRole: "Engineer",
      yearsExperience: "4.5",
      careerProfileKey: "",
      defaultTargetLevel: "senior",
    });

    render(<DeveloperProfileForm initialProfile={profile} careerProfiles={profiles} account={account} />);

    expect((screen.getByLabelText("Display name") as HTMLInputElement).value).toBe("Ada");
    expect(screen.queryByText("Restored your unsaved changes")).toBeNull();
  });

  it("drops_the_draft_once_the_edits_are_saved", async () => {
    apiFetchMock.mockResolvedValue(undefined as never);

    render(<DeveloperProfileForm initialProfile={profile} careerProfiles={profiles} account={account} />);
    fireEvent.change(screen.getByLabelText("Current role"), { target: { value: "Staff Engineer" } });
    await waitFor(() => expect(sessionStorage.length).toBeGreaterThan(0));

    fireEvent.click(screen.getByRole("button", { name: "Save profile" }));

    await waitFor(() => expect(sessionStorage.length).toBe(0));
  });

  it("shows_field_errors_from_400", async () => {
    apiFetchMock.mockRejectedValue(
      new ApiError(400, "One or more validation errors occurred.", undefined, {
        displayName: ["Display name must be 120 characters or fewer."],
      }),
    );

    render(<DeveloperProfileForm initialProfile={profile} careerProfiles={profiles} account={account} />);
    fireEvent.change(screen.getByLabelText("Display name"), { target: { value: "Ada L" } });
    fireEvent.click(screen.getByRole("button", { name: "Save profile" }));

    await waitFor(() =>
      expect(screen.getByText("Display name must be 120 characters or fewer.")).toBeTruthy(),
    );
    const field = screen.getByLabelText("Display name");
    expect(field.getAttribute("aria-invalid")).toBe("true");
    expect(field.getAttribute("aria-describedby")).toBe("displayName-error");
    expect(document.getElementById("displayName-error")?.getAttribute("role")).toBe("alert");
  });

  it("validates_years_out_of_range_inline_without_calling_the_api", async () => {
    render(<DeveloperProfileForm initialProfile={profile} careerProfiles={profiles} account={account} />);
    const years = screen.getByLabelText("Years of experience") as HTMLInputElement;
    fireEvent.change(years, { target: { value: "99" } });
    fireEvent.click(screen.getByRole("button", { name: "Save profile" }));

    const alert = await screen.findByRole("alert");
    expect(alert.textContent).toContain(
      "Years of experience must be between 0 and 60 with at most one decimal place.",
    );
    expect(years.getAttribute("aria-invalid")).toBe("true");
    expect(years.getAttribute("aria-describedby")).toBe("yearsExperience-error");
    expect(document.activeElement).toBe(years);
    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it("validates_years_precision_inline_and_clears_the_error_on_edit", async () => {
    render(<DeveloperProfileForm initialProfile={profile} careerProfiles={profiles} account={account} />);
    const years = screen.getByLabelText("Years of experience") as HTMLInputElement;
    fireEvent.change(years, { target: { value: "4.55" } });
    fireEvent.click(screen.getByRole("button", { name: "Save profile" }));

    expect(
      await screen.findByText(
        "Years of experience must be between 0 and 60 with at most one decimal place.",
      ),
    ).toBeTruthy();
    expect(apiFetchMock).not.toHaveBeenCalled();

    fireEvent.change(years, { target: { value: "4.5" } });
    expect(
      screen.queryByText(
        "Years of experience must be between 0 and 60 with at most one decimal place.",
      ),
    ).toBeNull();
    expect(years.getAttribute("aria-invalid")).toBeNull();
  });

  it("server_error_keeps_input", async () => {
    apiFetchMock.mockRejectedValue(new ApiError(500, "Something failed."));

    render(<DeveloperProfileForm initialProfile={profile} careerProfiles={profiles} account={account} />);
    fireEvent.change(screen.getByLabelText("Current role"), { target: { value: "Staff Engineer" } });
    fireEvent.click(screen.getByRole("button", { name: "Save profile" }));

    await waitFor(() =>
      expect(
        screen.getByText("Couldn't save. Your changes are still here; try again."),
      ).toBeTruthy(),
    );
    expect((screen.getByLabelText("Current role") as HTMLInputElement).value).toBe("Staff Engineer");
  });

  it("not_ready_on_save_keeps_input_no_reload", async () => {
    apiFetchMock.mockRejectedValue(new NotReadyError());

    render(<DeveloperProfileForm initialProfile={profile} careerProfiles={profiles} account={account} />);
    fireEvent.change(screen.getByLabelText("Current role"), { target: { value: "Staff Engineer" } });
    fireEvent.click(screen.getByRole("button", { name: "Save profile" }));

    await waitFor(() =>
      expect(
        screen.getByText("Couldn't save. Your changes are still here; try again."),
      ).toBeTruthy(),
    );
    expect((screen.getByLabelText("Current role") as HTMLInputElement).value).toBe("Staff Engineer");
    expect(location.href).toBe("");
  });

  it("lists_profiles_and_none", async () => {
    render(<DeveloperProfileForm initialProfile={profile} careerProfiles={profiles} account={account} />);

    const select = screen.getByLabelText("Default Career Profile") as HTMLSelectElement;

    expect(Array.from(select.options).map((option) => option.text)).toEqual([
      "None",
      "AI Engineer",
      ".NET Backend Engineer",
    ]);
    expect(select.disabled).toBe(false);
    expect(screen.queryByText("Career Profiles arrive in a later update.")).toBeNull();
  });

  it("submits_chosen_key", async () => {
    apiFetchMock.mockResolvedValue(profile);

    render(<DeveloperProfileForm initialProfile={profile} careerProfiles={profiles} account={account} />);
    fireEvent.change(screen.getByLabelText("Default Career Profile"), {
      target: { value: "dotnet-backend-engineer" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Save profile" }));

    await waitFor(() => expect(apiFetchMock).toHaveBeenCalled());
    const body = JSON.parse(apiFetchMock.mock.calls[0][1]!.body as string);
    expect(body.defaultCareerProfileKey).toBe("dotnet-backend-engineer");
  });

  it("none_sends_null", async () => {
    apiFetchMock.mockResolvedValue(profile);

    render(
      <DeveloperProfileForm
        initialProfile={{ ...profile, defaultCareerProfileKey: "ai-engineer" }}
        careerProfiles={profiles}
        account={account}
      />,
    );
    fireEvent.change(screen.getByLabelText("Default Career Profile"), { target: { value: "" } });
    fireEvent.click(screen.getByRole("button", { name: "Save profile" }));

    await waitFor(() => expect(apiFetchMock).toHaveBeenCalled());
    const body = JSON.parse(apiFetchMock.mock.calls[0][1]!.body as string);
    expect(body.defaultCareerProfileKey).toBeNull();
  });

  it("stale_key_shows_no_longer_available_and_is_sent_back", async () => {
    apiFetchMock.mockResolvedValue(profile);

    render(
      <DeveloperProfileForm
        initialProfile={{ ...profile, defaultCareerProfileKey: "legacy-key" }}
        careerProfiles={profiles}
        account={account}
      />,
    );
    const select = screen.getByLabelText("Default Career Profile") as HTMLSelectElement;

    expect(select.selectedOptions[0].text).toBe("No longer available");
    expect(select.value).toBe("legacy-key");

    fireEvent.change(screen.getByLabelText("Current role"), { target: { value: "Staff Engineer" } });
    fireEvent.click(screen.getByRole("button", { name: "Save profile" }));

    await waitFor(() => expect(apiFetchMock).toHaveBeenCalled());
    const body = JSON.parse(apiFetchMock.mock.calls[0][1]!.body as string);
    expect(body.defaultCareerProfileKey).toBe("legacy-key");
  });

  it("load_failure_disables_selector_and_keeps_stored_key", async () => {
    apiFetchMock.mockResolvedValue(profile);

    render(
      <DeveloperProfileForm
        initialProfile={{ ...profile, defaultCareerProfileKey: "ai-engineer" }}
        careerProfiles={null}
        account={account}
      />,
    );
    const select = screen.getByLabelText("Default Career Profile") as HTMLSelectElement;

    expect(select.disabled).toBe(true);
    expect(select.selectedOptions[0].text).toBe("ai-engineer");
    expect(screen.queryByText("No longer available")).toBeNull();
    expect(screen.getByText("Career Profiles couldn't be loaded.")).toBeTruthy();

    fireEvent.change(screen.getByLabelText("Current role"), { target: { value: "Staff Engineer" } });
    fireEvent.click(screen.getByRole("button", { name: "Save profile" }));

    await waitFor(() => expect(apiFetchMock).toHaveBeenCalled());
    const body = JSON.parse(apiFetchMock.mock.calls[0][1]!.body as string);
    expect(body.defaultCareerProfileKey).toBe("ai-engineer");
    expect(body.currentRole).toBe("Staff Engineer");
  });

  it("marks_unsaved_edits_and_guards_the_unload", async () => {
    render(<DeveloperProfileForm initialProfile={profile} careerProfiles={profiles} account={account} />);

    const save = screen.getByRole("button", { name: "Save profile" }) as HTMLButtonElement;
    expect(save.disabled).toBe(true);
    expect(screen.queryByText("Unsaved changes")).toBeNull();

    fireEvent.change(screen.getByLabelText("Current role"), { target: { value: "Staff Engineer" } });

    expect((screen.getByRole("button", { name: "Save profile" }) as HTMLButtonElement).disabled).toBe(
      false,
    );
    expect(screen.getByText("Unsaved changes")).toBeTruthy();

    const unload = new Event("beforeunload", { cancelable: true });
    window.dispatchEvent(unload);
    expect(unload.defaultPrevented).toBe(true);
  });
});
