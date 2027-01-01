// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { StrictMode } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { formatManilaDate } from "@/lib/dates";
import { loadGlossary } from "@/lib/glossary/client";
import { loadGlossaryProgress, saveGlossaryProgress } from "@/lib/glossary/progress";
import type { GlossaryEntryView, GlossaryProgress } from "@/lib/glossary/types";
import { notifySearchNavigation } from "@/lib/search/navigation";

import { GlossaryBrowser } from "./glossary-browser";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));
vi.mock("@/lib/glossary/client", () => ({ loadGlossary: vi.fn() }));
vi.mock("@/lib/glossary/progress", () => ({
  loadGlossaryProgress: vi.fn(),
  saveGlossaryProgress: vi.fn(),
}));

const loadGlossaryMock = vi.mocked(loadGlossary);
const loadGlossaryProgressMock = vi.mocked(loadGlossaryProgress);
const saveGlossaryProgressMock = vi.mocked(saveGlossaryProgress);

function competency(
  profileKey: string,
  profileDisplayName: string,
  competencyKey: string,
  competencyDisplayName: string,
) {
  return {
    profileKey,
    profileDisplayName,
    competencyKey,
    competencyDisplayName,
    deepLink: `/career-profiles/${profileKey}/competencies/${competencyKey}`,
  };
}

function entry(overrides: Partial<GlossaryEntryView> & Pick<GlossaryEntryView, "id" | "term">): GlossaryEntryView {
  return {
    aliases: [],
    definition: `Definition for ${overrides.term}.`,
    example: null,
    relatedTermIds: [],
    relatedCompetencies: [],
    relatedQuestions: [],
    ...overrides,
  };
}

const source = entry({
  id: "source-entry",
  term: "Alpha Source",
  aliases: ["shared"],
  definition: "A shared definition for the source term.",
  example: "An example sentence for the source term.",
  relatedTermIds: ["target-entry", "missing-entry"],
  relatedCompetencies: [
    competency("dotnet-backend-engineer", ".NET Backend Engineer", "dotnet.alpha", "Alpha competency"),
  ],
  relatedQuestions: [
    {
      id: "q-two",
      question: "Second `List<T>` question?",
      level: "senior",
      profileKey: "dotnet-backend-engineer",
      profileDisplayName: ".NET Backend Engineer",
      competencyKey: "dotnet.alpha",
      competencyDisplayName: "Alpha competency",
      deepLink: "/drills?q=q-two#prep-bank",
    },
    {
      id: "q-one",
      question: "First question",
      level: "junior",
      profileKey: "dotnet-backend-engineer",
      profileDisplayName: ".NET Backend Engineer",
      competencyKey: "dotnet.alpha",
      competencyDisplayName: "Alpha competency",
      deepLink: "/drills?q=q-one#prep-bank",
    },
  ],
});

const target = entry({
  id: "target-entry",
  term: "Beta Target",
  definition: "A shared definition for the target term.",
  relatedCompetencies: [competency("ai-engineer", "AI Engineer", "ai.beta", "Beta competency")],
});

const entries = [source, target];

beforeEach(() => {
  loadGlossaryMock.mockReset();
  loadGlossaryProgressMock.mockReset();
  saveGlossaryProgressMock.mockReset();
  window.history.replaceState(null, "", "/glossary");
  Object.defineProperty(HTMLElement.prototype, "scrollIntoView", {
    configurable: true,
    writable: true,
    value: vi.fn(),
  });
});

afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

/** Sends the open report form and returns what was named. */
async function sendReport(button: HTMLElement) {
  fireEvent.click(button);
  fireEvent.click(screen.getByRole("button", { name: "Send report" }));
  await screen.findByText("Report sent.");
  const [, init] = vi.mocked(apiFetch).mock.calls.find(([path]) => path === "/api/v1/content-reports")!;
  const { contentType, contentId } = JSON.parse(String(init?.body));
  return { contentType, contentId };
}

