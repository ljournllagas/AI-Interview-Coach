// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { beginNavPending } from "@/lib/nav-pending";

import { Header, ThemeToggle } from "./header";
import { isCurrent, navGroups, navItems, pageShortTitle, pageTitle } from "./nav";
import { Sidebar } from "./sidebar";
import { TabletRail } from "./tablet-rail";

const { pathnameState } = vi.hoisted(() => ({ pathnameState: { current: "/" } }));

vi.mock("next/navigation", () => ({
  usePathname: () => pathnameState.current,
  useRouter: () => ({ push: vi.fn(), refresh: vi.fn() }),
}));

function renderShell() {
  return render(
    <>
      <Sidebar />
      <Header email="dev@example.com" />
    </>,
  );
}

afterEach(() => {
  cleanup();
  pathnameState.current = "/";
  window.localStorage.clear();
  document.cookie = "sidebar-collapsed=; path=/; max-age=0";
});

describe("AppShell", () => {
  it("nav_lists_every_section_in_order", () => {
    renderShell();

    expect(screen.getByRole("complementary", { name: "Workspace navigation" })).toBeTruthy();
    const nav = within(screen.getByRole("navigation", { name: "Main" }));
    const links = nav.getAllByRole("link");

    expect(links.map((link) => link.textContent)).toEqual([
      "Dashboard",
      "Today's review",
      "Career Profiles",
      "Study",
      "Glossary",
      "Interview Drills",
      "Coding Lab",
      "New Interview",
      "Interview History",
      "Progress & Insights",
      "Certificates",
      "Job Descriptions",
      "Resume",
      "Settings",
    ]);
    expect(links.map((link) => link.getAttribute("href"))).toEqual([
      "/",
      "/review",
      "/career-profiles",
      "/study",
      "/glossary",
      "/drills",
      "/coding",
      "/interviews/new",
      "/interviews",
      "/progress",
      "/certificates",
      "/job-descriptions",
      "/resumes",
      "/settings",
    ]);
  });

  it("glossary_nav_item_matches_route_and_compact_titles", () => {
    const item = navItems.find((entry) => entry.href === "/glossary");

    expect(item).toBeTruthy();
    expect(item?.label).toBe("Glossary");
    expect(isCurrent(item!, "/glossary")).toBe(true);
    expect(isCurrent(item!, "/glossary#idempotency")).toBe(true);
    expect(isCurrent(item!, "/glossary/extra")).toBe(true);
    expect(isCurrent(item!, "/study")).toBe(false);
    expect(pageTitle("/glossary")).toBe("Glossary");
    expect(pageShortTitle("/glossary")).toBe("Glossary");
  });

  it("uses the short Home label for the dashboard at narrow header widths", () => {
    expect(pageTitle("/")).toBe("Dashboard");
    expect(pageShortTitle("/")).toBe("Home");
  });

  it("reserves narrow-header width for every short route title and the account menu", () => {
    const cases: Array<[string, string]> = [
      ["/", "Home"],
      ["/review", "Review"],
      ["/career-profiles", "Profiles"],
      ["/study", "Study"],
      ["/job-descriptions/new", "New job"],
      ["/interviews", "History"],
      ["/interviews/123", "Interview"],
      ["/progress", "Progress"],
      ["/certificates/attempts/abc", "Check"],
      ["/answers", "Answers"],
      ["/glossary", "Glossary"],
      ["/coding", "Coding Lab"],
      ["/resumes", "Resume"],
      ["/settings", "Settings"],
    ];

    for (const [route, short] of cases) {
      pathnameState.current = route;
      const view = renderShell();
      const header = document.querySelector("header") as HTMLElement;
      const titleSpans = header.querySelectorAll<HTMLSpanElement>("p span");
      expect(titleSpans[0]?.textContent).toBe(short);
      expect(titleSpans[0]?.className).toContain("max-[400px]:inline");
      expect(header.className).toContain("max-[400px]:px-3");
      expect(header.className).toContain("max-[400px]:gap-1");
      const avatar = screen.getByRole("button", { name: /, Account menu$/ });
      expect(avatar.className).toContain("size-11");
      expect(avatar.className).not.toContain("max-[400px]:hidden");
      expect(screen.getByRole("button", { name: "Open menu" })).toBeTruthy();
      expect(screen.getByRole("button", { name: "Search" })).toBeTruthy();
      expect(screen.getByRole("switch", { name: "Dark theme" })).toBeTruthy();
      expect(screen.queryByRole("button", { name: "Sign out" })).toBeNull();
      expect(screen.queryByText("dev@example.com")).toBeNull();
      view.unmount();
    }
  });

  it("tablet_rail_and_sidebar_navs_scroll_at_compact_heights_and_keep_settings", () => {
    pathnameState.current = "/glossary";
    render(
      <>
        <TabletRail />
        <Sidebar initialCollapsed />
      </>,
    );

    const tablet = screen.getByRole("complementary", { name: "Compact navigation" });
    const tabletNav = within(tablet).getByRole("navigation", { name: "Main" });
    for (const token of ["min-h-0", "flex-1", "overflow-y-auto", "items-center"]) {
      expect(tabletNav.className).toContain(token);
    }
    const tabletLinks = within(tabletNav).getAllByRole("link");
    expect(tabletLinks).toHaveLength(14);
    expect(tabletLinks.every((link) => link.className.includes("shrink-0"))).toBe(true);
    expect(within(tabletNav).getByRole("link", { name: "Settings" }).getAttribute("href")).toBe(
      "/settings",
    );
    expect(
      within(tabletNav).getByRole("link", { name: "Glossary" }).getAttribute("aria-current"),
    ).toBe("page");

    const sidebar = screen.getByRole("complementary", { name: "Workspace navigation" });
    const sidebarNav = within(sidebar).getByRole("navigation", { name: "Main" });
    for (const token of ["min-h-0", "flex-1", "overflow-y-auto"]) {
      expect(sidebarNav.className).toContain(token);
    }
    expect(sidebarNav.className).not.toContain("overflow-visible");
    const sidebarLinks = within(sidebarNav).getAllByRole("link");
    expect(sidebarLinks).toHaveLength(14);
    expect(within(sidebarNav).getByRole("link", { name: "Settings" })).toBeTruthy();
    expect(
      within(sidebarNav).getByRole("link", { name: "Glossary" }).getAttribute("aria-current"),
    ).toBe("page");
  });

  it("expanded_sidebar_nav_scrolls_with_all_twelve_links", () => {
    renderShell();

    const sidebar = screen.getByRole("complementary", { name: "Workspace navigation" });
    const sidebarNav = within(sidebar).getByRole("navigation", { name: "Main" });
    for (const token of ["min-h-0", "flex-1", "overflow-y-auto"]) {
      expect(sidebarNav.className).toContain(token);
    }
    expect(within(sidebarNav).getAllByRole("link")).toHaveLength(14);
    expect(within(sidebarNav).getByRole("link", { name: "Settings" })).toBeTruthy();
  });

  it("interview_drills_nav_item_matches_route_and_compact_titles", () => {
    const item = navItems.find((entry) => entry.href === "/drills");

    expect(item).toBeTruthy();
    expect(item?.label).toBe("Interview Drills");
    expect(isCurrent(item!, "/drills")).toBe(true);
    expect(isCurrent(item!, "/drills?profile=ai-engineer")).toBe(true);
    expect(isCurrent(item!, "/coding")).toBe(false);
    expect(pageTitle("/drills")).toBe("Interview Drills");
    expect(pageShortTitle("/drills")).toBe("Drills");
  });

  it("certificates_routes_have_their_titles", () => {
    expect(navItems.find((entry) => entry.href === "/certificates")?.label).toBe("Certificates");
    expect(pageTitle("/certificates")).toBe("Certificates");
    expect(pageTitle("/certificates/abc")).toBe("Certificate");
    expect(pageTitle("/certificates/attempts/abc")).toBe("Knowledge Check");
    expect(pageShortTitle("/certificates/attempts/abc")).toBe("Check");
  });

  it("answers_route_has_titles_without_a_nav_destination", () => {
    expect(pageTitle("/answers")).toBe("My Answers");
    expect(pageShortTitle("/answers")).toBe("Answers");
    expect(navItems).toHaveLength(14);
    expect(navItems.some((item) => item.href === "/answers")).toBe(false);
    for (const item of navItems) {
      expect(isCurrent(item, "/answers")).toBe(false);
    }
  });

  it("whats_new_route_has_titles_without_a_nav_destination", () => {
    expect(pageTitle("/whats-new")).toBe("What's new");
    expect(pageShortTitle("/whats-new")).toBe("What's new");
    expect(navItems).toHaveLength(14);
  });

  it("both_rails_name_the_tour_items_also_while_an_interview_is_open", () => {
    const { container } = render(
      <>
        <TabletRail openInterviewId="abc" />
        <Sidebar openInterviewId="abc" />
      </>,
    );

    for (const id of ["career-profiles", "study", "new-interview", "coding", "drills", "progress"]) {
      expect(container.querySelectorAll(`[data-tour="${id}"]`)).toHaveLength(2);
    }
    expect(container.querySelector('[data-tour="new-interview"]')?.getAttribute("href")).toBe(
      "/interviews/abc",
    );
  });

  it("career_profiles_nav_item_matches_route_and_nested_paths", () => {
    const item = navItems.find((entry) => entry.href === "/career-profiles");

    expect(item).toBeTruthy();
    expect(isCurrent(item!, "/career-profiles")).toBe(true);
    expect(isCurrent(item!, "/career-profiles/ai-engineer")).toBe(true);
    expect(isCurrent(item!, "/")).toBe(false);
    expect(isCurrent(item!, "/interviews/new")).toBe(false);
    expect(pageTitle("/career-profiles")).toBe("Career Profiles");
    expect(pageTitle("/career-profiles/ai-engineer")).toBe("Career Profiles");
    expect(pageShortTitle("/career-profiles")).toBe("Profiles");
  });

  it("interviews_item_links_to_the_history", () => {
    renderShell();

    const nav = within(screen.getByRole("navigation", { name: "Main" }));

    expect(nav.getByRole("link", { name: "Interview History" }).getAttribute("href")).toBe(
      "/interviews",
    );
  });

  it("new_interview_item_sits_between_dashboard_and_history_and_has_an_icon", () => {
    renderShell();

    const nav = within(screen.getByRole("navigation", { name: "Main" }));
    const link = nav.getByRole("link", { name: "New Interview" });

    expect(link.getAttribute("href")).toBe("/interviews/new");
    expect(link.querySelector("svg")).toBeTruthy();
  });

  it("header_announces_a_pending_route_once_until_it_settles", async () => {
    renderShell();

    const status = screen.getByRole("status");
    expect(status.textContent).toBe("");

    const release = beginNavPending();

    await waitFor(() => expect(status.textContent).toBe("Loading pageLoading…"));

    release();

    await waitFor(() => expect(status.textContent).toBe(""));
  });

  it("sidebar_collapses", () => {
    renderShell();

    fireEvent.click(screen.getByRole("button", { name: "Collapse sidebar" }));

    expect(screen.queryByText("Settings")).toBeNull();
    expect(screen.getByRole("button", { name: "Expand sidebar" })).toBeTruthy();
  });

  it("remembers_a_collapsed_sidebar_after_reload", async () => {
    window.localStorage.setItem("sidebar-collapsed", "true");
    renderShell();

    expect(await screen.findByRole("button", { name: "Expand sidebar" })).toBeTruthy();
  });

  it("renders_collapsed_from_the_server_cookie_without_a_hydration_flip", () => {
    render(<Sidebar initialCollapsed />);

    expect(screen.getByRole("button", { name: "Expand sidebar" })).toBeTruthy();
  });

  it("mobile_drawer_opens", async () => {
    renderShell();

    fireEvent.click(screen.getByRole("button", { name: "Open menu" }));

    await waitFor(() => expect(screen.getByRole("dialog")).toBeTruthy());
    expect(
      within(screen.getByRole("dialog")).getByRole("link", { name: "Settings" }),
    ).toBeTruthy();
    expect(screen.getByRole("dialog").querySelector("[data-tour]")).toBeNull();
  });

  it("review_route_marks_todays_review_current_and_keeps_its_titles", () => {
    const dashboard = navItems.find((entry) => entry.href === "/")!;
    const review = navItems.find((entry) => entry.href === "/review")!;

    expect(isCurrent(dashboard, "/review")).toBe(false);
    expect(isCurrent(review, "/review")).toBe(true);
    for (const item of navItems.filter((entry) => entry.href !== "/review")) {
      expect(isCurrent(item, "/review")).toBe(false);
    }
    expect(pageTitle("/review")).toBe("Today's review");
    expect(pageShortTitle("/review")).toBe("Review");
  });

  it("renders_todays_review_current_on_review", () => {
    pathnameState.current = "/review";
    renderShell();

    const nav = within(screen.getByRole("navigation", { name: "Main" }));
    expect(nav.getByRole("link", { name: "Today's review" }).getAttribute("aria-current")).toBe(
      "page",
    );
    expect(nav.getByRole("link", { name: "Dashboard" }).getAttribute("aria-current")).toBeNull();
    expect(nav.getAllByRole("link")).toHaveLength(navItems.length);
  });

  it("groups_navigation_in_order_with_labelled_lists", () => {
    expect(navGroups.map((group) => group.label)).toEqual([
      null,
      "Learn",
      "Practice",
      "Track",
      "Job search",
      null,
    ]);
    expect(navGroups.map((group) => group.items.map((item) => item.label))).toEqual([
      ["Dashboard", "Today's review"],
      ["Career Profiles", "Study", "Glossary"],
      ["Interview Drills", "Coding Lab", "New Interview"],
      ["Interview History", "Progress & Insights", "Certificates"],
      ["Job Descriptions", "Resume"],
      ["Settings"],
    ]);

    pathnameState.current = "/";
    renderShell();

    const nav = within(screen.getByRole("navigation", { name: "Main" }));
    for (const [label, items] of [
      ["Dashboard and Today's review", ["Dashboard", "Today's review"]],
      ["Learn", ["Career Profiles", "Study", "Glossary"]],
      ["Practice", ["Interview Drills", "Coding Lab", "New Interview"]],
      ["Track", ["Interview History", "Progress & Insights", "Certificates"]],
      ["Job search", ["Job Descriptions", "Resume"]],
      ["Settings", ["Settings"]],
    ] as const) {
      const list = nav.getByRole("list", { name: label });
      expect(
        within(list)
          .getAllByRole("link")
          .map((link) => link.textContent),
      ).toEqual([...items]);
    }
    for (const label of ["Dashboard and Today's review", "Settings"]) {
      expect(nav.getByRole("list", { name: label }).previousElementSibling?.tagName).not.toBe("P");
    }
  });

  it("collapsed_sidebar_and_tablet_rail_use_separators_instead_of_visible_group_labels", () => {
    pathnameState.current = "/";
    render(
      <>
        <TabletRail />
        <Sidebar initialCollapsed />
      </>,
    );

    const tablet = screen.getByRole("complementary", { name: "Compact navigation" });
    const sidebar = screen.getByRole("complementary", { name: "Workspace navigation" });
    for (const root of [tablet, sidebar]) {
      expect(root.querySelectorAll("hr")).toHaveLength(5);
      for (const label of ["Learn", "Practice", "Track", "Job search"]) {
        expect(within(root).queryByText(label)).toBeNull();
      }
      expect(within(root).getByRole("list", { name: "Learn" })).toBeTruthy();
      expect(within(root).getByRole("list", { name: "Practice" })).toBeTruthy();
    }
    const sidebarNav = within(sidebar).getByRole("navigation", { name: "Main" });
    for (const link of within(sidebarNav).getAllByRole("link")) {
      expect(link.className).toContain("min-h-11");
      expect(link.className).toContain("shrink-0");
    }
  });

  it("local_theme_toggle_switches_the_document_without_calling_the_api", () => {
    vi.stubGlobal("matchMedia", () => ({
      matches: false,
      addEventListener: () => {},
      removeEventListener: () => {},
    }));
    const fetch = vi.fn();
    vi.stubGlobal("fetch", fetch);
    document.documentElement.dataset.theme = "light";
    render(<ThemeToggle localOnly />);

    fireEvent.click(screen.getByRole("switch", { name: "Dark theme" }));

    expect(document.documentElement.dataset.theme).toBe("dark");
    expect(document.cookie).toContain("theme=dark");
    expect(fetch).not.toHaveBeenCalled();
    vi.unstubAllGlobals();
    delete document.documentElement.dataset.theme;
  });
});
