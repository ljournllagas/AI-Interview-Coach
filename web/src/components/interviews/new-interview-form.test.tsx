// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch, invalidateBootstrap, type AiAccess } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import type { JobDescriptionSummary, ResumeSummary } from "@/lib/documents/types";
import type { InterviewEnvelope } from "@/lib/interviews/types";

import { AiAccessProvider } from "@/components/ai/ai-access-provider";

import { NewInterviewForm } from "./new-interview-form";

const push = vi.fn();

vi.mock("next/navigation", () => ({ useRouter: () => ({ push, refresh: vi.fn() }) }));

vi.mock("@/lib/api/client", () => ({
  apiFetch: vi.fn(),
  invalidateBootstrap: vi.fn(),
  getBootstrap: vi.fn(async () => ({ consentVersion: "2026-12-10" })),
}));

const apiFetchMock = vi.mocked(apiFetch);
const invalidateBootstrapMock = vi.mocked(invalidateBootstrap);

const profiles = [
  {
    key: "dotnet-backend-engineer",
    displayName: "Dotnet Backend Engineer",
    description: "Backend engineering on .NET.",
  },
  {
    key: "ai-engineer",
    displayName: "AI Engineer",
    description: "Building production systems on language models.",
  },
];

const developerProfile = {
  primaryCareerProfileKey: "dotnet-backend-engineer",
  defaultTargetLevel: "senior",
};

const jobDescriptions: JobDescriptionSummary[] = [
  {
    id: "jd-1",
    title: "Senior Engineer",
    company: null,
    status: "active",
    latestVersionNumber: 2,
    analysisStatus: "completed",
    updatedAt: "2026-12-12T00:00:00Z",
  },
];

const resumes: ResumeSummary[] = [
  {
    id: "r-1",
    displayName: "Ada Resume",
    status: "active",
    latestVersionNumber: 3,
    extractionStatus: "completed",
    analysisStatus: "completed",
    updatedAt: "2026-12-12T00:00:00Z",
  },
];

const envelope: InterviewEnvelope = {
  interview: {
    id: "interview-1",
    status: "ready",
    pausedReason: null,
    careerProfileKey: "dotnet-backend-engineer",
    profileVersionNumber: 1,
    rubricVersion: "r1",
    targetLevel: "senior",
    startingLevel: "senior",
    targetRoleTitle: "",
    mode: "interview",
    channel: "text",
    durationLimitMinutes: 60,
    activeSeconds: 0,
    coverage: [],
    reservationPhp: 12.5,
    createdAt: "2026-12-12T00:00:00Z",
    startedAt: null,
    endedAt: null,
    abandonedAt: null,
    expiredAt: null,
    lastSeenAt: null,
    jobDescriptionVersionId: null,
    jobDescriptionId: null,
    jobDescriptionName: null,
    jobDescriptionVersionNumber: null,
    resumeVersionId: null,
    resumeId: null,
    resumeName: null,
    resumeVersionNumber: null,
    resumeExpiresAt: null,
  },
  latestTurn: null,
  ended: false,
};

function renderForm() {
  return render(
    <NewInterviewForm
      account="ada@example.com"
      profiles={profiles}
      developerProfile={developerProfile}
      defaultDurationMinutes={60}
      jobDescriptions={jobDescriptions}
      resumes={resumes}
    />,
  );
}

it("submits_a_trimmed_capped_target_competency_key", async () => {
  apiFetchMock.mockImplementation(async (path: string, init?: RequestInit) => {
    if (path === "/api/v1/interviews" && init?.method === "POST") return envelope as never;
    throw new Error(`unexpected call: ${init?.method ?? "GET"} ${path}`);
  });
  const longKey = `  ${"a".repeat(140)}  `;
  render(
    <NewInterviewForm
      account="ada@example.com"
      profiles={profiles}
      developerProfile={developerProfile}
      defaultDurationMinutes={60}
      jobDescriptions={jobDescriptions}
      resumes={resumes}
      initial={{ careerProfileKey: "dotnet-backend-engineer", competencyKey: longKey }}
    />,
  );
  fireEvent.click(screen.getAllByRole("button", { name: "Review session plan" })[0]);

  await waitFor(() => expect(push).toHaveBeenCalledWith("/interviews/interview-1"));
  expect(lastPost().body).toMatchObject({ targetCompetencyKey: "a".repeat(120) });
});