describe("GlossaryBrowser rendering and filters", () => {
  it("R23 reports a term by its id", async () => {
    vi.mocked(apiFetch).mockResolvedValue(undefined);
    const { container } = render(
      <GlossaryBrowser initialEntries={entries} loadFailed={false} initialQuery="" />,
    );
    const second = container.querySelectorAll("article")[1];

    expect(
      await sendReport(within(second).getByRole("button", { name: "Report a problem" })),
    ).toEqual({ contentType: "glossary_term", contentId: second.id });
  });

  it("renders grouped letters, entry anchors, aliases, examples and related link groups in API order", () => {
    const { container } = render(
      <GlossaryBrowser initialEntries={entries} loadFailed={false} initialQuery="" />,
    );

    expect(screen.getByRole("status").textContent).toBe("Showing 2 of 2 terms.");
    expect(screen.getAllByRole("button", { name: "Report a problem" })).toHaveLength(2);
    const headings = screen.getAllByRole("heading", { level: 2 });
    expect(headings.map((heading) => [heading.id, heading.textContent])).toEqual([
      ["glossary-letter-A", "A"],
      ["glossary-letter-B", "B"],
    ]);
    for (const heading of headings) {
      expect(heading.className).toContain("scroll-mt-16");
    }
    const letters = screen.getByRole("navigation", { name: "Glossary letters" });
    expect(letters.className.split(/\s+/)).toContain("flex-wrap");
    const letterLinks = within(letters).getAllByRole("link");
    expect(
      letterLinks.map((link) => [
        link.getAttribute("href"),
        link.getAttribute("aria-label"),
        link.textContent,
      ]),
    ).toEqual([
      ["#glossary-letter-A", "Jump to A", "A"],
      ["#glossary-letter-B", "Jump to B", "B"],
    ]);
    for (const link of letterLinks) {
      expect(link.className.split(/\s+/)).toContain("min-h-11");
      expect(link.className.split(/\s+/)).toContain("min-w-11");
    }
    const sourceArticle = container.querySelector("#source-entry") as HTMLElement;
    expect(sourceArticle.getAttribute("aria-labelledby")).toBe("glossary-term-source-entry");
    expect(sourceArticle.getAttribute("tabindex")).toBe("-1");
    expect(sourceArticle.className).toContain("scroll-mt-16");
    expect(sourceArticle.className).toContain("focus-visible");
    expect(within(sourceArticle).getByRole("heading", { level: 3, name: "Alpha Source" }).id).toBe(
      "glossary-term-source-entry",
    );
    expect(within(sourceArticle).getByText("Also called: shared")).toBeTruthy();
    expect(within(sourceArticle).getByText("Example")).toBeTruthy();
    expect(within(sourceArticle).getByText("An example sentence for the source term.")).toBeTruthy();

    const disclosure = sourceArticle.querySelector("details");
    expect(disclosure).toBeTruthy();
    expect(disclosure?.open).toBe(false);
    expect(within(sourceArticle).getByText("Related learning").tagName).toBe("SUMMARY");
    const relatedHeadings = within(sourceArticle)
      .getAllByRole("heading", { level: 4 })
      .map((heading) => heading.textContent);
    expect(relatedHeadings).toEqual(["Related terms", "Related competencies", "Related prep questions"]);
    for (const heading of within(sourceArticle).getAllByRole("heading", { level: 4 })) {
      expect(disclosure?.contains(heading)).toBe(true);
    }
    expect(within(sourceArticle).queryByRole("link", { name: "missing-entry" })).toBeNull();
    const relatedTermLink = within(sourceArticle).getByRole("link", { name: "Beta Target" });
    expect(relatedTermLink.getAttribute("href")).toBe("/glossary#target-entry");
    expect(relatedTermLink.className).toContain("min-w-11");
    const relatedCompetencyLink = within(sourceArticle).getByRole("link", {
      name: /Alpha competency/,
    });
    expect(relatedCompetencyLink.getAttribute("href")).toBe(
      "/career-profiles/dotnet-backend-engineer/competencies/dotnet.alpha",
    );
    expect(relatedCompetencyLink.className).toContain("min-w-11");

    const questionItems = within(sourceArticle).getAllByRole("listitem").slice(-2);
    expect(questionItems.map((item) => item.textContent)).toEqual([
      "SeniorSecond List<T> question?",
      "JuniorFirst question",
    ]);
    const seniorItem = questionItems[0];
    expect(seniorItem.firstElementChild?.tagName).toBe("SPAN");
    expect(seniorItem.firstElementChild?.textContent).toBe("Senior");
    const questionLink = within(seniorItem).getByRole("link", { name: "Second List<T> question?" });
    expect(questionLink.getAttribute("href")).toBe("/drills?q=q-two#prep-bank");
    expect(questionLink.className).toContain("min-w-11");
    expect([...questionLink.querySelectorAll("code")].map((node) => node.textContent)).toEqual([
      "List<T>",
    ]);
    expect(seniorItem.textContent).not.toContain("`");

    const targetArticle = container.querySelector("#target-entry") as HTMLElement;
    const targetDisclosure = targetArticle.querySelector("details");
    expect(targetDisclosure).toBeTruthy();
    expect(targetDisclosure?.open).toBe(false);
    expect(within(targetArticle).getByText("Related learning").tagName).toBe("SUMMARY");
    expect(within(targetArticle).queryByRole("heading", { level: 4, name: "Related terms" })).toBeNull();
    expect(
      within(targetArticle).queryByRole("heading", { level: 4, name: "Related prep questions" }),
    ).toBeNull();
    expect(
      within(targetArticle).getByRole("heading", { level: 4, name: "Related competencies" }),
    ).toBeTruthy();
  });

  it("searches term, alias and definition case-insensitively but not example text", () => {
    render(<GlossaryBrowser initialEntries={entries} loadFailed={false} initialQuery="" />);
    const search = screen.getByLabelText("Search glossary") as HTMLInputElement;
    expect(search.placeholder).toBe("Search terms or definitions");
    expect(search.parentElement?.className).toContain("sm:col-span-2");

    fireEvent.change(search, { target: { value: "SHARED" } });
    expect(screen.getByRole("status").textContent).toBe("Showing 2 of 2 terms.");

    fireEvent.change(search, { target: { value: "alpha" } });
    expect(screen.getByRole("status").textContent).toBe("Showing 1 of 2 terms.");
    expect(screen.getByRole("heading", { level: 3, name: "Alpha Source" })).toBeTruthy();

    fireEvent.change(search, { target: { value: "example sentence" } });
    expect(screen.getByText("No terms match your search and filters. Try another term or clear the filters.")).toBeTruthy();
  });

  it("filters by profile and competency with AND, narrows and resets competency options", () => {
    render(<GlossaryBrowser initialEntries={entries} loadFailed={false} initialQuery="" />);
    const profile = screen.getByLabelText("Career Profile") as HTMLSelectElement;
    const competency = screen.getByLabelText("Competency") as HTMLSelectElement;

    expect(profile.className).toContain("field-input");
    expect(competency.className).toContain("field-input");
    expect([...profile.options].map((option) => [option.value, option.textContent])).toEqual([
      ["all", "All profiles"],
      ["dotnet-backend-engineer", ".NET Backend Engineer"],
      ["ai-engineer", "AI Engineer"],
    ]);
    expect([...competency.options].map((option) => [option.value, option.textContent])).toEqual([
      ["all", "All competencies"],
      ["dotnet-backend-engineer:dotnet.alpha", "Alpha competency — .NET Backend Engineer"],
      ["ai-engineer:ai.beta", "Beta competency — AI Engineer"],
    ]);

    fireEvent.change(competency, { target: { value: "ai-engineer:ai.beta" } });
    expect(screen.getByRole("status").textContent).toBe("Showing 1 of 2 terms.");
    expect(screen.getByRole("heading", { level: 3, name: "Beta Target" })).toBeTruthy();

    fireEvent.change(profile, { target: { value: "dotnet-backend-engineer" } });
    expect(competency.value).toBe("all");
    expect([...competency.options].map((option) => option.value)).toEqual([
      "all",
      "dotnet-backend-engineer:dotnet.alpha",
    ]);
    expect(screen.getByRole("status").textContent).toBe("Showing 1 of 2 terms.");

    fireEvent.change(competency, { target: { value: "dotnet-backend-engineer:dotnet.alpha" } });
    expect(screen.getByRole("heading", { level: 3, name: "Alpha Source" })).toBeTruthy();

    fireEvent.change(profile, { target: { value: "ai-engineer" } });
    expect(competency.value).toBe("all");
    expect(screen.queryByRole("heading", { level: 3, name: "Alpha Source" })).toBeNull();
  });

  it("initializes profile and competency filters from optional initial values and resets on clear", () => {
    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery=""
        initialProfileKey="dotnet-backend-engineer"
        initialCompetencyKey="dotnet-backend-engineer:dotnet.alpha"
      />,
    );
    const profile = screen.getByLabelText("Career Profile") as HTMLSelectElement;
    const competency = screen.getByLabelText("Competency") as HTMLSelectElement;

    expect(profile.value).toBe("dotnet-backend-engineer");
    expect(competency.value).toBe("dotnet-backend-engineer:dotnet.alpha");
    expect([...competency.options].map((option) => option.value)).toEqual([
      "all",
      "dotnet-backend-engineer:dotnet.alpha",
    ]);
    expect(screen.getByRole("status").textContent).toBe("Showing 1 of 2 terms.");
    expect(screen.getByRole("heading", { level: 3, name: "Alpha Source" })).toBeTruthy();
    expect(screen.queryByRole("heading", { level: 3, name: "Beta Target" })).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Clear filters" }));
    expect(profile.value).toBe("all");
    expect(competency.value).toBe("all");
    expect(screen.getByRole("status").textContent).toBe("Showing 2 of 2 terms.");
  });

  it("initializes a profile-only filter and keeps competency at all", () => {
    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery=""
        initialProfileKey="ai-engineer"
      />,
    );
    const profile = screen.getByLabelText("Career Profile") as HTMLSelectElement;
    const competency = screen.getByLabelText("Competency") as HTMLSelectElement;

    expect(profile.value).toBe("ai-engineer");
    expect(competency.value).toBe("all");
    expect([...competency.options].map((option) => option.value)).toEqual([
      "all",
      "ai-engineer:ai.beta",
    ]);
    expect(screen.getByRole("heading", { level: 3, name: "Beta Target" })).toBeTruthy();
    expect(screen.queryByRole("heading", { level: 3, name: "Alpha Source" })).toBeNull();
  });

  it("puts the letter navigation inside the glossary view only when more than one letter is visible", () => {
    render(
      <GlossaryBrowser initialEntries={entries} loadFailed={false} initialQuery="" />,
    );
    expect(screen.getByRole("navigation", { name: "Glossary letters" })).toBeTruthy();
    fireEvent.change(screen.getByLabelText("Search glossary"), { target: { value: "alpha" } });
    expect(screen.queryByRole("navigation", { name: "Glossary letters" })).toBeNull();
  });

  it("renders exactly one Clear filters button in the controls row and resets all filters", () => {
    render(<GlossaryBrowser initialEntries={entries} loadFailed={false} initialQuery="" />);
    expect(screen.queryByRole("button", { name: "Clear filters" })).toBeNull();

    fireEvent.change(screen.getByLabelText("Search glossary"), { target: { value: "nope" } });
    expect(screen.getAllByRole("button", { name: "Clear filters" })).toHaveLength(1);
    expect(
      screen.getByText("No terms match your search and filters. Try another term or clear the filters."),
    ).toBeTruthy();
    expect(screen.getAllByRole("button", { name: "Clear filters" })).toHaveLength(1);

    fireEvent.change(screen.getByLabelText("Career Profile"), { target: { value: "dotnet-backend-engineer" } });
    fireEvent.change(screen.getByLabelText("Competency"), { target: { value: "dotnet-backend-engineer:dotnet.alpha" } });
    expect(screen.getAllByRole("button", { name: "Clear filters" })).toHaveLength(1);

    fireEvent.click(screen.getByRole("button", { name: "Clear filters" }));
    expect(screen.queryByRole("button", { name: "Clear filters" })).toBeNull();
    expect((screen.getByLabelText("Search glossary") as HTMLInputElement).value).toBe("");
    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe("all");
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe("all");
    expect(screen.getByRole("status").textContent).toBe("Showing 2 of 2 terms.");
  });

  it("keeps Clear filters in the same desktop row as the styled filter controls", () => {
    render(<GlossaryBrowser initialEntries={entries} loadFailed={false} initialQuery="" />);
    fireEvent.change(screen.getByLabelText("Search glossary"), { target: { value: "alpha" } });
    const search = screen.getByLabelText("Search glossary");
    const profile = screen.getByLabelText("Career Profile");
    const competency = screen.getByLabelText("Competency");
    const clear = screen.getByRole("button", { name: "Clear filters" });
    const grid = search.parentElement?.parentElement;
    expect(grid?.className).toContain("lg:grid-cols");
    expect(grid?.contains(profile)).toBe(true);
    expect(grid?.contains(competency)).toBe(true);
    expect(grid?.contains(clear)).toBe(true);
  });

  it("hides the letter links when only one letter is shown", () => {
    render(
      <GlossaryBrowser initialEntries={[source]} loadFailed={false} initialQuery="" />,
    );
    expect(screen.queryByRole("navigation", { name: "Glossary letters" })).toBeNull();
  });

  it("shows the empty catalog copy when there are no entries", () => {
    render(<GlossaryBrowser initialEntries={[]} loadFailed={false} initialQuery="" />);

    expect(screen.getByText("No glossary terms are available yet.")).toBeTruthy();
    expect(screen.getByRole("status").textContent).toBe("Showing 0 of 0 terms.");
  });
});

