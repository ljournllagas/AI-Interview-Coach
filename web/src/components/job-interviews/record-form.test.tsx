// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { ApiError } from "@/lib/api/errors";
import { interviewRecord, recordQuestion } from "@/lib/job-interviews/test-data";
import type { InterviewRecord } from "@/lib/job-interviews/types";

import { RecordForm, RecordReadOnly } from "./record-form";

const push = vi.fn();
vi.mock("next/navigation", () => ({ useRouter: () => ({ push, refresh: vi.fn() }) }));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

const profiles = [
  { key: "ai-engineer", displayName: "AI Engineer" },
  { key: "dotnet-backend-engineer", displayName: "Dotnet Backend Engineer" },
];

const competencies = [
  { key: "caching", displayName: "Caching" },
  { key: "behavioral.conflict", displayName: "Conflict" },
  { key: "behavioral", displayName: "Behavioral" },
];

const privacy =
  "Do not write names of people, or anything that you agreed to keep secret. Some companies ask you not to share their questions.";

function renderForm(record: Partial<InterviewRecord> = {}, options = competencies) {
  render(
    <RecordForm initial={interviewRecord(record)} competencies={options} profiles={profiles} />,
  );
}

const button = (name: string) => screen.getByRole("button", { name });
const questions = () =>
  within(screen.getByRole("list", { name: "Questions" })).getAllByRole("listitem");
const box = () => screen.getByLabelText("Write one question on each line") as HTMLTextAreaElement;

function add(text: string) {
  fireEvent.change(box(), { target: { value: text } });
  fireEvent.click(button("Add questions"));
}

function sentBody() {
  return JSON.parse(apiFetchMock.mock.calls.at(-1)![1]!.body as string);
}

const optionsOf = (label: string) =>
  Array.from((screen.getByLabelText(label) as HTMLSelectElement).options, (option) => option.text);

const saved = () =>
  interviewRecord({
    recordedAt: "2026-12-26T04:00:00Z",
    questions: [
      recordQuestion({ id: "q-bad", selfRating: "went_badly" }),
      recordQuestion({ id: "q-good", question: "What is DI?", selfRating: "went_well" }),
    ],
  });

beforeEach(() => {
  apiFetchMock.mockReset();
  push.mockReset();
});
afterEach(cleanup);

