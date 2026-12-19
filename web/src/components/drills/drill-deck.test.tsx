// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it } from "vitest";

import { drillsStorageKey } from "@/lib/drills/progress";
import { interviewDrills } from "@/lib/drills/interview-drills";

import { DrillDeck } from "./drill-deck";

const profiles = [
  { key: "dotnet-backend-engineer", displayName: ".NET Backend Engineer" },
  { key: "ai-engineer", displayName: "AI Engineer" },
  { key: "cloud-solutions-architect", displayName: "Cloud Solutions Architect" },
  { key: "platform-sre-engineer", displayName: "Platform / SRE Engineer" },
  { key: "security-engineer", displayName: "Security Engineer" },
  { key: "data-engineer", displayName: "Data Engineer" },
  { key: "ml-platform-engineer", displayName: "ML Platform Engineer" },
  { key: "engineering-manager", displayName: "Engineering Manager" },
];

const aiDrills = interviewDrills["ai-engineer"];
const managerDrills = interviewDrills["engineering-manager"];
const accountKey = "account-a";

beforeEach(() => {
  window.localStorage.clear();
});

afterEach(() => {
  cleanup();
  window.localStorage.clear();
});

function renderDeck(initialProfileKey = "ai-engineer", key = accountKey) {
  return render(
    <DrillDeck profiles={profiles} initialProfileKey={initialProfileKey} accountKey={key} />,
  );
}

function solidButtons() {
  return [...document.querySelectorAll("button")].filter((button) =>
    button.classList.contains("bg-primary"),
  );
}