describe("GlossaryBrowser URL and related link behavior", () => {
  it("never mutates history or location while typing, filtering or clearing", () => {
    const replaceState = vi.spyOn(window.history, "replaceState");
    const pushState = vi.spyOn(window.history, "pushState");
    render(<GlossaryBrowser initialEntries={entries} loadFailed={false} initialQuery="" />);

    fireEvent.change(screen.getByLabelText("Search glossary"), { target: { value: "shared" } });
    fireEvent.change(screen.getByLabelText("Career Profile"), { target: { value: "ai-engineer" } });
    fireEvent.change(screen.getByLabelText("Competency"), { target: { value: "ai-engineer:ai.beta" } });
    fireEvent.click(screen.getByRole("button", { name: "Clear filters" }));

    expect(replaceState).not.toHaveBeenCalled();
    expect(pushState).not.toHaveBeenCalled();
    expect(`${window.location.pathname}${window.location.search}${window.location.hash}`).toBe("/glossary");
  });

  it("resets filters and replaces the URL on a related-term click when the target is hidden", () => {
    const replaceState = vi.spyOn(window.history, "replaceState");
    const { container } = render(
      <GlossaryBrowser initialEntries={entries} loadFailed={false} initialQuery="alpha" />,
    );
    fireEvent.change(screen.getByLabelText("Career Profile"), {
      target: { value: "dotnet-backend-engineer" },
    });
    window.history.replaceState(null, "", "/glossary?q=alpha");
    replaceState.mockClear();

    fireEvent.click(screen.getAllByRole("link", { name: "Beta Target" })[0]);

    expect(replaceState).toHaveBeenCalledWith(null, "", "/glossary#target-entry");
    expect((screen.getByLabelText("Search glossary") as HTMLInputElement).value).toBe("");
    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe("all");
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe("all");
    const targetArticle = container.querySelector("#target-entry") as HTMLElement;
    expect(document.activeElement).toBe(targetArticle);
    expect(targetArticle.scrollIntoView).toHaveBeenCalledWith({ block: "start" });
    expect(window.location.pathname + window.location.search + window.location.hash).toBe(
      "/glossary#target-entry",
    );
  });

  it("keeps query, filters and URL when the related-term target is already visible", () => {
    const replaceState = vi.spyOn(window.history, "replaceState");
    render(<GlossaryBrowser initialEntries={entries} loadFailed={false} initialQuery="shared" />);
    window.history.replaceState(null, "", "/glossary?q=shared");
    replaceState.mockClear();

    fireEvent.click(screen.getAllByRole("link", { name: "Beta Target" })[0]);

    expect(replaceState).not.toHaveBeenCalled();
    expect((screen.getByLabelText("Search glossary") as HTMLInputElement).value).toBe("shared");
    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe("all");
    expect(document.activeElement?.id).toBe("target-entry");
    expect(window.location.search).toBe("?q=shared");
  });

  it("leaves modified clicks to the browser", () => {
    const replaceState = vi.spyOn(window.history, "replaceState");
    render(<GlossaryBrowser initialEntries={entries} loadFailed={false} initialQuery="alpha" />);
    const link = screen.getAllByRole("link", { name: "Beta Target" })[0] as HTMLAnchorElement;
    const event = new MouseEvent("click", {
      bubbles: true,
      cancelable: true,
      button: 0,
      ctrlKey: true,
    });
    link.dispatchEvent(event);
    expect(event.defaultPrevented).toBe(false);
    expect(replaceState).not.toHaveBeenCalled();
    expect((screen.getByLabelText("Search glossary") as HTMLInputElement).value).toBe("alpha");

    const middle = new MouseEvent("click", {
      bubbles: true,
      cancelable: true,
      button: 1,
    });
    link.dispatchEvent(middle);
    expect(middle.defaultPrevented).toBe(false);
    expect(replaceState).not.toHaveBeenCalled();
  });
});

describe("GlossaryBrowser hash targeting", () => {
  it("resets hidden initial hash targets and replaces the URL canonically", () => {
    const replaceState = vi.spyOn(window.history, "replaceState");
    window.history.replaceState(null, "", "/glossary?q=alpha#target-entry");
    replaceState.mockClear();
    render(<GlossaryBrowser initialEntries={entries} loadFailed={false} initialQuery="alpha" />);

    expect(replaceState).toHaveBeenCalledWith(null, "", "/glossary#target-entry");
    expect((screen.getByLabelText("Search glossary") as HTMLInputElement).value).toBe("");
    expect(document.activeElement?.id).toBe("target-entry");
    expect(window.location.pathname + window.location.search + window.location.hash).toBe(
      "/glossary#target-entry",
    );
  });

  it("ignores a letter hash without changing filters or the URL", () => {
    const replaceState = vi.spyOn(window.history, "replaceState");
    window.history.replaceState(null, "", "/glossary?q=alpha#glossary-letter-B");
    replaceState.mockClear();
    render(
      <GlossaryBrowser initialEntries={entries} loadFailed={false} initialQuery="alpha" />,
    );

    expect(replaceState).not.toHaveBeenCalled();
    expect((screen.getByLabelText("Search glossary") as HTMLInputElement).value).toBe("alpha");
    expect(window.location.hash).toBe("#glossary-letter-B");
  });

  it("clears a default profile filter for a hash target that belongs to another profile", () => {
    const replaceState = vi.spyOn(window.history, "replaceState");
    window.history.replaceState(null, "", "/glossary#target-entry");
    replaceState.mockClear();
    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery=""
        initialProfileKey="dotnet-backend-engineer"
      />,
    );

    expect(replaceState).toHaveBeenCalledWith(null, "", "/glossary#target-entry");
    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe("all");
    expect([...(screen.getByLabelText("Career Profile") as HTMLSelectElement).options].map(
      (option) => option.value,
    )).toContain("all");
    expect(document.activeElement?.id).toBe("target-entry");
    expect(screen.getByRole("heading", { level: 3, name: "Alpha Source" })).toBeTruthy();
  });

  it("keeps the query and URL for an initially visible hash target", () => {
    const replaceState = vi.spyOn(window.history, "replaceState");
    window.history.replaceState(null, "", "/glossary?q=target#target-entry");
    replaceState.mockClear();
    render(<GlossaryBrowser initialEntries={entries} loadFailed={false} initialQuery="target" />);

    expect(replaceState).not.toHaveBeenCalled();
    expect((screen.getByLabelText("Search glossary") as HTMLInputElement).value).toBe("target");
    expect(document.activeElement?.id).toBe("target-entry");
    expect(window.location.search).toBe("?q=target");
  });

  it("handles hashchange for hidden, visible and unknown targets", () => {
    const replaceState = vi.spyOn(window.history, "replaceState");
    render(<GlossaryBrowser initialEntries={entries} loadFailed={false} initialQuery="alpha" />);
    fireEvent.change(screen.getByLabelText("Search glossary"), { target: { value: "alpha" } });
    window.history.replaceState(null, "", "/glossary?q=alpha");
    replaceState.mockClear();

    window.history.replaceState(null, "", "/glossary?q=alpha#target-entry");
    replaceState.mockClear();
    act(() => {
      window.dispatchEvent(new HashChangeEvent("hashchange"));
    });
    expect(replaceState).toHaveBeenCalledWith(null, "", "/glossary#target-entry");
    expect((screen.getByLabelText("Search glossary") as HTMLInputElement).value).toBe("");
    expect(document.activeElement?.id).toBe("target-entry");

    fireEvent.change(screen.getByLabelText("Search glossary"), { target: { value: "target" } });
    window.history.replaceState(null, "", "/glossary?q=target");
    replaceState.mockClear();
    document.body.focus();
    window.history.replaceState(null, "", "/glossary?q=target#target-entry");
    replaceState.mockClear();
    act(() => {
      window.dispatchEvent(new HashChangeEvent("hashchange"));
    });
    expect(replaceState).not.toHaveBeenCalled();
    expect((screen.getByLabelText("Search glossary") as HTMLInputElement).value).toBe("target");
    expect(document.activeElement?.id).toBe("target-entry");

    window.history.replaceState(null, "", "/glossary#unknown-entry");
    replaceState.mockClear();
    act(() => {
      window.dispatchEvent(new HashChangeEvent("hashchange"));
    });
    expect(replaceState).not.toHaveBeenCalled();
    expect(window.location.hash).toBe("#unknown-entry");
  });
});

describe("GlossaryBrowser search navigation", () => {
  it("R18 closes practice and shows the entry that Search opened", async () => {
    window.history.replaceState(null, "", "/glossary");
    render(
      <GlossaryBrowser initialEntries={entries} loadFailed={false} initialQuery="" initialProgress={{}} />,
    );
    fireEvent.click(screen.getByRole("button", { name: "Practice terms" }));

    act(() => notifySearchNavigation("/drills#target-entry"));
    expect(screen.getByRole("region", { name: "Glossary practice" })).toBeTruthy();

    act(() => notifySearchNavigation("/glossary#target-entry"));
    expect(screen.queryByRole("region", { name: "Glossary practice" })).toBeNull();
    await waitFor(() => expect(document.activeElement?.id).toBe("target-entry"));
  });
});

