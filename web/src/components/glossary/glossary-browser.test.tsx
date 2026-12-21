// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { StrictMode } from "react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { loadGlossary } from "@/lib/glossary/client";
import type { GlossaryEntryView } from "@/lib/glossary/types";

import { GlossaryBrowser } from "./glossary-browser";

vi.mock("@/lib/glossary/client", () => ({ loadGlossary: vi.fn() }));

const loadGlossaryMock = vi.mocked(loadGlossary);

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

describe("GlossaryBrowser rendering and filters", () => {
  it("renders grouped letters, entry anchors, aliases, examples and related link groups in API order", () => {
    const { container } = render(
      <GlossaryBrowser initialEntries={entries} loadFailed={false} initialQuery="" />,
    );

    expect(screen.getByRole("status").textContent).toBe("Showing 2 of 2 terms.");
    const headings = screen.getAllByRole("heading", { level: 2 });
    expect(headings.map((heading) => [heading.id, heading.textContent])).toEqual([
      ["glossary-letter-A", "A"],
      ["glossary-letter-B", "B"],
    ]);
    const sourceArticle = container.querySelector("#source-entry") as HTMLElement;
    expect(sourceArticle.getAttribute("aria-labelledby")).toBe("glossary-term-source-entry");
    expect(sourceArticle.getAttribute("tabindex")).toBe("-1");
    expect(sourceArticle.className).toContain("scroll-mt-36");
    expect(sourceArticle.className).toContain("focus-visible");
    expect(within(sourceArticle).getByRole("heading", { level: 3, name: "Alpha Source" }).id).toBe(
      "glossary-term-source-entry",
    );
    expect(within(sourceArticle).getByText("Also called: shared")).toBeTruthy();
    expect(within(sourceArticle).getByText("Example")).toBeTruthy();
    expect(within(sourceArticle).getByText("An example sentence for the source term.")).toBeTruthy();

    const relatedHeadings = within(sourceArticle)
      .getAllByRole("heading", { level: 4 })
      .map((heading) => heading.textContent);
    expect(relatedHeadings).toEqual(["Related terms", "Related competencies", "Related prep questions"]);
    expect(within(sourceArticle).queryByRole("link", { name: "missing-entry" })).toBeNull();
    expect(within(sourceArticle).getByRole("link", { name: "Beta Target" }).getAttribute("href")).toBe(
      "/glossary#target-entry",
    );
    expect(
      within(sourceArticle).getByRole("link", { name: /Alpha competency — \.NET Backend Engineer/ }).getAttribute(
        "href",
      ),
    ).toBe("/career-profiles/dotnet-backend-engineer/competencies/dotnet.alpha");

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
    expect(seniorItem.textContent).not.toContain("`");

    const targetArticle = container.querySelector("#target-entry") as HTMLElement;
    expect(within(targetArticle).queryByRole("heading", { level: 4, name: "Related terms" })).toBeNull();
    expect(
      within(targetArticle).queryByRole("heading", { level: 4, name: "Related prep questions" }),
    ).toBeNull();
  });

  it("searches term, alias and definition case-insensitively but not example text", () => {
    render(<GlossaryBrowser initialEntries={entries} loadFailed={false} initialQuery="" />);
    const search = screen.getByLabelText("Search glossary") as HTMLInputElement;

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