describe("RecordForm", () => {
  it("shows_the_privacy_sentence", () => {
    renderForm();

    expect(screen.getByText(privacy)).toBeTruthy();
  });

  it("turns_each_line_into_a_question_that_can_be_rated_before_save", () => {
    renderForm();
    add("One?\nTwo?");

    expect(questions()).toHaveLength(2);
    expect(box().value).toBe("");
    const rating = within(questions()[0]).getByRole("radio", { name: "Went badly" });
    fireEvent.click(rating);
    expect((rating as HTMLInputElement).checked).toBe(true);
    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it("says_how_many_lines_did_not_fit", () => {
    renderForm({
      questions: Array.from({ length: 29 }, (_, index) => recordQuestion({ id: `q-${index}` })),
    });
    add("One?\nTwo?\nThree?");

    expect(questions()).toHaveLength(30);
    expect(box().value).toBe("Two?\nThree?");
    expect(screen.getByText("2 lines were not added. A record holds 30 questions.")).toBeTruthy();
  });

  it("sends_the_whole_list_and_takes_the_response", async () => {
    apiFetchMock.mockResolvedValue(
      interviewRecord({
        recordedAt: "2026-12-26T05:00:00Z",
        questions: [recordQuestion({ question: "Stored text?" })],
      }) as never,
    );
    renderForm({ recordedAt: "2026-12-26T04:00:00Z", questions: [recordQuestion()] });
    add("New one?");
    fireEvent.change(screen.getByLabelText("Result"), { target: { value: "waiting" } });
    fireEvent.click(button("Save"));

    await screen.findByDisplayValue("Stored text?");
    expect(questions()).toHaveLength(1);
    expect(apiFetchMock.mock.calls[0][0]).toBe("/api/v1/job-interviews/row-1/record");
    expect(apiFetchMock.mock.calls[0][1]!.method).toBe("PUT");
    expect(sentBody()).toEqual({
      result: "waiting",
      notes: null,
      recordedAt: "2026-12-26T04:00:00Z",
      questions: [
        {
          id: "q-1",
          question: "How does a cache stay fresh?",
          myAnswer: null,
          selfRating: null,
          competencyKey: null,
          questionType: "technical",
        },
        {
          question: "New one?",
          myAnswer: null,
          selfRating: null,
          competencyKey: null,
          questionType: "technical",
        },
      ],
    });
  });

  it.each([
    [
      "JOB_INTERVIEW_RECORD_CHANGED",
      "This record changed in another place. Reload to see the newest one.",
    ],
    ["JOB_INTERVIEW_CANCELLED", "This interview is cancelled, so its record cannot change."],
    ["JOB_INTERVIEW_NOT_YET", "The record opens on the interview date."],
    ["JOB_INTERVIEW_NOT_FOUND", "This interview date was not found."],
    [undefined, "The record was not saved. Try again."],
  ])("keeps_the_typed_text_after_the_failure_%s", async (code, message) => {
    apiFetchMock.mockRejectedValue(new ApiError(code ? 409 : 500, "raw", code));
    renderForm();
    add("Typed?");
    fireEvent.click(button("Save"));

    const alert = await screen.findByRole("alert");
    expect(alert.textContent).toContain(message);
    expect(screen.getByDisplayValue("Typed?")).toBeTruthy();

    fireEvent.click(within(alert).getByRole("button", { name: "Try again" }));
    await waitFor(() => expect(apiFetchMock).toHaveBeenCalledTimes(2));
  });

  it("makes_practice_the_main_action_only_for_a_question_that_went_badly", () => {
    renderForm(saved());
    const [bad, good] = questions().map((item) =>
      within(item).getByRole("button", { name: "Practice this question" }),
    );

    expect(bad.classList.contains("bg-primary")).toBe(true);
    expect(good.classList.contains("bg-primary")).toBe(false);
  });

  it("opens_the_drill_of_a_question", async () => {
    apiFetchMock.mockResolvedValue({ id: "drill-1" } as never);
    renderForm(saved());
    fireEvent.click(
      within(questions()[0]).getByRole("button", { name: "Practice this question" }),
    );

    await waitFor(() => expect(push).toHaveBeenCalledWith("/practice/drill-1"));
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/job-interviews/row-1/questions/q-bad/practice-drills",
      { method: "POST" },
    );
  });

  it("shows_the_consent_message_of_the_server", async () => {
    apiFetchMock.mockRejectedValue(new ApiError(409, "Accept the AI consent.", "CONSENT_REQUIRED"));
    renderForm(saved());
    fireEvent.click(
      within(questions()[0]).getByRole("button", { name: "Practice this question" }),
    );

    expect(await screen.findByText("Accept the AI consent.")).toBeTruthy();
    expect(push).not.toHaveBeenCalled();
  });

  it("asks_to_save_before_practice", () => {
    renderForm(saved());
    fireEvent.change(screen.getByLabelText("Question 2"), { target: { value: "Changed?" } });

    for (const practice of screen.getAllByRole("button", { name: "Practice this question" })) {
      expect((practice as HTMLButtonElement).disabled).toBe(true);
    }
    expect(screen.getByText("Save before you practice.")).toBeTruthy();
  });

  it("asks_to_confirm_only_for_a_question_with_a_drill", async () => {
    renderForm({
      questions: [
        recordQuestion({ id: "q-1", hasPracticeDrill: true }),
        recordQuestion({ id: "q-2" }),
      ],
    });
    apiFetchMock.mockResolvedValue(interviewRecord({ questions: [] }) as never);
    fireEvent.click(button("Remove question 2"));
    await waitFor(() => expect(questions()).toHaveLength(1));

    fireEvent.click(button("Remove question 1"));
    const dialog = await screen.findByRole("dialog");
    expect(screen.getByLabelText("Question 1")).toBeTruthy();
    fireEvent.click(within(dialog).getByRole("button", { name: "Remove" }));

    await waitFor(() => expect(screen.queryByRole("list", { name: "Questions" })).toBeNull());
  });

  it("asks_to_confirm_when_the_drill_is_newer_than_the_page", async () => {
    // Back after "Practice this question" shows the cached record, from before the drill.
    apiFetchMock.mockResolvedValue(
      interviewRecord({ questions: [recordQuestion({ hasPracticeDrill: true })] }) as never,
    );
    renderForm({ questions: [recordQuestion()] });
    fireEvent.click(button("Remove question 1"));

    expect(await screen.findByRole("dialog", { name: "Remove this question?" })).toBeTruthy();
    expect(screen.getByLabelText("Question 1")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/job-interviews/row-1/record");
  });

  it("asks_to_confirm_when_the_drills_cannot_be_checked", async () => {
    apiFetchMock.mockRejectedValue(new ApiError(500, "raw"));
    renderForm({ questions: [recordQuestion()] });
    fireEvent.click(button("Remove question 1"));

    expect(await screen.findByRole("dialog", { name: "Remove this question?" })).toBeTruthy();
  });

  it.each(["Left in the box?", "x".repeat(1001)])(
    "does_not_save_while_the_box_holds_text_%#",
    async (text) => {
      apiFetchMock.mockResolvedValue(interviewRecord() as never);
      renderForm();
      fireEvent.change(box(), { target: { value: text } });
      fireEvent.click(button("Save"));

      expect(screen.getByRole("alert").textContent).toBe(
        "The box still holds text that is not saved. Press Add questions or clear the box, then save.",
      );
      expect(apiFetchMock).not.toHaveBeenCalled();
      expect(screen.queryByText("Saved.")).toBeNull();
      expect(box().value).toBe(text);

      fireEvent.change(box(), { target: { value: "" } });
      expect(screen.queryByRole("alert")).toBeNull();
      fireEvent.click(button("Save"));
      expect(await screen.findByText("Saved.")).toBeTruthy();
    },
  );

  it("says_which_question_the_server_refused", async () => {
    apiFetchMock.mockRejectedValue(
      new ApiError(400, "raw", undefined, {
        "questions[1].question": ["Enter a question of 1 to 1000 characters."],
      }),
    );
    renderForm();
    add("One?\nTwo?");
    fireEvent.click(button("Save"));

    expect((await screen.findByRole("alert")).textContent).toContain(
      "Question 2: Enter a question of 1 to 1000 characters.",
    );
  });

  it("lists_the_themes_for_behavioral_and_the_competencies_for_the_other_types", () => {
    renderForm({ questions: [recordQuestion({ competencyKey: "old-key" })] });

    expect(optionsOf("Competency")).toEqual(["Choose automatically", "Caching", "old-key"]);
    fireEvent.change(screen.getByLabelText("Type"), { target: { value: "behavioral" } });

    expect(optionsOf("Theme")).toEqual([
      "No theme",
      "Behavioral: conflict",
      "Behavioral: failure",
      "Behavioral: ownership",
      "Behavioral: influence",
      "Behavioral: pressure",
      "Behavioral: ambiguity",
      "Behavioral: feedback",
      "Behavioral: achievement",
    ]);
    expect((screen.getByLabelText("Theme") as HTMLSelectElement).value).toBe("");
  });

  it("keeps_only_the_stored_key_when_the_competencies_are_missing", () => {
    renderForm({ questions: [recordQuestion({ competencyKey: "caching" })] }, []);

    expect(optionsOf("Competency")).toEqual(["Choose automatically", "caching"]);
  });

  it("shows_a_stored_behavioral_key_as_no_theme_and_saves_no_key", async () => {
    const record = {
      questions: [recordQuestion({ questionType: "behavioral", competencyKey: "behavioral" })],
    };
    apiFetchMock.mockResolvedValue(interviewRecord(record) as never);
    renderForm(record);

    expect((screen.getByLabelText("Theme") as HTMLSelectElement).value).toBe("");
    fireEvent.click(button("Save"));

    await waitFor(() => expect(apiFetchMock).toHaveBeenCalled());
    expect(sentBody().questions[0].competencyKey).toBeNull();
  });

  it("offers_the_next_round_with_the_job_profile_and_level", () => {
    renderForm({ result: "next_round", recordedAt: "2026-12-26T04:00:00Z" });
    fireEvent.click(button("Add the next round"));

    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe(
      "dotnet-backend-engineer",
    );
    expect((screen.getByLabelText("Target level") as HTMLSelectElement).value).toBe("senior");
  });

  it("does_not_fill_in_a_profile_that_is_not_selected", async () => {
    apiFetchMock.mockResolvedValue(undefined as never);
    renderForm({
      result: "next_round",
      recordedAt: "2026-12-26T04:00:00Z",
      careerProfileKey: "gone",
    });
    fireEvent.click(button("Add the next round"));

    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe(
      "ai-engineer",
    );
    fireEvent.change(screen.getByLabelText("Label"), { target: { value: "Round two" } });
    fireEvent.change(screen.getByLabelText("Round type"), { target: { value: "final" } });
    fireEvent.change(screen.getByLabelText("Interview date"), { target: { value: "2099-01-01" } });
    fireEvent.submit(screen.getByLabelText("Label").closest("form")!);

    expect(await screen.findByText("The next round was added.")).toBeTruthy();
    expect(sentBody().jobDescriptionId).toBe("jd-1");
  });

  it("offers_the_questions_that_went_badly_after_a_rejection", () => {
    renderForm({ ...saved(), result: "rejected" });

    const area = screen
      .getByText("This result does not change your progress here.")
      .closest("section")!;
    expect(within(area).getByText("How does a cache stay fresh?")).toBeTruthy();
    expect(within(area).queryByText("What is DI?")).toBeNull();
    expect(within(area).getByRole("button", { name: "Practice this question" })).toBeTruthy();
  });
});

describe("RecordReadOnly", () => {
  it("shows_a_saved_record_as_text_with_practice_actions", () => {
    render(
      <RecordReadOnly
        record={{ ...saved(), status: "cancelled", result: "offer", notes: "Friendly panel" }}
        competencies={competencies}
      />,
    );

    expect(screen.getByText("Friendly panel")).toBeTruthy();
    expect(screen.getByText("Offer")).toBeTruthy();
    expect(screen.getByText("What is DI?")).toBeTruthy();
    expect(screen.getAllByRole("button", { name: "Practice this question" })).toHaveLength(2);
    expect(screen.queryByRole("textbox")).toBeNull();
    expect(screen.queryByRole("button", { name: "Save" })).toBeNull();
  });
});