describe("GlossaryBrowser load failure and retry", () => {
  it("shows the alert, loading status, retry success and retry failure", async () => {
    const deferred: Array<(value: GlossaryEntryView[]) => void> = [];
    loadGlossaryMock.mockImplementationOnce(
      () =>
        new Promise<GlossaryEntryView[]>((resolve) => {
          deferred.push(resolve);
        }),
    );
    loadGlossaryMock.mockRejectedValueOnce(new Error("offline"));

    render(<GlossaryBrowser initialEntries={[]} loadFailed initialQuery="" />);
    expect(screen.getByRole("alert").textContent).toContain("Couldn't load the glossary. Try again.");
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    expect(screen.getByRole("status").textContent).toBe("Loading glossary…");

    await act(async () => {
      deferred[0](entries);
    });
    expect(await screen.findByRole("heading", { level: 3, name: "Alpha Source" })).toBeTruthy();
    expect(screen.getByRole("status").textContent).toBe("Showing 2 of 2 terms.");

    cleanup();
    render(<GlossaryBrowser initialEntries={[]} loadFailed initialQuery="" />);
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    expect(await screen.findByRole("alert")).toBeTruthy();
    expect(loadGlossaryMock).toHaveBeenCalledTimes(2);
  });

  it("retries successfully after a StrictMode effect cleanup and remount", async () => {
    loadGlossaryMock.mockResolvedValue(entries);
    render(
      <StrictMode>
        <GlossaryBrowser initialEntries={[]} loadFailed initialQuery="" />
      </StrictMode>,
    );
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    await waitFor(() =>
      expect(screen.getByRole("heading", { level: 3, name: "Alpha Source" })).toBeTruthy(),
    );
    expect(screen.getByRole("status").textContent).toBe("Showing 2 of 2 terms.");
  });

  it("ignores a retry response that settles after unmount", async () => {
    let resolveRequest: (value: GlossaryEntryView[]) => void = () => undefined;
    loadGlossaryMock.mockImplementationOnce(
      () =>
        new Promise<GlossaryEntryView[]>((resolve) => {
          resolveRequest = resolve;
        }),
    );
    const errorSpy = vi.spyOn(console, "error").mockImplementation(() => undefined);
    const view = render(<GlossaryBrowser initialEntries={[]} loadFailed initialQuery="" />);
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    view.unmount();
    await act(async () => {
      resolveRequest(entries);
      await Promise.resolve();
    });
    expect(errorSpy).not.toHaveBeenCalled();
  });

  it("shows the Not-loaded browser status only after retry actions", async () => {
    loadGlossaryMock.mockResolvedValue(entries);
    render(<GlossaryBrowser initialEntries={[]} loadFailed initialQuery="" />);
    fireEvent.click(screen.getByRole("button", { name: "Retry" }));
    await waitFor(() =>
      expect(screen.getByRole("heading", { level: 3, name: "Alpha Source" })).toBeTruthy(),
    );
  });
});

function progressEntry(
  termId: string,
  overrides: Partial<GlossaryProgress[string]> = {},
): GlossaryProgress[string] {
  return {
    rating: "needs-practice",
    ratedAt: "2026-12-20T08:00:00Z",
    saved: true,
    updatedAt: "2026-12-20T09:00:00Z",
    ...overrides,
  };
}

function mockSaveSuccess() {
  saveGlossaryProgressMock.mockImplementation(async (_termId, input) => ({
    rating: input.rating,
    ratedAt: input.rating === null ? null : "2026-12-20T10:00:00Z",
    saved: input.saved,
    updatedAt: "2026-12-20T10:00:00Z",
  }));
}

function article(id: string): HTMLElement {
  return document.getElementById(id) as HTMLElement;
}

describe("GlossaryBrowser progress and saved filter", () => {
  it("shows inline progress and toggles bookmarks preserving the current rating", async () => {
    mockSaveSuccess();
    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery=""
        initialProgress={{
          "source-entry": progressEntry("source-entry"),
          "target-entry": progressEntry("target-entry", {
            rating: "got-it",
            ratedAt: "2026-12-19T08:00:00Z",
            saved: false,
          }),
        }}
      />,
    );

    const sourceArticle = article("source-entry");
    const targetArticle = article("target-entry");
    expect(within(sourceArticle).getByText("Progress: Needs practice · Saved")).toBeTruthy();
    expect(
      within(sourceArticle).getByRole("button", { name: "Saved Alpha Source" }).getAttribute(
        "aria-pressed",
      ),
    ).toBe("true");
    expect(within(targetArticle).getByText("Progress: Got it")).toBeTruthy();
    expect(
      within(targetArticle).getByRole("button", { name: "Save term Beta Target" }).getAttribute(
        "aria-pressed",
      ),
    ).toBe("false");

    fireEvent.click(within(targetArticle).getByRole("button", { name: "Save term Beta Target" }));

    await waitFor(() =>
      expect(saveGlossaryProgressMock).toHaveBeenCalledWith("target-entry", {
        rating: "got-it",
        saved: true,
      }),
    );
    expect(await within(targetArticle).findByText("Progress: Got it · Saved")).toBeTruthy();
    expect(
      within(targetArticle).getByRole("button", { name: "Saved Beta Target" }),
    ).toBeTruthy();
  });

  it("ignores unknown progress ids, keeps focus while saving and shows scoped bookmark errors", async () => {
    let rejectSave: (error: Error) => void = () => undefined;
    saveGlossaryProgressMock.mockImplementationOnce(
      () =>
        new Promise((_, reject) => {
          rejectSave = reject;
        }),
    );
    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery=""
        initialProgress={{
          "missing-entry": progressEntry("missing-entry"),
          "source-entry": progressEntry("source-entry", { rating: null, ratedAt: null, saved: false }),
        }}
      />,
    );

    expect(screen.getAllByText("Progress: Not practiced")).toHaveLength(2);
    const sourceArticle = article("source-entry");
    const saveButton = within(sourceArticle).getByRole("button", {
      name: "Save term Alpha Source",
    }) as HTMLButtonElement;
    saveButton.focus();
    fireEvent.click(saveButton);
    // Still focusable while saving, and a second press is ignored.
    expect(saveButton.getAttribute("aria-disabled")).toBe("true");
    expect(saveButton.disabled).toBe(false);
    expect(document.activeElement).toBe(saveButton);
    fireEvent.click(saveButton);
    expect(saveGlossaryProgressMock).toHaveBeenCalledTimes(1);

    await act(async () => {
      rejectSave(new Error("boom"));
      await Promise.resolve();
    });

    expect(within(sourceArticle).getByRole("alert").textContent).toBe(
      "Couldn't update saved terms. Try again.",
    );
    expect(within(sourceArticle).getByText("Progress: Not practiced")).toBeTruthy();
    expect(saveButton.getAttribute("aria-disabled")).toBeNull();
    expect(document.activeElement).toBe(saveButton);
  });

  it("moves focus to Saved only when unsaving removes the row", async () => {
    mockSaveSuccess();
    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery=""
        initialProgress={{ "source-entry": progressEntry("source-entry") }}
      />,
    );
    const savedOnly = screen.getByRole("button", { name: "Saved only" });
    fireEvent.click(savedOnly);
    const saved = screen.getByRole("button", { name: "Saved Alpha Source" });
    saved.focus();
    fireEvent.click(saved);

    await waitFor(() =>
      expect(screen.queryByRole("heading", { level: 3, name: "Alpha Source" })).toBeNull(),
    );
    expect(document.activeElement).toBe(savedOnly);
  });

  it("filters to saved terms and resets saved-only with Clear filters", () => {
    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery=""
        initialProgress={{
          "source-entry": progressEntry("source-entry"),
          "target-entry": progressEntry("target-entry", { saved: false }),
        }}
      />,
    );

    const savedOnly = screen.getByRole("button", { name: "Saved only" });
    expect(savedOnly.getAttribute("aria-pressed")).toBe("false");
    fireEvent.click(savedOnly);
    expect(savedOnly.getAttribute("aria-pressed")).toBe("true");
    expect(screen.getByRole("status").textContent).toBe("Showing 1 of 2 terms.");
    expect(screen.getByRole("heading", { level: 3, name: "Alpha Source" })).toBeTruthy();
    expect(screen.queryByRole("heading", { level: 3, name: "Beta Target" })).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Clear filters" }));
    expect(savedOnly.getAttribute("aria-pressed")).toBe("false");
    expect(screen.getByRole("status").textContent).toBe("Showing 2 of 2 terms.");
    expect(screen.getByRole("heading", { level: 3, name: "Beta Target" })).toBeTruthy();
  });

  it("shows progress errors, retries to ready and keeps entries visible on retry failure", async () => {
    let resolveProgress: (value: GlossaryProgress) => void = () => undefined;
    loadGlossaryProgressMock.mockRejectedValueOnce(new Error("still failing"));
    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery=""
        initialProgress={null}
      />,
    );

    expect(screen.getByText("Couldn't load glossary progress. Try again.")).toBeTruthy();
    expect(screen.getByRole("heading", { level: 3, name: "Alpha Source" })).toBeTruthy();
    expect(
      (screen.getByRole("button", { name: "Saved only" }) as HTMLButtonElement).disabled,
    ).toBe(true);
    expect(
      (screen.getByRole("button", { name: "Practice terms" }) as HTMLButtonElement).disabled,
    ).toBe(true);
    expect(screen.queryByRole("button", { name: "Save term Alpha Source" })).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Retry glossary progress" }));
    await act(async () => {
      await Promise.resolve();
    });
    expect(screen.getByText("Couldn't load glossary progress. Try again.")).toBeTruthy();
    expect(screen.getByRole("heading", { level: 3, name: "Alpha Source" })).toBeTruthy();

    loadGlossaryProgressMock.mockReset();
    loadGlossaryProgressMock.mockImplementationOnce(
      () =>
        new Promise((resolve) => {
          resolveProgress = resolve;
        }),
    );
    fireEvent.click(screen.getByRole("button", { name: "Retry glossary progress" }));
    expect(screen.getByText("Loading glossary progress.")).toBeTruthy();
    await act(async () => {
      resolveProgress({ "source-entry": progressEntry("source-entry") });
      await Promise.resolve();
    });

    expect(screen.queryByText("Couldn't load glossary progress. Try again.")).toBeNull();
    expect(
      (screen.getByRole("button", { name: "Saved only" }) as HTMLButtonElement).disabled,
    ).toBe(false);
    expect(
      within(article("source-entry")).getByText("Progress: Needs practice · Saved"),
    ).toBeTruthy();
  });
});