it("keeps_the_setup_step_summary_at_the_12px_floor", () => {
  renderForm();

  const steps = screen.getByRole("list", { name: "Setup steps" });
  const spans = [...steps.querySelectorAll("span")];
  expect(spans.some((span) => span.className.includes("text-[11px]"))).toBe(false);
  expect(spans.filter((span) => span.className.includes("text-xs")).length).toBe(8);
});

it("renders explaining sentences at 14px while labels stay 12px", () => {
  renderForm();

  expect(
    screen.getByText("The plan is adaptive: question count is not fixed. In Interview Mode you will not see scores until the session ends.").className,
  ).toContain("text-sm");
  expect(
    screen.getByText("Scores stay hidden until the report. Closest to the real thing.").className,
  ).toContain("text-sm");
  expect(screen.getByText("Foundations and fundamentals").className).toContain("text-xs");
});

it("labels_the_session_summary_landmark", () => {
  renderForm();

  expect(screen.getByRole("complementary", { name: "Session summary" })).toBeTruthy();
});

function lastPost() {
  const call = apiFetchMock.mock.calls.find(
    ([, init]) => (init?.method ?? "GET") === "POST",
  );
  return {
    path: call?.[0],
    body: JSON.parse(String(call?.[1]?.body)) as Record<string, unknown>,
  };
}

beforeEach(() => {
  apiFetchMock.mockReset();
  invalidateBootstrapMock.mockReset();
  push.mockReset();
  sessionStorage.clear();
});

afterEach(cleanup);

