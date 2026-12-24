// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { leaderboardMe } from "@/lib/leaderboards/test-data";
import type { NameChoice } from "@/lib/leaderboards/types";

import { choiceFrom, LeaderboardNameFields, nameUpdate } from "./name-fields";

afterEach(cleanup);

function renderFields(me = leaderboardMe(), value: NameChoice = choiceFrom(me)) {
  const onChange = vi.fn();
  const onPendingChange = vi.fn();
  render(
    <LeaderboardNameFields me={me} value={value} onChange={onChange} onPendingChange={onPendingChange} />,
  );
  return { onChange, onPendingChange };
}

const radio = (name: string) => screen.getByRole("radio", { name }) as HTMLInputElement;

describe("LeaderboardNameFields", () => {
  it("selects the generated name for a user without a member row", () => {
    renderFields();

    expect(radio("Generated name").checked).toBe(true);
  });

  it.each([
    ["Email address", "email", "email address"],
    ["Google name", "google_name", "Google name"],
  ])("picks %s only after the warning", (label, option, subject) => {
    const { onChange, onPendingChange } = renderFields();

    fireEvent.click(radio(label));

    expect(onChange).not.toHaveBeenCalled();
    expect(onPendingChange).toHaveBeenLastCalledWith(true);
    expect(screen.getByRole("alert").textContent).toContain(
      `Every signed-in user of the app will see your ${subject} on the leaderboards and your player card. Other users could use your email address to contact you outside the app.`,
    );

    fireEvent.click(screen.getByRole("button", { name: "Show it" }));

    expect(onChange).toHaveBeenCalledWith(expect.objectContaining({ nameOption: option }));
    expect(onPendingChange).toHaveBeenLastCalledWith(false);
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("closes the warning on Cancel without a change", () => {
    const { onChange, onPendingChange } = renderFields();

    fireEvent.click(radio("Email address"));
    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));

    expect(onChange).not.toHaveBeenCalled();
    expect(onPendingChange).toHaveBeenLastCalledWith(false);
    expect(screen.queryByRole("alert")).toBeNull();
  });

  it("disables an option and shows its reason", () => {
    renderFields(leaderboardMe({ googleNameDisabledReason: "Your Google account has no name to show." }));

    expect(radio("Google name").disabled).toBe(true);
    expect(screen.getByText("Your Google account has no name to show.")).toBeTruthy();
  });

  it("asks for a nickname when Nickname is selected", () => {
    const { onChange } = renderFields(leaderboardMe(), {
      visible: true,
      nameOption: "nickname",
      nickname: "",
    });

    fireEvent.change(screen.getByRole("textbox", { name: "Your nickname" }), {
      target: { value: "Ada L" },
    });

    expect(onChange).toHaveBeenCalledWith(expect.objectContaining({ nickname: "Ada L" }));
  });

  it("says that the generated name shows when the saved option has no value", () => {
    renderFields(leaderboardMe({ nameOption: "google_name", nameValueMissing: true }));

    expect(
      screen.getByText("We show your generated name because this option has no value."),
    ).toBeTruthy();
  });

  it("sends the nickname only for the nickname option", () => {
    expect(nameUpdate({ visible: false, nameOption: "generated", nickname: "old" })).toEqual({
      visible: false,
      nameOption: "generated",
      confirmNotice: true,
    });
    expect(nameUpdate({ visible: true, nameOption: "nickname", nickname: "Ada L" })).toEqual({
      visible: true,
      nameOption: "nickname",
      nickname: "Ada L",
      confirmNotice: true,
    });
  });
});