describe("GlossaryBrowser practice mode", () => {
  it("builds a deterministic session, reveals before rating and supports Next, Finish and Exit", async () => {
    mockSaveSuccess();
    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery=""
        initialProgress={{
          "source-entry": progressEntry("source-entry", {
            rating: "got-it",
            ratedAt: "2026-12-19T08:00:00Z",
            saved: false,
          }),
          "target-entry": progressEntry("target-entry", {
            rating: "needs-practice",
            ratedAt: "2026-12-20T08:00:00Z",
            saved: true,
          }),
        }}
      />,
    );

    const practiceTrigger = screen.getByRole("button", { name: "Practice terms" });
    expect(practiceTrigger.className.split(/\s+/)).toContain("bg-primary");
    fireEvent.click(practiceTrigger);
    const panel = screen.getByRole("region", { name: "Glossary practice" });
    expect(within(panel).getByText("Term 1 of 2")).toBeTruthy();
    expect(within(panel).getByRole("heading", { level: 3, name: "Beta Target" })).toBeTruthy();
    expect(within(panel).queryByText("A shared definition for the target term.")).toBeNull();
    expect(screen.queryByLabelText("Search glossary")).toBeNull();
    expect(screen.queryByLabelText("Career Profile")).toBeNull();
    expect(screen.queryByLabelText("Competency")).toBeNull();
    expect(screen.queryByRole("button", { name: "Saved only" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Practice terms" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Save term Beta Target" })).toBeNull();
    expect(screen.queryByText(/Showing 2 of 2 terms/)).toBeNull();

    const revealButton = within(panel).getByRole("button", {
      name: "Reveal definition for Beta Target",
    });
    expect(revealButton.className).toContain("bg-primary");
    const termHeading = within(panel).getByRole("heading", { level: 3, name: "Beta Target" });
    expect(termHeading.getAttribute("tabindex")).toBe("-1");
    expect(document.activeElement).toBe(termHeading);
    expect(within(panel).queryByRole("button", { name: "Needs practice for Beta Target" })).toBeNull();
    expect(within(panel).queryByRole("button", { name: "Got it for Beta Target" })).toBeNull();
    expect(
      within(panel).getByRole("button", { name: "Saved in practice for Beta Target" }),
    ).toBeTruthy();
    // Before reveal the only forward action is Reveal; skipping is a quiet ghost button.
    expect(within(panel).queryByRole("button", { name: "Next term" })).toBeNull();
    const skip = within(panel).getByRole("button", { name: "Skip term" });
    expect(skip.className.split(/\s+/)).not.toContain("bg-primary");
    expect(skip.className.split(/\s+/)).not.toContain("border-border");
    expect(within(panel).getByRole("button", { name: "Exit practice" })).toBeTruthy();

    fireEvent.click(revealButton);
    const definition = within(panel).getByText("A shared definition for the target term.");
    expect(definition.getAttribute("tabindex")).toBe("-1");
    expect(document.activeElement).toBe(definition);
    const needsButton = within(panel).getByRole("button", {
      name: "Needs practice for Beta Target",
    }) as HTMLButtonElement;
    const gotItButton = within(panel).getByRole("button", {
      name: "Got it for Beta Target",
    }) as HTMLButtonElement;
    expect(needsButton.disabled).toBe(false);
    expect(gotItButton.disabled).toBe(false);
    const hideButton = within(panel).getByRole("button", {
      name: "Hide definition for Beta Target",
    });
    expect(hideButton.className.split(/\s+/)).not.toContain("bg-primary");
    expect(hideButton.className).toContain("bg-surface");

    fireEvent.click(gotItButton);
    await waitFor(() =>
      expect(saveGlossaryProgressMock).toHaveBeenCalledWith("target-entry", {
        rating: "got-it",
        saved: true,
        rated: true,
      }),
    );
    // The pressed state follows the saved response, so wait for the save to settle.
    await waitFor(() =>
      expect(
        within(panel).getByRole("button", { name: "Got it for Beta Target" }).getAttribute(
          "aria-pressed",
        ),
      ).toBe("true"),
    );

    saveGlossaryProgressMock.mockClear();
    fireEvent.click(within(panel).getByRole("button", { name: "Got it for Beta Target" }));
    await waitFor(() =>
      expect(saveGlossaryProgressMock).toHaveBeenCalledWith("target-entry", {
        rating: null,
        saved: true,
        rated: false,
      }),
    );
    await waitFor(() =>
      expect(
        within(panel).getByRole("button", { name: "Got it for Beta Target" }).getAttribute(
          "aria-pressed",
        ),
      ).toBe("false"),
    );

    fireEvent.click(within(panel).getByRole("button", { name: "Next term" }));
    expect(within(panel).getByText("Term 2 of 2")).toBeTruthy();
    expect(within(panel).getByRole("heading", { level: 3, name: "Alpha Source" })).toBeTruthy();
    expect(document.activeElement).toBe(
      within(panel).getByRole("heading", { level: 3, name: "Alpha Source" }),
    );
    expect(within(panel).queryByText("A shared definition for the source term.")).toBeNull();
    expect(
      within(panel).getByRole("button", { name: "Reveal definition for Alpha Source" }).getAttribute(
        "aria-expanded",
      ),
    ).toBe("false");
    expect(within(panel).queryByRole("button", { name: "Finish practice" })).toBeNull();

    fireEvent.click(within(panel).getByRole("button", { name: "Skip and finish" }));
    expect(screen.queryByRole("region", { name: "Glossary practice" })).toBeNull();
    fireEvent.click(screen.getByRole("button", { name: "Back to the glossary" }));
    await waitFor(() =>
      expect(document.activeElement).toBe(screen.getByRole("button", { name: "Practice terms" })),
    );

    fireEvent.click(screen.getByRole("button", { name: "Practice terms" }));
    fireEvent.click(
      within(screen.getByRole("region", { name: "Glossary practice" })).getByRole("button", {
        name: "Exit practice",
      }),
    );
    expect(screen.queryByRole("region", { name: "Glossary practice" })).toBeNull();
    await waitFor(() =>
      expect(document.activeElement).toBe(screen.getByRole("button", { name: "Practice terms" })),
    );
  });

  it("groups practice ratings and makes Next term and Finish practice solid once rated", async () => {
    mockSaveSuccess();
    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery=""
        initialProgress={{}}
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Practice terms" }));
    const panel = screen.getByRole("region", { name: "Glossary practice" });
    const firstTerm = within(panel).getByRole("heading", { level: 3 });
    expect(firstTerm.getAttribute("tabindex")).toBe("-1");
    expect(document.activeElement).toBe(firstTerm);
    fireEvent.click(
      within(panel).getByRole("button", { name: `Reveal definition for ${firstTerm.textContent}` }),
    );

    const group = within(panel).getByRole("group", { name: "Rate this term" });
    expect(within(group).getByRole("button", { name: /^Needs practice for / })).toBeTruthy();
    expect(within(group).getByRole("button", { name: /^Got it for / })).toBeTruthy();
    const nextButton = () => within(panel).getByRole("button", { name: "Next term" });
    expect(nextButton().className.split(/\s+/)).not.toContain("bg-primary");
    expect((nextButton() as HTMLButtonElement).disabled).toBe(false);

    fireEvent.click(within(group).getByRole("button", { name: /^Got it for / }));
    await waitFor(() =>
      expect(within(group).getByRole("button", { name: /^Got it for / }).getAttribute("aria-pressed")).toBe(
        "true",
      ),
    );
    expect(nextButton().className.split(/\s+/)).toContain("bg-primary");

    fireEvent.click(nextButton());
    const secondTerm = within(panel).getByRole("heading", { level: 3 });
    expect(document.activeElement).toBe(secondTerm);
    fireEvent.click(
      within(panel).getByRole("button", { name: `Reveal definition for ${secondTerm.textContent}` }),
    );
    const finishButton = () => within(panel).getByRole("button", { name: "Finish practice" });
    expect(finishButton().className.split(/\s+/)).not.toContain("bg-primary");
    expect((finishButton() as HTMLButtonElement).disabled).toBe(false);
    const secondGroup = within(panel).getByRole("group", { name: "Rate this term" });
    fireEvent.click(within(secondGroup).getByRole("button", { name: /^Got it for / }));
    await waitFor(() => expect(finishButton().className.split(/\s+/)).toContain("bg-primary"));
  });

  it("keeps one solid primary when a term was rated in an earlier session", () => {
    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery=""
        initialProgress={{
          "source-entry": {
            rating: "got-it",
            ratedAt: "2026-12-19T10:00:00Z",
            saved: false,
            updatedAt: "2026-12-19T10:00:00Z",
          },
          "target-entry": {
            rating: "got-it",
            ratedAt: "2026-12-19T10:00:00Z",
            saved: false,
            updatedAt: "2026-12-19T10:00:00Z",
          },
        }}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: "Practice terms" }));
    const panel = screen.getByRole("region", { name: "Glossary practice" });
    const solid = within(panel)
      .getAllByRole("button")
      .filter((button) => button.className.split(/\s+/).includes("bg-primary"));
    expect(solid.map((button) => button.textContent)).toEqual(["Reveal definition"]);
    const firstTerm = within(panel).getByRole("heading", { level: 3 }).textContent;
    fireEvent.click(within(panel).getByRole("button", { name: `Reveal definition for ${firstTerm}` }));
    expect(
      within(panel).getByRole("button", { name: "Next term" }).className.split(/\s+/),
    ).not.toContain("bg-primary");
  });

  it.each([
    [undefined, "Saved."],
    ["2000-01-01T00:00:00Z", "Saved. It's in Today's review now."],
    ["2099-01-01T00:00:00Z", `Saved. Back in Today's review on ${formatManilaDate("2099-01-01T00:00:00Z")}.`],
  ])(
    "saves last time's rating again, says when it returns (%s) and focuses Next term",
    async (nextReviewAt, line) => {
      saveGlossaryProgressMock.mockResolvedValue({
        rating: "got-it",
        ratedAt: "2026-12-20T10:00:00Z",
        saved: false,
        updatedAt: "2026-12-20T10:00:00Z",
        nextReviewAt,
      });
      render(
        <GlossaryBrowser
          initialEntries={entries}
          loadFailed={false}
          initialQuery=""
          initialProgress={{
            "source-entry": progressEntry("source-entry", { rating: "got-it", saved: false }),
            "target-entry": progressEntry("target-entry", { rating: "got-it", saved: false }),
          }}
        />,
      );
      fireEvent.click(screen.getByRole("button", { name: "Practice terms" }));
      const panel = screen.getByRole("region", { name: "Glossary practice" });
      const term = within(panel).getByRole("heading", { level: 3 }).textContent;
      fireEvent.click(within(panel).getByRole("button", { name: `Reveal definition for ${term}` }));
      const gotIt = within(panel).getByRole("button", { name: `Got it for ${term}` });
      expect(gotIt.getAttribute("aria-pressed")).toBe("false");

      gotIt.focus();
      fireEvent.click(gotIt);

      await waitFor(() => expect(within(panel).getByText(line).getAttribute("role")).toBe("status"));
      expect(saveGlossaryProgressMock).toHaveBeenCalledWith(expect.any(String), {
        rating: "got-it",
        saved: false,
        rated: true,
      });
      expect(gotIt.getAttribute("aria-pressed")).toBe("true");
      await waitFor(() =>
        expect(document.activeElement).toBe(
          within(panel).getByRole("button", { name: "Next term" }),
        ),
      );

      fireEvent.click(within(panel).getByRole("button", { name: "Next term" }));
      expect(within(panel).queryByText(line)).toBeNull();
    },
  );

  it("suggests a practice rating from recall ticks without saving it", async () => {
    mockSaveSuccess();
    render(
      <GlossaryBrowser
        initialEntries={[source]}
        loadFailed={false}
        initialQuery=""
        initialProgress={{}}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: "Practice terms" }));
    const panel = screen.getByRole("region", { name: "Glossary practice" });
    fireEvent.click(within(panel).getByRole("button", { name: "Reveal definition for Alpha Source" }));
    const recall = within(panel).getByRole("group", { name: "Tick what you recalled" });
    const boxes = within(recall).getAllByRole("checkbox");
    expect(boxes).toHaveLength(2);

    fireEvent.click(boxes[0]);
    const needs = within(panel).getByRole("button", { name: "Needs practice for Alpha Source" });
    expect(needs.getAttribute("aria-describedby")).toBe("glossary-practice-suggested-source-entry");
    expect(document.getElementById("glossary-practice-suggested-source-entry")?.textContent).toBe(
      "Suggested from your ticks: Needs practice.",
    );
    fireEvent.click(boxes[1]);
    expect(
      within(panel).getByRole("button", { name: "Got it for Alpha Source" }).getAttribute("aria-describedby"),
    ).toBe("glossary-practice-suggested-source-entry");
    expect(saveGlossaryProgressMock).not.toHaveBeenCalled();

    fireEvent.click(within(panel).getByRole("button", { name: "Got it for Alpha Source" }));
    await waitFor(() => expect(saveGlossaryProgressMock).toHaveBeenCalledTimes(1));
  });

  it("toggles practice bookmarks preserving rating and scopes practice errors", async () => {
    mockSaveSuccess();
    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery=""
        initialProgress={{
          "source-entry": progressEntry("source-entry", {
            rating: "needs-practice",
            saved: false,
          }),
        }}
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Practice terms" }));
    const panel = screen.getByRole("region", { name: "Glossary practice" });
    expect(within(panel).getByRole("heading", { level: 3, name: "Alpha Source" })).toBeTruthy();

    const saveTerm = within(panel).getByRole("button", {
      name: "Save term in practice for Alpha Source",
    }) as HTMLButtonElement;
    saveTerm.focus();
    fireEvent.click(saveTerm);
    expect(saveTerm.getAttribute("aria-disabled")).toBe("true");
    expect(saveTerm.disabled).toBe(false);
    expect(document.activeElement).toBe(saveTerm);
    fireEvent.click(saveTerm);
    expect(saveGlossaryProgressMock).toHaveBeenCalledTimes(1);
    await waitFor(() =>
      expect(saveGlossaryProgressMock).toHaveBeenCalledWith("source-entry", {
        rating: "needs-practice",
        saved: true,
      }),
    );
    expect(
      await within(panel).findByRole("button", { name: "Saved in practice for Alpha Source" }),
    ).toBeTruthy();
    expect(screen.queryByLabelText("Search glossary")).toBeNull();

    saveGlossaryProgressMock.mockRejectedValueOnce(new Error("save failed"));
    fireEvent.click(
      within(panel).getByRole("button", { name: "Saved in practice for Alpha Source" }),
    );
    await waitFor(() =>
      expect(within(panel).getByRole("alert").textContent).toBe(
        "Couldn't update saved terms. Try again.",
      ),
    );

    fireEvent.click(
      within(panel).getByRole("button", { name: "Reveal definition for Alpha Source" }),
    );
    saveGlossaryProgressMock.mockRejectedValueOnce(new Error("rate failed"));
    fireEvent.click(within(panel).getByRole("button", { name: "Got it for Alpha Source" }));
    await waitFor(() =>
      expect(within(panel).getByRole("alert").textContent).toBe(
        "Couldn't save your rating. Try again.",
      ),
    );
    // Nothing was rated in this attempt, and focus goes back to the button to retry with.
    const retry = within(panel).getByRole("button", { name: "Got it for Alpha Source" });
    expect(retry.getAttribute("aria-pressed")).toBe("false");
    await waitFor(() => expect(document.activeElement).toBe(retry));

    fireEvent.click(within(panel).getByRole("button", { name: "Exit practice" }));
    expect(within(article("source-entry")).getByText("Progress: Needs practice · Saved")).toBeTruthy();
  });

  it("shows empty practice copy and builds sessions from current filters", () => {
    render(
      <GlossaryBrowser initialEntries={entries} loadFailed={false} initialQuery="" initialProgress={{}} />,
    );

    fireEvent.change(screen.getByLabelText("Search glossary"), { target: { value: "no-match" } });
    fireEvent.click(screen.getByRole("button", { name: "Practice terms" }));
    let panel = screen.getByRole("region", { name: "Glossary practice" });
    expect(within(panel).getByText("No terms match these practice filters.")).toBeTruthy();
    fireEvent.click(within(panel).getByRole("button", { name: "Exit practice" }));

    fireEvent.change(screen.getByLabelText("Search glossary"), { target: { value: "Beta" } });
    fireEvent.click(screen.getByRole("button", { name: "Practice terms" }));
    panel = screen.getByRole("region", { name: "Glossary practice" });
    expect(within(panel).getByText("Term 1 of 1")).toBeTruthy();
    expect(within(panel).getByRole("heading", { level: 3, name: "Beta Target" })).toBeTruthy();
    fireEvent.click(within(panel).getByRole("button", { name: "Exit practice" }));

    fireEvent.change(screen.getByLabelText("Search glossary"), { target: { value: "" } });
    fireEvent.change(screen.getByLabelText("Career Profile"), {
      target: { value: "ai-engineer" },
    });
    fireEvent.click(screen.getByRole("button", { name: "Practice terms" }));
    panel = screen.getByRole("region", { name: "Glossary practice" });
    expect(within(panel).getByText("Term 1 of 1")).toBeTruthy();
    expect(within(panel).getByRole("heading", { level: 3, name: "Beta Target" })).toBeTruthy();
    fireEvent.click(within(panel).getByRole("button", { name: "Exit practice" }));

    fireEvent.click(screen.getByRole("button", { name: "Clear filters" }));
    fireEvent.click(screen.getByRole("button", { name: "Saved only" }));
    fireEvent.click(screen.getByRole("button", { name: "Practice terms" }));
    panel = screen.getByRole("region", { name: "Glossary practice" });
    expect(within(panel).getByText("No terms match these practice filters.")).toBeTruthy();
  });

  it("opens a deep-linked term first, even outside current visible filters, and ignores unknown terms", () => {
    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery="Beta"
        initialProgress={{}}
        initialPracticeTermId="source-entry"
      />,
    );
    const panel = screen.getByRole("region", { name: "Glossary practice" });
    expect(within(panel).getByRole("heading", { level: 3, name: "Alpha Source" })).toBeTruthy();
    expect(within(panel).getByText("Term 1 of 2")).toBeTruthy();
    // The deep link lands on the term heading, one Tab from Reveal definition.
    expect(document.activeElement).toBe(
      within(panel).getByRole("heading", { level: 3, name: "Alpha Source" }),
    );
    cleanup();

    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery=""
        initialProgress={{}}
        initialPracticeTermId="missing-entry"
      />,
    );
    expect(screen.queryByRole("region", { name: "Glossary practice" })).toBeNull();
  });

  it("starts a deep-linked practice term after progress retry succeeds", async () => {
    let resolveProgress: (value: GlossaryProgress) => void = () => undefined;
    loadGlossaryProgressMock.mockImplementationOnce(
      () =>
        new Promise((resolve) => {
          resolveProgress = resolve;
        }),
    );
    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery=""
        initialProgress={null}
        initialPracticeTermId="target-entry"
      />,
    );
    expect(screen.queryByRole("region", { name: "Glossary practice" })).toBeNull();

    fireEvent.click(screen.getByRole("button", { name: "Retry glossary progress" }));
    await act(async () => {
      resolveProgress({ "source-entry": progressEntry("source-entry") });
      await Promise.resolve();
    });

    const panel = screen.getByRole("region", { name: "Glossary practice" });
    expect(within(panel).getByRole("heading", { level: 3, name: "Beta Target" })).toBeTruthy();
    expect(within(panel).getByText("Term 1 of 2")).toBeTruthy();
    await waitFor(() =>
      expect(document.activeElement).toBe(
        within(panel).getByRole("heading", { level: 3, name: "Beta Target" }),
      ),
    );
  });

  it("skips a term before reveal without rating it, and finishes on the last term", async () => {
    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery=""
        initialProgress={{}}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: "Practice terms" }));
    const panel = screen.getByRole("region", { name: "Glossary practice" });
    fireEvent.click(within(panel).getByRole("button", { name: "Skip term" }));
    expect(within(panel).getByText("Term 2 of 2")).toBeTruthy();
    expect(document.activeElement).toBe(within(panel).getByRole("heading", { level: 3 }));
    expect(within(panel).queryByRole("button", { name: "Finish practice" })).toBeNull();
    fireEvent.click(within(panel).getByRole("button", { name: "Skip and finish" }));
    expect(screen.queryByRole("region", { name: "Glossary practice" })).toBeNull();
    expect(saveGlossaryProgressMock).not.toHaveBeenCalled();
    await waitFor(() =>
      expect(document.activeElement).toBe(screen.getByRole("heading", { name: "Practice done" })),
    );
  });
});