describe("NewInterviewForm", () => {
  it("names_only_the_choice_that_is_missing", () => {
    render(
      <NewInterviewForm
        account="ada@example.com"
        profiles={profiles}
        developerProfile={{ primaryCareerProfileKey: "dotnet-backend-engineer", defaultTargetLevel: null }}
        defaultDurationMinutes={60}
        jobDescriptions={jobDescriptions}
        resumes={resumes}
      />,
    );

    expect(screen.getAllByText("Choose a target level to continue.")).toHaveLength(1);
    expect(
      screen.queryByText("Choose a Career Profile and a target level to continue."),
    ).toBeNull();
  });

  it("keeps_the_disabled_reason_out_of_the_mobile_start_bar", () => {
    render(
      <NewInterviewForm
        account="ada@example.com"
        profiles={profiles}
        developerProfile={{ primaryCareerProfileKey: "dotnet-backend-engineer", defaultTargetLevel: null }}
        defaultDurationMinutes={60}
        jobDescriptions={jobDescriptions}
        resumes={resumes}
      />,
    );

    const bar = document.querySelector("[data-mobile-action]");

    expect(bar?.textContent).not.toContain("to continue.");
    expect(bar?.textContent).toContain("Choose a level");
  });

  it("keeps_the_primary_action_available_below_the_booking_pass_breakpoint", () => {
    renderForm();

    const bar = document.querySelector("[data-mobile-action]");
    const summary = screen.getByRole("complementary", { name: "Session summary" });

    expect(bar?.className).toContain("xl:hidden");
    expect(bar?.className).not.toContain("sm:hidden");
    expect(within(bar as HTMLElement).getByRole("button", { name: /Review session plan/ })).toBeTruthy();
    expect(
      within(summary).getByRole("button", { name: /Review session plan/ }).className,
    ).toContain("xl:inline-flex");
  });

  it("labels_the_mode_and_channel_groups_on_screen", () => {
    renderForm();

    for (const name of ["Mode", "Channel"]) {
      const group = screen.getByRole("group", { name });
      const legend = within(group).getByText(name, { selector: "legend" });

      expect(legend.className).not.toContain("sr-only");
    }
  });

  it("explains_an_empty_profile_list_and_offers_no_start", () => {
    render(
      <NewInterviewForm
        account="ada@example.com"
        profiles={[]}
        developerProfile={developerProfile}
        defaultDurationMinutes={60}
        jobDescriptions={jobDescriptions}
        resumes={resumes}
      />,
    );

    expect(screen.getByText("No Career Profiles are published")).toBeTruthy();
    expect(screen.getByText(/publish-career-profiles/)).toBeTruthy();
    expect(screen.getByRole("button", { name: "Check again" })).toBeTruthy();
    expect(screen.queryByRole("button", { name: /Review session plan/ })).toBeNull();
  });

  it("uses_the_setup_choices_carried_back_from_the_review", () => {
    render(
      <NewInterviewForm
        account="ada@example.com"
        profiles={profiles}
        developerProfile={developerProfile}
        defaultDurationMinutes={60}
        jobDescriptions={jobDescriptions}
        resumes={resumes}
        initial={{
          careerProfileKey: "ai-engineer",
          targetLevel: "mid",
          durationMinutes: 30,
          mode: "learning",
          channel: "voice",
          targetRoleTitle: "Staff Engineer",
          jobDescriptionId: "jd-1",
          resumeId: "r-1",
        }}
      />,
    );

    expect(
      (screen.getByRole("radio", { name: /AI Engineer/ }) as HTMLInputElement).checked,
    ).toBe(true);
    expect((screen.getByRole("radio", { name: /^Mid-level/ }) as HTMLInputElement).checked).toBe(
      true,
    );
    expect(
      (screen.getByRole("radio", { name: /30 minutes/ }) as HTMLInputElement).checked,
    ).toBe(true);
    expect((screen.getByRole("radio", { name: /Learning/ }) as HTMLInputElement).checked).toBe(true);
    expect(
      (screen.getByRole("radio", { name: /Speak with the interviewer/ }) as HTMLInputElement).checked,
    ).toBe(true);
    expect((screen.getByLabelText("Target role title") as HTMLInputElement).value).toBe(
      "Staff Engineer",
    );
    expect((screen.getByLabelText("Job description") as HTMLSelectElement).value).toBe("jd-1");
    expect((screen.getByLabelText("Resume") as HTMLSelectElement).value).toBe("r-1");
  });

  it("keeps_the_setup_in_a_draft_when_the_form_is_left", () => {
    const first = renderForm();
    fireEvent.click(screen.getByRole("radio", { name: /30 minutes/ }));
    first.unmount();

    renderForm();

    expect(
      (screen.getByRole("radio", { name: /30 minutes/ }) as HTMLInputElement).checked,
    ).toBe(true);
    expect(screen.getByText("Restored your unsaved setup.")).toBeTruthy();
  });

  it("does_not_restore_the_draft_of_another_account", () => {
    const first = renderForm();
    fireEvent.click(screen.getByRole("radio", { name: /30 minutes/ }));
    first.unmount();

    render(
      <NewInterviewForm
        account="grace@example.com"
        profiles={profiles}
        developerProfile={developerProfile}
        defaultDurationMinutes={60}
        jobDescriptions={jobDescriptions}
        resumes={resumes}
      />,
    );

    expect(screen.queryByText("Restored your unsaved setup.")).toBeNull();
  });

  it("keeps_a_saved_draft_when_a_plan_link_fills_the_form", async () => {
    apiFetchMock.mockResolvedValue(envelope as never);
    const first = renderForm();
    fireEvent.click(screen.getByRole("radio", { name: /15 minutes/ }));
    first.unmount();
    const saved = sessionStorage.getItem("unsaved-draft:new-interview:ada@example.com");

    render(
      <NewInterviewForm
        account="ada@example.com"
        profiles={profiles}
        developerProfile={developerProfile}
        defaultDurationMinutes={60}
        jobDescriptions={jobDescriptions}
        resumes={resumes}
        initial={{ durationMinutes: 30, mode: "learning" }}
        fromPlan
      />,
    );

    expect((screen.getByRole("radio", { name: /30 minutes/ }) as HTMLInputElement).checked).toBe(true);
    expect(screen.queryByText("Restored your unsaved setup.")).toBeNull();
    expect(saved).toContain('"durationMinutes":15');
    expect(sessionStorage.getItem("unsaved-draft:new-interview:ada@example.com")).toBe(saved);

    fireEvent.click(screen.getAllByRole("button", { name: "Review session plan" })[0]);
    await waitFor(() => expect(push).toHaveBeenCalled());
    expect(sessionStorage.getItem("unsaved-draft:new-interview:ada@example.com")).toBe(saved);
  });

  it("preselects_the_developer_profile_defaults_and_settings_duration", () => {
    renderForm();

    expect(
      (screen.getByRole("radio", { name: /Dotnet Backend Engineer/ }) as HTMLInputElement).checked,
    ).toBe(true);
    expect((screen.getByRole("radio", { name: /^Senior/ }) as HTMLInputElement).checked).toBe(true);
    expect(
      (screen.getByRole("radio", { name: /60 minutes/ }) as HTMLInputElement).checked,
    ).toBe(true);
  });

  it("defaults_to_text_and_offers_voice", () => {
    renderForm();

    expect(
      (screen.getByRole("radio", { name: /Type your answers/ }) as HTMLInputElement).checked,
    ).toBe(true);
    expect(screen.getByRole("radio", { name: /Speak with the interviewer/ }).hasAttribute("disabled")).toBe(false);
  });

  it("submits_voice_channel_when_voice_selected", async () => {
    apiFetchMock.mockImplementation(async (path: string, init?: RequestInit) => {
      if (path === "/api/v1/interviews" && init?.method === "POST") {
        return envelope as never;
      }
      throw new Error(`unexpected call: ${init?.method ?? "GET"} ${path}`);
    });

    renderForm();
    fireEvent.click(screen.getByRole("radio", { name: /Speak with the interviewer/ }));
    fireEvent.click(screen.getAllByRole("button", { name: "Review session plan" })[0]);

    await waitFor(() => expect(push).toHaveBeenCalledWith("/interviews/interview-1"));
    expect(lastPost().body).toMatchObject({ channel: "voice" });
  });

  it("makes_both_documents_selectable", () => {
    renderForm();

    const jobDescription = screen.getByLabelText("Job description") as HTMLSelectElement;
    expect([...jobDescription.options].map((option) => option.textContent)).toEqual([
      "None",
      "Senior Engineer",
    ]);

    const resume = screen.getByLabelText("Resume") as HTMLSelectElement;
    expect([...resume.options].map((option) => option.textContent)).toEqual([
      "None",
      "Ada Resume",
    ]);
  });

  it("resolves_the_latest_document_versions_creates_and_navigates", async () => {
    apiFetchMock.mockImplementation(async (path: string, init?: RequestInit) => {
      if (path === "/api/v1/job-descriptions/jd-1") {
        return { id: "jd-1", latestVersion: { id: "jdv-2" } } as never;
      }
      if (path === "/api/v1/resumes/r-1") {
        return { id: "r-1", latestVersion: { id: "rv-3" } } as never;
      }
      if (path === "/api/v1/interviews" && init?.method === "POST") {
        return envelope as never;
      }
      throw new Error(`unexpected call: ${init?.method ?? "GET"} ${path}`);
    });

    renderForm();
    fireEvent.change(screen.getByLabelText("Job description"), { target: { value: "jd-1" } });
    fireEvent.change(screen.getByLabelText("Resume"), { target: { value: "r-1" } });
    fireEvent.change(screen.getByLabelText("Target role title"), {
      target: { value: "Staff Engineer" },
    });
    fireEvent.click(screen.getAllByRole("button", { name: "Review session plan" })[0]);

    await waitFor(() =>
      expect(push).toHaveBeenCalledWith("/interviews/interview-1?jd=jd-1&resume=r-1"),
    );

    const { path, body } = lastPost();
    expect(path).toBe("/api/v1/interviews");
    expect(body).toMatchObject({
      careerProfileKey: "dotnet-backend-engineer",
      targetLevel: "senior",
      mode: "interview",
      channel: "text",
      durationLimitMinutes: 60,
      jobDescriptionVersionId: "jdv-2",
      resumeVersionId: "rv-3",
      targetRoleTitle: "Staff Engineer",
    });
    expect(invalidateBootstrapMock).toHaveBeenCalled();
  });

  it("stays_idle_on_the_button_while_the_consent_dialog_waits", async () => {
    apiFetchMock.mockRejectedValue(
      new ApiError(403, "AI consent is required.", "CONSENT_REQUIRED"),
    );

    renderForm();
    fireEvent.click(screen.getAllByRole("button", { name: "Review session plan" })[0]);

    expect(await screen.findByRole("dialog")).toBeTruthy();
    const pendingButton = screen.getAllByRole("button", {
      name: "Review session plan",
      hidden: true,
    })[0];
    expect(pendingButton.textContent).toBe("Review session plan");
    expect(pendingButton.querySelector(".animate-spin")).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));
    await waitFor(() =>
      expect(screen.queryByRole("dialog")).toBeNull(),
    );
    await waitFor(() => expect(document.activeElement).toBe(pendingButton));
  });

  it("shows_the_already_active_message_verbatim", async () => {
    apiFetchMock.mockRejectedValue(
      new ApiError(
        409,
        "Finish or abandon your open interview first.",
        "INTERVIEW_ALREADY_ACTIVE",
      ),
    );

    renderForm();
    fireEvent.click(screen.getAllByRole("button", { name: "Review session plan" })[0]);

    expect(
      await screen.findByText("Finish or abandon your open interview first."),
    ).toBeTruthy();
    expect(push).not.toHaveBeenCalled();
  });

  it("redirects_to_the_open_interview_after_a_lost_create_response", async () => {
    apiFetchMock.mockImplementation(async (path: string, init?: RequestInit) => {
      if (path === "/api/v1/interviews" && (init?.method ?? "GET") === "GET") {
        return [
          {
            id: "open-1",
            status: "active",
            careerProfileKey: "ai-engineer",
            targetLevel: "mid",
            mode: "interview",
            channel: "text",
            durationLimitMinutes: 30,
            activeSeconds: 10,
            createdAt: "2026-12-12T00:00:00Z",
            updatedAt: "2026-12-12T00:01:00Z",
          },
        ] as never;
      }

      throw new ApiError(
        409,
        "Finish or abandon your open interview first.",
        "INTERVIEW_ALREADY_ACTIVE",
      );
    });

    renderForm();
    fireEvent.click(screen.getAllByRole("button", { name: "Review session plan" })[0]);

    await waitFor(() => expect(push).toHaveBeenCalledWith("/interviews/open-1"));
  });

  it("renders_profile_neutral_coding_note", () => {
    renderForm();

    expect(
      screen.getByText(
        "Text interviews can include a code exercise with static review only where the Career Profile declares a coding capability. Voice interviews stay conversation-only.",
      ),
    ).toBeTruthy();
    expect(screen.queryByText(/Text interviews for \.NET roles/)).toBeNull();
  });

  it("renders_api_profile_descriptions_in_profile_cards", () => {
    renderForm();

    expect(screen.getAllByText("Backend engineering on .NET.").length).toBeGreaterThan(0);
    expect(screen.getByText("Building production systems on language models.")).toBeTruthy();
    expect(screen.queryByText(/LLM integration, RAG/)).toBeNull();
  });

  it("profile_tiles_keep_one_height_and_show_the_selected_description_below_the_grid", () => {
    const { container } = renderForm();

    const tiles = [...container.querySelectorAll<HTMLLabelElement>("label[data-profile-accent]")];
    expect(tiles.length).toBeGreaterThan(1);
    // Every tile carries its description only for screen readers, so no tile grows when picked.
    for (const tile of tiles) {
      const description = tile.querySelector("span.sr-only");
      expect(description).not.toBeNull();
    }
    const below = container.querySelector("[data-selected-profile-description]") as HTMLElement;
    expect(below.getAttribute("aria-hidden")).toBe("true");
    const profileRadios = [
      ...container.querySelectorAll<HTMLInputElement>('input[name="career-profile"]'),
    ];
    const selected = profileRadios.find((radio) => radio.checked)!;
    const selectedProfile = profiles.find((profile) => profile.key === selected.value)!;
    expect(below.textContent).toBe(selectedProfile.description);

    const other = profileRadios.find((radio) => radio !== selected)!;
    fireEvent.click(other);
    expect(below.textContent).toBe(profiles.find((profile) => profile.key === other.value)!.description);
  });

  it("replace_the_form_with_an_unlock_gate_in_limited_mode", () => {
    const limited: AiAccess = {
      keyState: "missing",
      keySource: "none",
      maskedKey: null,
      tier: null,
      limitedMode: true,
      aiAvailable: false,
    };
    const { container } = render(
      <AiAccessProvider initialAiAccess={limited} initialAiConsentState="current">
        <NewInterviewForm
          account="ada@example.com"
          profiles={profiles}
          developerProfile={developerProfile}
          defaultDurationMinutes={60}
          jobDescriptions={jobDescriptions}
          resumes={resumes}
        />
      </AiAccessProvider>,
    );

    expect(
      screen.getByRole("heading", { name: "Unlock AI interviews with a Gemini API key" }),
    ).toBeTruthy();
    // The limited-mode message is said once: the badge names it, one sentence explains it.
    expect(screen.getAllByText(/You're in limited mode/)).toHaveLength(1);
    expect(screen.getByText("Limited mode")).toBeTruthy();
    expect(screen.getByText(/key-free interview drills/)).toBeTruthy();
    const addKey = screen.getByRole("link", { name: "Add Gemini API key" });
    expect(addKey.getAttribute("href")).toBe("/settings#gemini-key");
    expect(addKey.className.split(/\s+/)).toContain("bg-primary");
    expect(screen.getByRole("link", { name: "See a sample report" }).getAttribute("href")).toBe(
      "/sample-report?from=key",
    );
    expect(
      screen.getByRole("link", { name: "Open Interview Drills" }).getAttribute("href"),
    ).toBe("/drills?profile=dotnet-backend-engineer");
    expect(screen.getByRole("link", { name: "Open Study" }).getAttribute("href")).toBe("/study");
    expect(screen.getByRole("link", { name: "Open Coding Lab" }).getAttribute("href")).toBe(
      "/coding",
    );
    expect(
      screen.getByRole("link", { name: "Get a Gemini API key" }).getAttribute("href"),
    ).toBe("https://aistudio.google.com/apikey");
    // The fillable form and the stage notice are gone so nobody fills a blocked sheet.
    expect(container.querySelector("#new-interview-form")).toBeNull();
    expect(screen.queryByRole("button", { name: /Review session plan/ })).toBeNull();
    expect(container.querySelector(".stage-panel")).toBeNull();
  });

  it("points_an_interview_only_profile_at_its_learning_map_instead_of_coding_lab", () => {
    const limited: AiAccess = {
      keyState: "missing",
      keySource: "none",
      maskedKey: null,
      tier: null,
      limitedMode: true,
      aiAvailable: false,
    };
    render(
      <AiAccessProvider initialAiAccess={limited} initialAiConsentState="current">
        <NewInterviewForm
          account="ada@example.com"
          profiles={[
            ...profiles,
            {
              key: "engineering-manager",
              displayName: "Engineering Manager",
              description: "Leads engineering teams.",
            },
          ]}
          developerProfile={{
            primaryCareerProfileKey: "engineering-manager",
            defaultTargetLevel: "mid",
          }}
          defaultDurationMinutes={60}
          jobDescriptions={jobDescriptions}
          resumes={resumes}
          codingProfileKeys={["dotnet-backend-engineer"]}
        />
      </AiAccessProvider>,
    );

    expect(screen.getByText(/Career Profiles stay available without one/)).toBeTruthy();
    expect(screen.queryByRole("link", { name: "Open Coding Lab" })).toBeNull();
    expect(
      screen.getByRole("link", { name: "Explore Career Profile" }).getAttribute("href"),
    ).toBe("/career-profiles?profile=engineering-manager");
    expect(
      screen.getByRole("link", { name: "Open Interview Drills" }).getAttribute("href"),
    ).toBe("/drills?profile=engineering-manager");
  });

  it("points_consent_only_blockers_at_privacy_settings_in_the_gate", () => {
    const activeKey: AiAccess = {
      keyState: "active",
      keySource: "personal",
      maskedKey: "••••••••1234",
      tier: "paid",
      limitedMode: false,
      aiAvailable: false,
    };
    render(
      <AiAccessProvider initialAiAccess={activeKey} initialAiConsentState="outdated">
        <NewInterviewForm
          account="ada@example.com"
          profiles={profiles}
          developerProfile={developerProfile}
          defaultDurationMinutes={60}
          jobDescriptions={jobDescriptions}
          resumes={resumes}
        />
      </AiAccessProvider>,
    );

    expect(
      screen.getByRole("heading", { name: "Accept the AI privacy notice to start an interview" }),
    ).toBeTruthy();
    expect(screen.getByRole("link", { name: "Accept AI consent" }).getAttribute("href")).toBe(
      "/settings#privacy",
    );
    expect(screen.queryByRole("link", { name: "Add Gemini API key" })).toBeNull();
  });

  it("links_selected_profile_to_explorer_with_valid_level_only", () => {
    render(
      <NewInterviewForm
        account="ada@example.com"
        profiles={profiles}
        developerProfile={developerProfile}
        defaultDurationMinutes={60}
        jobDescriptions={jobDescriptions}
        resumes={resumes}
      />,
    );

    expect(
      screen.getByRole("link", { name: "Explore this Career Profile" }).getAttribute("href"),
    ).toBe("/career-profiles?profile=dotnet-backend-engineer&level=senior");
    expect(screen.queryByText("Typical coverage")).toBeNull();

    cleanup();
    render(
      <NewInterviewForm
        account="ada@example.com"
        profiles={profiles}
        developerProfile={developerProfile}
        defaultDurationMinutes={60}
        jobDescriptions={jobDescriptions}
        resumes={resumes}
        initial={{ careerProfileKey: "ai-engineer", targetLevel: "ai_assessed" }}
      />,
    );

    expect(
      screen.getByRole("link", { name: "Explore this Career Profile" }).getAttribute("href"),
    ).toBe("/career-profiles?profile=ai-engineer");
  });
});

