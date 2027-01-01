// @vitest-environment jsdom
import { readdirSync, readFileSync } from "node:fs";
import { resolve } from "node:path";

import { cleanup, render, screen, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { MobileDrawer } from "./mobile-drawer";
import { codingLabOptional, interviewOnlyProfileKeys, navGroupsFor, navGroups } from "./nav";
import { Sidebar } from "./sidebar";
import { TabletRail } from "./tablet-rail";

vi.mock("next/navigation", () => ({
  usePathname: () => "/",
  useRouter: () => ({ push: vi.fn(), refresh: vi.fn() }),
}));

afterEach(() => cleanup());

// jsdom replaces import.meta.url, so resolve from the web/ folder vitest runs in.
const profilesRoot = `${resolve(process.cwd(), "../content/career-profiles")}/`;

function practiceHrefs(groups: ReturnType<typeof navGroupsFor>) {
  return groups.find((group) => group.ariaLabel === "Practice")!.items.map((item) => item.href);
}

describe("codingLabOptional", () => {
  it("is true only when every picked Career Profile is interview-only", () => {
    expect(codingLabOptional(["engineering-manager"])).toBe(true);
    expect(codingLabOptional(["engineering-manager", null, "engineering-manager"])).toBe(true);
    expect(codingLabOptional(["engineering-manager", "dotnet-backend-engineer"])).toBe(false);
    expect(codingLabOptional(["ai-engineer"])).toBe(false);
    expect(codingLabOptional([])).toBe(false);
    expect(codingLabOptional(undefined)).toBe(false);
  });

  it("lists exactly the profiles whose latest version has no coding track", () => {
    const noCodingTrack = readdirSync(profilesRoot, { withFileTypes: true })
      .filter((entry) => entry.isDirectory())
      .map((entry) => entry.name)
      .filter((key) => {
        const latest = readdirSync(`${profilesRoot}${key}`)
          .map((file) => /^v(\d+)\.json$/.exec(file))
          .filter((match): match is RegExpExecArray => match !== null)
          .sort((left, right) => Number(right[1]) - Number(left[1]))[0];
        const profile = JSON.parse(readFileSync(`${profilesRoot}${key}/${latest[0]}`, "utf8")) as {
          codingCapabilities?: unknown[];
        };
        return (profile.codingCapabilities ?? []).length === 0;
      })
      .sort();
    expect([...interviewOnlyProfileKeys].sort()).toEqual(noCodingTrack);
  });
});

describe("navGroupsFor with optional coding", () => {
  it("keeps the default order and no marker otherwise", () => {
    expect(navGroupsFor(null)).toBe(navGroups);
    expect(practiceHrefs(navGroupsFor(null, { codingOptional: false }))).toEqual([
      "/drills",
      "/coding",
      "/interviews/new",
    ]);
  });

  it("moves Coding Lab to the end of Practice with an Optional marker, also with an open interview", () => {
    const groups = navGroupsFor("abc", { codingOptional: true });
    expect(practiceHrefs(groups)).toEqual(["/drills", "/interviews/abc", "/coding"]);
    const coding = groups.flatMap((group) => group.items).find((item) => item.href === "/coding")!;
    expect(coding.hint).toBe("Optional");
    expect(coding.label).toBe("Coding Lab");
  });

  it("shows the marker in the expanded sidebar and names it on the icon rail", () => {
    render(
      <>
        <Sidebar codingOptional />
        <TabletRail codingOptional />
      </>,
    );
    const sidebar = screen.getByRole("complementary", { name: "Workspace navigation" });
    const practice = within(sidebar).getByRole("list", { name: "Practice" });
    const links = within(practice).getAllByRole("link");
    expect(links.at(-1)?.getAttribute("href")).toBe("/coding");
    expect(links.at(-1)?.textContent).toContain("Optional");
    // The name comes from the visible text (WCAG 2.5.3), with a space before the marker.
    expect(within(practice).getByRole("link", { name: "Coding Lab Optional" })).toBe(links.at(-1));
    expect(links.at(-1)?.hasAttribute("aria-label")).toBe(false);

    const rail = screen.getByRole("complementary", { name: "Compact navigation" });
    expect(within(rail).getByRole("link", { name: "Coding Lab (optional)" })).toBeTruthy();
  });

  it("keeps a full name and tooltip in the collapsed sidebar", () => {
    render(<Sidebar codingOptional initialCollapsed />);
    const link = screen.getByRole("link", { name: "Coding Lab (optional)" });
    expect(link.getAttribute("data-tooltip")).toBe("Coding Lab (optional)");
  });

  it("names the marked item apart from its marker in the mobile drawer", () => {
    render(<MobileDrawer open onOpenChange={vi.fn()} codingOptional />);
    const drawer = document.querySelector('[data-slot="sheet-content"]') as HTMLElement;
    const practice = within(drawer).getByRole("list", { name: "Practice" });
    expect(within(practice).getByRole("link", { name: "Coding Lab Optional" }).getAttribute("href")).toBe(
      "/coding",
    );
  });
});
