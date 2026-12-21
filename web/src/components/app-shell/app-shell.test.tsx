// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { beginNavPending } from "@/lib/nav-pending";

import { Header, ThemeToggle } from "./header";
import { isCurrent, navItems, pageShortTitle, pageTitle } from "./nav";
import { Sidebar } from "./sidebar";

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
      "Career Profiles",
      "Study",
      "New Interview",
      "Interview History",
      "Job Descriptions",
      "Resume",
      "Coding Lab",
      "Interview Drills",
      "Progress & Insights",
      "Settings",
    ]);
    expect(links.map((link) => link.getAttribute("href"))).toEqual([
      "/",
      "/career-profiles",
      "/study",
      "/interviews/new",
      "/interviews",
      "/job-descriptions",
      "/resumes",
      "/coding",
      "/drills",
      "/progress",
      "/settings",
    ]);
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

  it("header_shows_email_and_sign_out", () => {
    renderShell();

    expect(screen.getByText("dev@example.com")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Sign out" })).toBeTruthy();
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
  });

  it("review_route_matches_dashboard_and_titles", () => {
    const dashboard = navItems.find((entry) => entry.href === "/")!;

    expect(isCurrent(dashboard, "/review")).toBe(true);
    for (const item of navItems.filter((entry) => entry.href !== "/")) {
      expect(isCurrent(item, "/review")).toBe(false);
    }
    expect(pageTitle("/review")).toBe("Today's review");
    expect(pageShortTitle("/review")).toBe("Review");
  });

  it("renders_dashboard_current_on_review_without_a_new_nav_link", () => {
    pathnameState.current = "/review";
    renderShell();

    const nav = within(screen.getByRole("navigation", { name: "Main" }));
    expect(nav.getByRole("link", { name: "Dashboard" }).getAttribute("aria-current")).toBe("page");
    expect(nav.queryByRole("link", { name: /Review/i })).toBeNull();
    expect(nav.getAllByRole("link")).toHaveLength(navItems.length);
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