describe("NewInterviewForm link values", () => {
  const storageKey = "unsaved-draft:new-interview:ada@example.com";

  function renderLinked(
    initial?: Parameters<typeof NewInterviewForm>[0]["initial"],
    selectedCareerProfileKeys?: string[],
  ) {
    return render(
      <NewInterviewForm
        account="ada@example.com"
        profiles={profiles}
        developerProfile={{ ...developerProfile, selectedCareerProfileKeys }}
        defaultDurationMinutes={60}
        jobDescriptions={jobDescriptions}
        resumes={resumes}
        initial={initial}
      />,
    );
  }

  const radio = (name: RegExp) => screen.getByRole("radio", { name }) as HTMLInputElement;

  /** Leaves a draft behind: opens the page with these link values and makes these choices. */
  function leaveDraft(initial: Parameters<typeof renderLinked>[0], ...choices: RegExp[]) {
    const page = renderLinked(initial);
    for (const choice of choices) fireEvent.click(radio(choice));
    page.unmount();
  }

  it("selects_a_published_profile_that_the_learner_has_not_selected", () => {
    renderLinked({ careerProfileKey: "ai-engineer" }, ["dotnet-backend-engineer"]);

    expect(radio(/AI Engineer/).checked).toBe(true);
    expect(radio(/Dotnet Backend Engineer/)).toBeTruthy();
  });

  it("gives_a_link_value_priority_over_a_draft_made_without_it", () => {
    leaveDraft(undefined, /^Mid-level/, /30 minutes/);

    renderLinked({ targetLevel: "senior" });

    expect(radio(/^Senior/).checked).toBe(true);
    expect(radio(/30 minutes/).checked).toBe(true);
  });

  it.each([
    ["the_same_link", { targetLevel: "senior" }],
    ["no_link", undefined],
  ])("keeps_the_choice_made_after_the_link_when_opened_with_%s", (_, initial) => {
    leaveDraft({ targetLevel: "senior" }, /^Mid-level/);

    renderLinked(initial);

    expect(radio(/^Mid-level/).checked).toBe(true);
  });

  it("gives_a_new_link_value_priority_over_the_draft", () => {
    leaveDraft({ targetLevel: "senior" }, /30 minutes/);

    renderLinked({ targetLevel: "architect" });

    expect(radio(/^Architect/).checked).toBe(true);
    expect(radio(/30 minutes/).checked).toBe(true);
  });

  it("records_the_valid_link_values_in_the_draft", () => {
    leaveDraft(
      { careerProfileKey: "ai-engineer", targetLevel: "senior", durationMinutes: 7, mode: "learning" },
      /30 minutes/,
    );

    expect(JSON.parse(sessionStorage.getItem(storageKey)!).link).toEqual({
      careerProfileKey: "ai-engineer",
      targetLevel: "senior",
      mode: "learning",
    });
  });
});