describe("GlossaryBrowser end card", () => {
  function startPractice() {
    mockSaveSuccess();
    // An old rating must not count for this session.
    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery=""
        initialProgress={{
          "target-entry": {
            rating: "needs-practice",
            saved: false,
            ratedAt: "2026-12-01T00:00:00Z",
          } as GlossaryProgress[string],
        }}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: "Practice terms" }));
  }
  const currentTerm = () =>
    within(screen.getByRole("region", { name: "Glossary practice" })).getByRole("heading", { level: 3 })
      .textContent;
  async function rate(label: "Got it" | "Needs practice") {
    fireEvent.click(screen.getByRole("button", { name: /^Reveal definition/ }));
    fireEvent.click(screen.getByRole("button", { name: `${label} for ${currentTerm()}` }));
    await screen.findByText(/^Saved\./);
  }
  const next = () => fireEvent.click(screen.getByRole("button", { name: /^(Next term|Finish practice)$/ }));

  it("R20-R22 counts the session, lists Needs practice terms and practices only these again", async () => {
    startPractice();
    fireEvent.click(screen.getByRole("button", { name: "Skip term" }));
    const weak = currentTerm()!;
    await rate("Needs practice");
    next();

    const card = screen.getByRole("region", { name: "Practice done" });
    await waitFor(() =>
      expect(document.activeElement).toBe(within(card).getByRole("heading", { name: "Practice done" })),
    );
    expect(card.textContent).toContain("Got it: 0");
    expect(card.textContent).toContain("Needs practice: 1");
    expect(card.textContent).toContain("Not rated: 1");
    expect(screen.queryByRole("button", { name: "Practice terms" })).toBeNull();
    expect(screen.queryByLabelText("Search glossary")).toBeNull();
    expect(screen.queryByRole("article")).toBeNull();
    expect(within(card).getAllByRole("link").map((link) => link.textContent)).toEqual([weak]);

    const again = within(card).getByRole("button", { name: "Practice these again" });
    expect(again.className.split(/\s+/)).toContain("bg-primary");
    fireEvent.click(again);
    expect(screen.getByText("Term 1 of 1")).toBeTruthy();
    expect(currentTerm()).toBe(weak);
  });

  it("R21 opens a Needs practice term as its glossary entry", async () => {
    window.history.replaceState(null, "", "/glossary");
    startPractice();
    fireEvent.click(screen.getByRole("button", { name: "Skip term" }));
    const weak = entries.find((item) => item.term === currentTerm())!;
    await rate("Needs practice");
    next();
    fireEvent.click(screen.getByRole("link", { name: weak.term }));

    expect(screen.queryByRole("region", { name: "Practice done" })).toBeNull();
    expect(window.location.hash).toBe(`#${weak.id}`);
    await waitFor(() => expect(document.activeElement?.id).toBe(weak.id));
  });

  it("R22 offers Interview Drills when no term needs practice", async () => {
    startPractice();
    await rate("Got it");
    next();
    fireEvent.click(screen.getByRole("button", { name: "Skip and finish" }));

    const drills = screen.getByRole("link", { name: "Open Interview Drills" });
    expect(drills.getAttribute("href")).toBe("/drills");
    expect(drills.className.split(/\s+/)).toContain("bg-primary");
    expect(screen.queryByRole("button", { name: "Practice these again" })).toBeNull();

    act(() => notifySearchNavigation("/glossary#target-entry"));
    expect(screen.queryByRole("region", { name: "Practice done" })).toBeNull();
    await waitFor(() => expect(document.activeElement?.id).toBe("target-entry"));
  });
});