describe("DrillDeck", () => {
  it("shows every Career Profile, the current deck and a reveal-first practice loop", () => {
    renderDeck("ai-engineer");

    const nav = screen.getByRole("navigation", { name: "Career Profile" });
    expect(within(nav).getAllByRole("button")).toHaveLength(8);
    expect(within(nav).getByRole("button", { name: /AI Engineer/ }).getAttribute("aria-pressed")).toBe(
      "true",
    );
    expect(
      within(nav)
        .getByRole("button", { name: /Engineering Manager/ })
        .getAttribute("aria-pressed"),
    ).toBe("false");
    expect(screen.getByText("0 of 3 drilled")).toBeTruthy();
    expect(screen.getByRole("heading", { level: 2, name: "Drills for AI Engineer" })).toBeTruthy();
    expect(screen.getByRole("heading", { level: 2, name: aiDrills[0].title })).toBeTruthy();

    expect(screen.queryByText(aiDrills[0].keyPoints[0])).toBeNull();
    const reveal = screen.getByRole("button", { name: "Reveal key points" });
    expect(reveal.className).toContain("h-11");
    expect(solidButtons()).toHaveLength(1);
    fireEvent.click(reveal);

    expect(screen.getByRole("heading", { level: 3, name: "Key points" })).toBeTruthy();
    expect(screen.getByText(aiDrills[0].keyPoints[0])).toBeTruthy();
    expect(screen.getByRole("heading", { level: 3, name: "Model answer outline" })).toBeTruthy();
    expect(screen.getByRole("heading", { level: 3, name: "Follow-up probe" })).toBeTruthy();
    expect(screen.getByText(aiDrills[0].followUp!)).toBeTruthy();

    const ratingGroup = screen.getByRole("group", { name: "How did that answer compare?" });
    const solidRadio = within(ratingGroup).getByRole("radio", { name: "Solid" }) as HTMLInputElement;
    expect(solidRadio.checked).toBe(false);
    expect(solidRadio.closest("label")?.className).toContain("min-h-11");
    fireEvent.click(solidRadio);

    expect(solidRadio.checked).toBe(true);
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();
    expect(screen.getByRole("region", { name: "Coaching feedback" }).textContent).toContain(
      "Move to the next drill",
    );
    expect(screen.getByRole("status").textContent).toContain("Saved rating: Solid.");
    expect(solidButtons()).toHaveLength(1);
    expect(solidButtons()[0].textContent).toContain("Next drill");

    const stored = JSON.parse(window.localStorage.getItem(drillsStorageKey(accountKey)) ?? "{}");
    expect(stored["ai-engineer"][aiDrills[0].id].rating).toBe("solid");
    expect(typeof stored["ai-engineer"][aiDrills[0].id].updatedAt).toBe("string");

    fireEvent.click(screen.getByRole("button", { name: /Next drill/ }));
    expect(screen.getByRole("heading", { level: 2, name: aiDrills[1].title })).toBeTruthy();
    expect(screen.queryByText(aiDrills[1].keyPoints[0])).toBeNull();
    expect(screen.getByRole("button", { name: "Reveal key points" })).toBeTruthy();
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();
  });

  it("restores saved ratings after a reload and keeps the rating checked", async () => {
    const first = renderDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(screen.getByRole("radio", { name: "Strong" }));
    first.unmount();

    renderDeck("ai-engineer");

    expect(await screen.findByText("1 of 3 drilled")).toBeTruthy();
    expect(screen.getByText("Rated: Strong", { selector: "span" })).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    expect((screen.getByRole("radio", { name: "Strong" }) as HTMLInputElement).checked).toBe(true);
    expect(screen.getByRole("region", { name: "Coaching feedback" }).textContent).toContain(
      "spaced review",
    );
  });

  it("replays a drill by hiding the key points without losing the saved rating", () => {
    renderDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(screen.getByRole("radio", { name: "Needs more practice" }));

    fireEvent.click(screen.getByRole("button", { name: "Replay drill" }));

    expect(screen.queryByText(aiDrills[0].keyPoints[0])).toBeNull();
    expect(screen.getByRole("button", { name: "Reveal key points" })).toBeTruthy();
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();
    expect(screen.getByRole("status").textContent).toContain("Key points hidden.");
  });

  it("switches profiles, keeps per-profile progress and resets only after confirmation", async () => {
    const { unmount } = renderDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(screen.getByRole("radio", { name: "Solid" }));
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();

    const nav = screen.getByRole("navigation", { name: "Career Profile" });
    fireEvent.click(within(nav).getByRole("button", { name: /Engineering Manager/ }));

    expect(screen.getByRole("heading", { level: 2, name: "Drills for Engineering Manager" })).toBeTruthy();
    expect(screen.getByText("0 of 4 drilled")).toBeTruthy();
    expect(screen.getByRole("heading", { level: 2, name: managerDrills[0].title })).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(screen.getByRole("radio", { name: "Strong" }));
    expect(screen.getByText("1 of 4 drilled")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: /Reset progress/ }));
    const confirmGroup = screen.getByRole("group", { name: "Confirm reset progress" });
    expect(confirmGroup.textContent).toContain("Reset 1 saved rating for Engineering Manager?");
    fireEvent.click(within(confirmGroup).getByRole("button", { name: "Keep progress" }));
    expect(screen.getByText("1 of 4 drilled")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: /Reset progress/ }));
    fireEvent.click(
      within(screen.getByRole("group", { name: "Confirm reset progress" })).getByRole("button", {
        name: "Reset progress",
      }),
    );
    expect(screen.getByText("0 of 4 drilled")).toBeTruthy();
    expect(screen.getByRole("status").textContent).toContain(
      "Reset 1 saved rating for Engineering Manager.",
    );
    const stored = JSON.parse(window.localStorage.getItem(drillsStorageKey(accountKey)) ?? "{}");
    expect(stored["engineering-manager"]).toBeUndefined();
    expect(stored["ai-engineer"][aiDrills[0].id].rating).toBe("solid");

    fireEvent.click(within(nav).getByRole("button", { name: /AI Engineer/ }));
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();
    expect(screen.getByRole("status").textContent).toContain("Switched to AI Engineer drills.");
    unmount();
  });

  it("ignores corrupt stored progress and keeps profile and drill buttons at 44px", () => {
    window.localStorage.setItem(drillsStorageKey(accountKey), "{not json");
    renderDeck("engineering-manager");

    expect(screen.getByText("0 of 4 drilled")).toBeTruthy();
    const nav = screen.getByRole("navigation", { name: "Career Profile" });
    for (const button of within(nav).getAllByRole("button")) {
      expect(button.className).toContain("min-h-11");
    }
    const list = within(screen.getByRole("complementary", { name: "Drill list" })).getByRole("list");
    for (const item of within(list).getAllByRole("button")) {
      expect(item.className).toContain("min-h-11");
    }
  });

  it("shows an empty state when a profile has no authored drills", async () => {
    window.localStorage.clear();
    render(
      <DrillDeck
        profiles={[
          { key: "unknown-profile", displayName: "Unknown Profile" },
          { key: "ai-engineer", displayName: "AI Engineer" },
        ]}
        initialProfileKey="unknown-profile"
        accountKey={accountKey}
      />,
    );

    expect(
      screen.getByText(
        "No Interview Drills are published for Unknown Profile yet. Switch to another Career Profile above.",
      ),
    ).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: /AI Engineer/ }));
    await waitFor(() =>
      expect(screen.getByRole("heading", { level: 2, name: aiDrills[0].title })).toBeTruthy(),
    );
  });

  it("keeps drill ratings isolated per account on the same browser", () => {
    const first = renderDeck("ai-engineer", "account-a");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(screen.getByRole("radio", { name: "Solid" }));
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();
    first.unmount();

    renderDeck("ai-engineer", "account-b");

    expect(screen.getByText("0 of 3 drilled")).toBeTruthy();
    expect(screen.queryByText("Rated: Solid")).toBeNull();
    expect(
      screen.getByRole("complementary", { name: "Drill list" }).textContent,
    ).not.toContain("Rated:");
  });

  it("moves focus and announces when the reset confirmation opens, cancels, closes with Escape and resets", () => {
    renderDeck("ai-engineer");
    fireEvent.click(screen.getByRole("button", { name: "Reveal key points" }));
    fireEvent.click(screen.getByRole("radio", { name: "Solid" }));

    const trigger = screen.getByRole("button", { name: /Reset progress/ });
    fireEvent.click(trigger);

    const confirmGroup = screen.getByRole("group", { name: "Confirm reset progress" });
    const keepProgress = screen.getByRole("button", { name: "Keep progress" });
    expect(document.activeElement).toBe(keepProgress);
    expect(
      within(confirmGroup)
        .getAllByRole("button")
        .map((button) => button.textContent),
    ).toEqual(["Keep progress", "Reset progress"]);
    expect(screen.getByRole("status").textContent).toContain(
      "Reset 1 saved rating for AI Engineer? Choose Keep progress to cancel or Reset progress to confirm.",
    );

    fireEvent.click(keepProgress);

    expect(screen.queryByRole("group", { name: "Confirm reset progress" })).toBeNull();
    expect(document.activeElement).toBe(screen.getByRole("button", { name: /Reset progress/ }));
    expect(screen.getByRole("status").textContent).toContain("Reset cancelled. Saved progress kept.");
    expect(screen.getByText("1 of 3 drilled")).toBeTruthy();

    fireEvent.click(screen.getByRole("button", { name: /Reset progress/ }));
    fireEvent.keyDown(screen.getByRole("group", { name: "Confirm reset progress" }), {
      key: "Escape",
    });
    expect(screen.queryByRole("group", { name: "Confirm reset progress" })).toBeNull();
    expect(document.activeElement).toBe(screen.getByRole("button", { name: /Reset progress/ }));

    fireEvent.click(screen.getByRole("button", { name: /Reset progress/ }));
    fireEvent.click(
      within(screen.getByRole("group", { name: "Confirm reset progress" })).getByRole("button", {
        name: "Reset progress",
      }),
    );

    expect(screen.getByText("0 of 3 drilled")).toBeTruthy();
    expect(document.activeElement?.textContent).toContain("0 of 3 drilled");
    expect((document.activeElement as HTMLElement).tabIndex).toBe(-1);
    expect(screen.getByRole("status").textContent).toContain(
      "Reset 1 saved rating for AI Engineer.",
    );
  });
});