describe("NewInterviewForm format", () => {
  const availability = [{ careerProfileKey: "dotnet-backend-engineer", levels: ["senior", "architect"] }];
  const unavailable = "A design round is not available for this Career Profile and level.";

  function renderWith(props: Partial<React.ComponentProps<typeof NewInterviewForm>> = {}) {
    return render(
      <NewInterviewForm
        account="ada@example.com"
        profiles={profiles}
        developerProfile={{ primaryCareerProfileKey: "dotnet-backend-engineer", defaultTargetLevel: "senior" }}
        defaultDurationMinutes={60}
        jobDescriptions={jobDescriptions}
        resumes={resumes}
        designAvailability={availability}
        {...props}
      />,
    );
  }
  const radio = (name: RegExp | string) => screen.getByRole("radio", { name }) as HTMLInputElement;
  const submitButtons = () => screen.getAllByRole("button", { name: "Review session plan" }) as HTMLButtonElement[];

  it("offers_no_format_choice_when_no_profile_has_a_design_round", () => {
    renderWith({ designAvailability: [], initial: { format: "design_round" } });

    expect(screen.queryByRole("group", { name: "Format" })).toBeNull();
    expect(radio(/^Voice/)).toBeTruthy();
    expect(screen.queryByText(unavailable)).toBeNull();
  });

  it("limits_a_design_round_to_text_and_its_durations_and_preselects_45", async () => {
    apiFetchMock.mockResolvedValue(envelope as never);
    renderWith({ initial: { channel: "voice" } });
    expect(radio(/^Standard/).checked).toBe(true);

    fireEvent.click(radio(/^Design round/));

    expect(screen.queryByRole("radio", { name: /^Voice/ })).toBeNull();
    expect(radio(/^Text/).checked).toBe(true);
    const durations = within(screen.getByRole("group", { name: "Duration" })).getAllByRole("radio") as HTMLInputElement[];
    expect(durations.map((input) => input.value)).toEqual(["30", "45", "60"]);
    expect(radio(/45 minutes/).checked).toBe(true);

    fireEvent.click(submitButtons()[0]);
    await waitFor(() => expect(push).toHaveBeenCalled());
    expect(lastPost().body).toMatchObject({ format: "design_round", channel: "text", durationLimitMinutes: 45 });
  });

  it("sends_no_format_for_a_standard_interview", async () => {
    apiFetchMock.mockResolvedValue(envelope as never);
    renderWith();

    fireEvent.click(submitButtons()[0]);

    await waitFor(() => expect(push).toHaveBeenCalled());
    expect(lastPost().body).not.toHaveProperty("format");
  });

  it("keeps_the_duration_a_design_round_link_gives", () => {
    renderWith({ initial: { format: "design_round", durationMinutes: 30 } });

    expect(radio(/^Design round/).checked).toBe(true);
    expect(radio(/30 minutes/).checked).toBe(true);
  });

  it("says_why_a_design_round_cannot_be_used_and_offers_no_submit", () => {
    renderWith({ initial: { format: "design_round" } });
    expect(screen.queryByText(unavailable)).toBeNull();

    fireEvent.click(radio(/^Junior/));

    expect(screen.getAllByText(unavailable).length).toBeGreaterThan(0);
    expect(submitButtons().every((button) => button.disabled)).toBe(true);

    fireEvent.click(radio(/^Standard/));
    expect(screen.queryByText(unavailable)).toBeNull();
    expect(submitButtons()[0].disabled).toBe(false);
  });

  it("keeps_the_format_in_the_draft", () => {
    const first = renderWith();
    fireEvent.click(radio(/^Design round/));
    first.unmount();

    renderWith();

    expect(radio(/^Design round/).checked).toBe(true);
  });

  it("selects_standard_for_a_link_with_setup_values_and_no_format", () => {
    const first = renderWith();
    fireEvent.click(radio(/^Design round/));
    first.unmount();

    renderWith({ initial: { careerProfileKey: "dotnet-backend-engineer" } });

    expect(radio(/^Standard/).checked).toBe(true);
  });
});