describe("GlossaryBrowser practice isolation and pending state", () => {
  it("keeps filters and entries hidden while a practice rating saves and clears pending state", async () => {
    mockSaveSuccess();
    let resolvePractice: (value: GlossaryProgress[string]) => void = () => undefined;
    saveGlossaryProgressMock.mockImplementationOnce(
      () =>
        new Promise((resolve) => {
          resolvePractice = resolve;
        }),
    );
    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery=""
        initialProgress={{
          "source-entry": progressEntry("source-entry", {
            rating: "needs-practice",
            saved: false,
          }),
        }}
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Practice terms" }));
    const panel = screen.getByRole("region", { name: "Glossary practice" });
    expect(within(panel).getByRole("heading", { level: 3, name: "Alpha Source" })).toBeTruthy();
    fireEvent.click(
      within(panel).getByRole("button", { name: "Reveal definition for Alpha Source" }),
    );
    fireEvent.click(within(panel).getByRole("button", { name: "Got it for Alpha Source" }));

    expect(saveGlossaryProgressMock).toHaveBeenCalledTimes(1);
    expect(screen.queryByLabelText("Search glossary")).toBeNull();
    expect(screen.queryByLabelText("Career Profile")).toBeNull();
    expect(screen.queryByLabelText("Competency")).toBeNull();
    expect(screen.queryByRole("button", { name: "Saved only" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Practice terms" })).toBeNull();
    expect(document.getElementById("source-entry")).toBeNull();
    expect(document.getElementById("target-entry")).toBeNull();
    const gotIt = within(panel).getByRole("button", {
      name: "Got it for Alpha Source",
    }) as HTMLButtonElement;
    const practiceSave = within(panel).getByRole("button", {
      name: "Save term in practice for Alpha Source",
    }) as HTMLButtonElement;
    expect(gotIt.disabled).toBe(true);
    expect(practiceSave.getAttribute("aria-disabled")).toBe("true");
    expect(
      (within(panel).getByRole("button", { name: "Exit practice" }) as HTMLButtonElement).disabled,
    ).toBe(true);
    expect(
      (within(panel).getByRole("button", { name: "Next term" }) as HTMLButtonElement).disabled,
    ).toBe(true);
    fireEvent.click(gotIt);
    expect(saveGlossaryProgressMock).toHaveBeenCalledTimes(1);

    await act(async () => {
      resolvePractice({
        rating: "got-it",
        ratedAt: "2026-12-20T10:00:00Z",
        saved: false,
        updatedAt: "2026-12-20T10:00:00Z",
      });
      await Promise.resolve();
    });

    expect(gotIt.disabled).toBe(false);
    expect(gotIt.getAttribute("aria-pressed")).toBe("true");
    expect(
      (within(panel).getByRole("button", { name: "Exit practice" }) as HTMLButtonElement).disabled,
    ).toBe(false);

    fireEvent.click(within(panel).getByRole("button", { name: "Exit practice" }));
    expect(screen.getByLabelText("Search glossary")).toBeTruthy();
    expect(screen.getByLabelText("Career Profile")).toBeTruthy();
    expect(screen.getByLabelText("Competency")).toBeTruthy();
    expect(within(article("source-entry")).getByText("Progress: Got it")).toBeTruthy();
    expect(article("target-entry")).toBeTruthy();
  });

  it("keeps practice bookmarks pending and shows saved state after exiting practice", async () => {
    mockSaveSuccess();
    let resolveBookmark: (value: GlossaryProgress[string]) => void = () => undefined;
    saveGlossaryProgressMock.mockImplementationOnce(
      () =>
        new Promise((resolve) => {
          resolveBookmark = resolve;
        }),
    );
    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery=""
        initialProgress={{
          "source-entry": progressEntry("source-entry", {
            rating: "needs-practice",
            saved: false,
          }),
        }}
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Practice terms" }));
    const panel = screen.getByRole("region", { name: "Glossary practice" });
    const saveButton = within(panel).getByRole("button", {
      name: "Save term in practice for Alpha Source",
    }) as HTMLButtonElement;
    fireEvent.click(saveButton);
    expect(saveGlossaryProgressMock).toHaveBeenCalledTimes(1);
    expect(saveButton.getAttribute("aria-disabled")).toBe("true");
    expect(document.getElementById("target-entry")).toBeNull();
    fireEvent.click(saveButton);
    expect(saveGlossaryProgressMock).toHaveBeenCalledTimes(1);

    await act(async () => {
      resolveBookmark({
        rating: "needs-practice",
        ratedAt: "2026-12-20T08:00:00Z",
        saved: true,
        updatedAt: "2026-12-20T10:00:00Z",
      });
      await Promise.resolve();
    });

    expect(
      within(panel).getByRole("button", { name: "Saved in practice for Alpha Source" }),
    ).toBeTruthy();
    expect(saveButton.disabled).toBe(false);
    fireEvent.click(within(panel).getByRole("button", { name: "Exit practice" }));
    expect(within(article("source-entry")).getByText("Progress: Needs practice · Saved")).toBeTruthy();
    const enabledTargetSave = within(article("target-entry")).getByRole("button", {
      name: "Save term Beta Target",
    }) as HTMLButtonElement;
    expect(enabledTargetSave.disabled).toBe(false);
    fireEvent.click(enabledTargetSave);
    await waitFor(() =>
      expect(saveGlossaryProgressMock).toHaveBeenCalledWith("target-entry", {
        rating: null,
        saved: true,
      }),
    );
  });

  it("disables opening practice while an article bookmark saves and opens it after the save finishes", async () => {
    mockSaveSuccess();
    let resolveArticle: (value: GlossaryProgress[string]) => void = () => undefined;
    saveGlossaryProgressMock.mockImplementationOnce(
      () =>
        new Promise((resolve) => {
          resolveArticle = resolve;
        }),
    );
    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery=""
        initialProgress={{
          "source-entry": progressEntry("source-entry", {
            rating: "needs-practice",
            saved: false,
          }),
        }}
      />,
    );

    fireEvent.click(
      within(article("target-entry")).getByRole("button", { name: "Save term Beta Target" }),
    );
    expect(saveGlossaryProgressMock).toHaveBeenCalledTimes(1);
    const practiceTrigger = screen.getByRole("button", {
      name: "Practice terms",
    }) as HTMLButtonElement;
    expect(practiceTrigger.disabled).toBe(true);
    fireEvent.click(practiceTrigger);
    expect(screen.queryByRole("region", { name: "Glossary practice" })).toBeNull();
    expect(screen.getByLabelText("Search glossary")).toBeTruthy();

    await act(async () => {
      resolveArticle({
        rating: null,
        ratedAt: null,
        saved: true,
        updatedAt: "2026-12-20T10:00:00Z",
      });
      await Promise.resolve();
    });

    expect(
      await within(article("target-entry")).findByText("Progress: Not practiced · Saved"),
    ).toBeTruthy();
    expect(practiceTrigger.disabled).toBe(false);
    fireEvent.click(practiceTrigger);
    const panel = screen.getByRole("region", { name: "Glossary practice" });
    expect(within(panel).getByRole("heading", { level: 3, name: "Alpha Source" })).toBeTruthy();
    expect(screen.queryByLabelText("Search glossary")).toBeNull();
    expect(article("target-entry")).toBeNull();
  });

  it("hides browse controls while practice is open and clears stale errors on retry", async () => {
    mockSaveSuccess();
    let rejectPractice: (error: Error) => void = () => undefined;
    saveGlossaryProgressMock.mockImplementationOnce(
      () =>
        new Promise((_, reject) => {
          rejectPractice = reject;
        }),
    );
    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery=""
        initialProgress={{
          "source-entry": progressEntry("source-entry", {
            rating: "needs-practice",
            saved: false,
          }),
        }}
      />,
    );

    fireEvent.click(screen.getByRole("button", { name: "Practice terms" }));
    const panel = screen.getByRole("region", { name: "Glossary practice" });
    fireEvent.click(
      within(panel).getByRole("button", { name: "Reveal definition for Alpha Source" }),
    );
    fireEvent.click(within(panel).getByRole("button", { name: "Got it for Alpha Source" }));
    expect(saveGlossaryProgressMock).toHaveBeenCalledTimes(1);
    expect(screen.queryByRole("button", { name: "Practice terms" })).toBeNull();
    expect(screen.queryByLabelText("Search glossary")).toBeNull();
    expect(
      (within(panel).getByRole("button", { name: "Exit practice" }) as HTMLButtonElement).disabled,
    ).toBe(true);

    await act(async () => {
      rejectPractice(new Error("rate failed"));
      await Promise.resolve();
    });
    expect(within(panel).getByRole("alert").textContent).toBe(
      "Couldn't save your rating. Try again.",
    );
    const gotIt = within(panel).getByRole("button", {
      name: "Got it for Alpha Source",
    }) as HTMLButtonElement;
    expect(gotIt.disabled).toBe(false);
    fireEvent.click(gotIt);
    expect(screen.queryByText("Couldn't save your rating. Try again.")).toBeNull();
    await waitFor(() => expect(gotIt.getAttribute("aria-pressed")).toBe("true"));

    fireEvent.click(within(panel).getByRole("button", { name: "Exit practice" }));
    expect(screen.getByLabelText("Search glossary")).toBeTruthy();
    expect(within(article("source-entry")).getByText("Progress: Got it")).toBeTruthy();
  });
});

describe("GlossaryBrowser Next time note", () => {
  it("guides after Needs practice, announces it and clears on the next term", async () => {
    mockSaveSuccess();
    render(
      <GlossaryBrowser
        initialEntries={entries}
        loadFailed={false}
        initialQuery=""
        initialProgress={{}}
      />,
    );
    fireEvent.click(screen.getByRole("button", { name: "Practice terms" }));
    const panel = screen.getByRole("region", { name: "Glossary practice" });
    const term = () => within(panel).getByRole("heading", { level: 3 }).textContent;
    fireEvent.click(within(panel).getByRole("button", { name: `Reveal definition for ${term()}` }));
    for (const box of within(panel).getAllByRole("checkbox")) fireEvent.click(box);
    fireEvent.click(within(panel).getByRole("button", { name: `Needs practice for ${term()}` }));

    const text = "You ticked every point. Next time, say them all before you reveal the answer.";
    // The visible note, plus the copy the saved line's live region announces.
    await waitFor(() => expect(within(panel).getByText(text, { selector: "p" })).toBeTruthy());
    expect(
      within(panel)
        .getAllByRole("status")
        .some((region) => region.textContent === `Saved. ${text}`),
    ).toBe(true);

    // The note sits above the next button, as on the other practice screens.
    expect(
      within(panel)
        .getByText(text, { selector: "p" })
        .compareDocumentPosition(within(panel).getByRole("button", { name: "Next term" })) &
        Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
    fireEvent.click(within(panel).getByRole("button", { name: "Next term" }));
    expect(within(panel).queryByText(/Next time/)).toBeNull();
    fireEvent.click(within(panel).getByRole("button", { name: `Reveal definition for ${term()}` }));
    expect(within(panel).queryByText(/Next time/)).toBeNull();
    fireEvent.click(within(panel).getByRole("button", { name: `Got it for ${term()}` }));
    await waitFor(() => expect(within(panel).getByText("Saved.")).toBeTruthy());
    expect(within(panel).queryByText(/Next time/)).toBeNull();
  });
});
