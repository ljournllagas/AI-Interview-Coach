// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { CalendarDays } from "lucide-react";
import { afterEach, describe, expect, it } from "vitest";

import { StatCard } from "./stat-card";

afterEach(cleanup);

describe("StatCard", () => {
  it("offers_no_hover_cue_when_the_card_is_not_a_link", () => {
    const { container } = render(
      <StatCard label="Interviews completed" value="3" icon={CalendarDays} />,
    );

    expect(container.querySelector(".group")?.className).not.toContain("group-hover");
    expect(container.querySelector("a")).toBeNull();
  });

  it("answers_a_hover_on_the_cards_that_open_something", () => {
    const { container } = render(
      <StatCard label="Latest score" value="7.5" icon={CalendarDays} href="/interviews/abc" />,
    );

    expect(container.querySelector(".group")?.className).toContain("group-hover");
    expect(container.querySelector("a")?.getAttribute("href")).toBe("/interviews/abc");
  });

  it("keeps the label small and the note readable", () => {
    render(
      <StatCard label="Latest score" value="7.5" note="Strong performance" icon={CalendarDays} />,
    );

    expect(screen.getByText("Latest score").className).toContain("text-xs");
    expect(screen.getByText("Strong performance").className).toContain("text-sm");
  });
});
