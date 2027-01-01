// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch, getBootstrap, type Bootstrap } from "@/lib/api/client";
import { NotReadyError } from "@/lib/api/errors";
import { SEARCH_NAVIGATE_EVENT } from "@/lib/search/navigation";
import type { SearchGroup, SearchItem, SearchItemType, SearchView } from "@/lib/search/types";

import { GlobalSearch } from "./global-search";

const { pushMock } = vi.hoisted(() => ({ pushMock: vi.fn() }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push: pushMock }),
}));

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), getBootstrap: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);

const profiles = [
  { key: "ai-engineer", displayName: "AI Engineer" },
  { key: "dotnet-backend-engineer", displayName: ".NET Backend Engineer" },
];

function makeItem(partial: Partial<SearchItem> & { id: string; type: SearchItemType }): SearchItem {
  return {
    id: partial.id,
    type: partial.type,
    title: partial.title ?? partial.id,
    snippet: partial.snippet ?? "",
    profileKey: partial.profileKey ?? null,
    profileDisplayName: partial.profileDisplayName ?? null,
    competencyKey: partial.competencyKey ?? null,
    competencyDisplayName: partial.competencyDisplayName ?? null,
    level: partial.level ?? null,
    difficulty: partial.difficulty ?? null,
    language: partial.language ?? null,
    deepLink: partial.deepLink ?? `/item/${partial.id}`,
  };
}

function makeView(
  items: SearchItem[],
  options: { groups?: SearchGroup[]; totalCount?: number } = {},
): SearchView {
  const computed = new Map<SearchItemType, number>();
  for (const item of items) computed.set(item.type, (computed.get(item.type) ?? 0) + 1);
  return {
    items,
    totalCount: options.totalCount ?? items.length,
    limit: 20,
    offset: 0,
    hasMore: false,
    groups:
      options.groups ??
      [...computed.entries()].map(([type, count]) => ({ type, count })),
  };
}

async function flushPromises() {
  await act(async () => {
    await Promise.resolve();
    await Promise.resolve();
  });
}

async function advance(ms: number) {
  await act(async () => {
    vi.advanceTimersByTime(ms);
  });
  await flushPromises();
}

function resultOptions() {
  return within(screen.getByRole("listbox", { name: "Search results" })).getAllByRole("option");
}

function renderSearch() {
  return render(<GlobalSearch profiles={profiles} />);
}

function openWithTrigger() {
  fireEvent.click(screen.getByRole("button", { name: "Search" }));
  act(() => {
    vi.advanceTimersByTime(16);
  });
  return screen.getByRole("combobox", { name: "Search content" }) as HTMLInputElement;
}

function typeQuery(value: string) {
  const input = screen.getByRole("combobox", { name: "Search content" });
  fireEvent.change(input, { target: { value } });
  return input as HTMLInputElement;
}

async function searchAndResolve(payload: SearchView) {
  apiFetchMock.mockResolvedValueOnce(payload);
  typeQuery("async");
  await advance(250);
  await flushPromises();
}

function shortcut(key = "k", init: KeyboardEventInit = {}) {
  const event = new KeyboardEvent("keydown", {
    key,
    ctrlKey: true,
    cancelable: true,
    bubbles: true,
    ...init,
  });
  act(() => {
    window.dispatchEvent(event);
  });
  return event;
}

beforeEach(() => {
  vi.useFakeTimers();
  pushMock.mockReset();
  apiFetchMock.mockReset();
  vi.mocked(getBootstrap).mockResolvedValue({
    selectedCareerProfileKeys: ["dotnet-backend-engineer"],
  } as Bootstrap);
});

afterEach(() => {
  cleanup();
  vi.useRealTimers();
  vi.restoreAllMocks();
});

describe("GlobalSearch", () => {
  const mine = { profileKey: "dotnet-backend-engineer" };
  const other = { profileKey: "ai-engineer" };

  it("says_so_under_each_group_that_shows_only_other_profiles", async () => {
    renderSearch();
    openWithTrigger();
    await searchAndResolve(
      makeView([
        makeItem({ id: "q1", type: "prep_question", ...mine }),
        makeItem({ id: "d1", type: "drill", ...other }),
        makeItem({ id: "s1", type: "study_lesson" }),
      ]),
    );

    const note = "Nothing for your Career Profile here; showing other profiles.";
    expect(screen.getAllByText(note)).toHaveLength(1);
    const drills = screen.getByRole("group", { name: "Interview Drills (1)" });
    expect(within(drills).getByText(note).id).toBe(drills.getAttribute("aria-describedby"));
    expect(screen.queryByText("Nothing for your Career Profile; showing other profiles.")).toBeNull();
  });

  it("says_it_once_when_every_group_shows_only_other_profiles", async () => {
    renderSearch();
    openWithTrigger();
    await searchAndResolve(
      makeView([
        makeItem({ id: "q1", type: "prep_question", ...other }),
        makeItem({ id: "d1", type: "drill", ...other }),
      ]),
    );

    expect(screen.getAllByText(/Nothing for your Career Profile/)).toHaveLength(1);
    expect(screen.getByText("Nothing for your Career Profile; showing other profiles.")).toBeTruthy();

    // A profile the learner picks in the filter is what they asked for.
    apiFetchMock.mockResolvedValueOnce(
      makeView([makeItem({ id: "d1", type: "drill", ...other })]),
    );
    fireEvent.change(screen.getByLabelText("Career Profile"), { target: { value: "ai-engineer" } });
    await flushPromises();
    expect(resultOptions()).toHaveLength(1);
    expect(screen.queryByText(/Nothing for your Career Profile/)).toBeNull();
  });

  it("announces_the_result_count_and_profile_notice_once_in_the_status_region", async () => {
    renderSearch();
    openWithTrigger();
    const region = screen.getByRole("status");

    await searchAndResolve(makeView([makeItem({ id: "d1", type: "drill", ...other })]));
    expect(screen.getByRole("status")).toBe(region);
    expect(region.textContent).toBe(
      "1 result.Nothing for your Career Profile; showing other profiles.",
    );
    expect(screen.getAllByText(/Nothing for your Career Profile/)).toHaveLength(1);

    // A single group of other profiles is noted in the listbox, so the region names it too.
    apiFetchMock.mockResolvedValueOnce(
      makeView([
        makeItem({ id: "q1", type: "prep_question", ...mine }),
        makeItem({ id: "d1", type: "drill", ...other }),
      ]),
    );
    typeQuery("queue");
    await advance(250);
    await flushPromises();
    expect(region.textContent).toBe(
      "2 results.Nothing for your Career Profile in Interview Drills; showing other profiles.",
    );

    apiFetchMock.mockResolvedValueOnce(makeView([]));
    typeQuery("nothing");
    await advance(250);
    await flushPromises();
    expect(region.textContent).toBe("No matching content. Try a different search or filter.");
  });

  it("renders_the_header_trigger_and_opens_the_palette_with_the_input_focused", () => {
    renderSearch();

    const trigger = screen.getByRole("button", { name: "Search" });
    expect(trigger.getAttribute("title")).toBe("Search (Ctrl/Cmd+K)");
    expect(trigger.getAttribute("aria-haspopup")).toBe("dialog");
    expect(trigger.getAttribute("aria-keyshortcuts")).toBe("Control+K Meta+K");
    expect(trigger.className).toContain("size-11");
    expect(trigger.querySelector("svg")?.getAttribute("aria-hidden")).toBe("true");

    const input = openWithTrigger();

    expect(screen.getByRole("dialog", { name: "Search" })).toBeTruthy();
    expect(
      screen.getByText(
        "Search Prep Bank questions, drills, coding challenges, competencies, glossary terms, study content and reports.",
      ),
    ).toBeTruthy();
    expect(document.activeElement).toBe(input);
    expect(input.getAttribute("type")).toBe("search");
    expect(input.getAttribute("role")).toBe("combobox");
    expect(input.getAttribute("aria-autocomplete")).toBe("list");
    expect(input.getAttribute("aria-expanded")).toBe("false");
    expect(input.getAttribute("aria-controls")).toBeNull();
    expect(input.getAttribute("aria-activedescendant")).toBeNull();
    expect(input.getAttribute("maxlength")).toBe("100");
    expect(input.getAttribute("autocomplete")).toBe("off");
    expect(input.getAttribute("placeholder")).toBe(
      "Search Prep Bank, drills, coding, glossary, study and reports",
    );
    expect(
      screen.getByText(
        "Search Prep Bank questions, drills, coding challenges, glossary terms, study content and reports.",
        { selector: "p" },
      ),
    ).toBeTruthy();
    expect(apiFetchMock).not.toHaveBeenCalled();
  });

  it("opens_with_control_or_meta_k_and_ignores_the_shortcut_when_another_modal_is_open", () => {
    render(
      <>
        <GlobalSearch profiles={profiles} />
        <div role="dialog" aria-modal="true" aria-label="Other modal" />
      </>,
    );
    const trigger = screen.getByRole("button", { name: "Search" });
    trigger.focus();

    const blocked = shortcut();
    expect(blocked.defaultPrevented).toBe(false);
    expect(screen.queryByRole("combobox")).toBeNull();
    expect(document.activeElement).toBe(trigger);

    cleanup();
    renderSearch();
    const opened = shortcut();
    expect(opened.defaultPrevented).toBe(true);
    act(() => {
      vi.advanceTimersByTime(16);
    });
    const input = screen.getByRole("combobox", { name: "Search content" });
    expect(document.activeElement).toBe(input);

    fireEvent.click(screen.getByRole("button", { name: "Close" }));
    expect(screen.queryByRole("dialog")).toBeNull();

    const meta = shortcut("k", { ctrlKey: false, metaKey: true });
    expect(meta.defaultPrevented).toBe(true);
    act(() => {
      vi.advanceTimersByTime(16);
    });
    expect(screen.getByRole("dialog", { name: "Search" })).toBeTruthy();
  });

  it("closes_on_close_button_escape_and_overlay_and_restores_trigger_focus", () => {
    renderSearch();
    const trigger = screen.getByRole("button", { name: "Search" });

    openWithTrigger();
    fireEvent.click(screen.getByRole("button", { name: "Close" }));
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(document.activeElement).toBe(trigger);

    const input = openWithTrigger();
    fireEvent.keyDown(input, { key: "Escape" });
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(document.activeElement).toBe(trigger);

    openWithTrigger();
    const overlay = document.querySelector('[data-slot="dialog-overlay"]');
    expect(overlay).toBeTruthy();
    fireEvent.click(overlay!);
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(document.activeElement).toBe(trigger);
  });

  it("resets_query_and_filters_when_reopened", async () => {
    renderSearch();
    openWithTrigger();
    typeQuery("async");
    fireEvent.change(screen.getByLabelText("Content type"), {
      target: { value: "drill" },
    });
    fireEvent.change(screen.getByLabelText("Level"), { target: { value: "senior" } });
    fireEvent.click(screen.getByRole("button", { name: "Close" }));

    const input = openWithTrigger();

    expect(input.value).toBe("");
    expect((screen.getByLabelText("Content type") as HTMLSelectElement).value).toBe("all");
    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe("all");
    expect((screen.getByLabelText("Level") as HTMLSelectElement).value).toBe("all");
    expect(
      screen.getByText(
        "Search Prep Bank questions, drills, coding challenges, glossary terms, study content and reports.",
        { selector: "p" },
      ),
    ).toBeTruthy();
  });

  it("debounces_typing_clears_the_old_listbox_immediately_and_shows_loading", async () => {
    const prep = makeItem({ id: "p1", type: "prep_question", title: "Async question" });
    const drill = makeItem({ id: "d1", type: "drill", title: "Queue drill" });
    renderSearch();
    const input = openWithTrigger();

    apiFetchMock.mockResolvedValueOnce(makeView([prep]));
    typeQuery("async");
    expect(screen.getByRole("status").textContent).toBe("Searching…");
    expect(screen.queryByRole("listbox")).toBeNull();
    expect(input.getAttribute("aria-expanded")).toBe("false");
    expect(apiFetchMock).not.toHaveBeenCalled();
    await advance(249);
    expect(apiFetchMock).not.toHaveBeenCalled();
    await advance(1);
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
    expect(apiFetchMock.mock.calls[0][0]).toBe("/api/v1/search?q=async&limit=20&offset=0");
    expect(apiFetchMock.mock.calls[0][1]?.signal).toBeInstanceOf(AbortSignal);
    await flushPromises();
    expect(screen.getByRole("listbox", { name: "Search results" })).toBeTruthy();
    expect(screen.getByRole("option", { name: /Async question/ })).toBeTruthy();

    apiFetchMock.mockResolvedValueOnce(makeView([drill]));
    typeQuery("queue");
    expect(screen.queryByRole("listbox")).toBeNull();
    expect(screen.getByRole("status").textContent).toBe("Searching…");
    expect(input.getAttribute("aria-activedescendant")).toBeNull();
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
    await advance(250);
    expect(apiFetchMock).toHaveBeenCalledTimes(2);
    expect(apiFetchMock.mock.calls[1][0]).toBe("/api/v1/search?q=queue&limit=20&offset=0");
    await flushPromises();
    expect(screen.getByRole("option", { name: /Queue drill/ })).toBeTruthy();
  });

  it("renders prep question titles and snippets as inline code without raw backticks", async () => {
    const prep = makeItem({
      id: "p-code",
      type: "prep_question",
      title: "How does `List<T>` behave under `IEnumerable`?",
      snippet: "Compare `List<T>` with `IEnumerable`.",
      deepLink: "/drills?question=p-code#prep-bank",
    });
    renderSearch();
    openWithTrigger();
    await searchAndResolve(makeView([prep]));

    const option = screen.getByRole("option", {
      name: /How does List<T> behave under IEnumerable\?/,
    });
    expect(option.textContent).not.toContain("`");
    expect([...option.querySelectorAll("code")].map((node) => node.textContent)).toEqual([
      "List<T>",
      "IEnumerable",
      "List<T>",
      "IEnumerable",
    ]);
  });

  it("clears_to_idle_without_fetching_when_query_is_blank", async () => {
    const prep = makeItem({ id: "p1", type: "prep_question", title: "Async question" });
    renderSearch();
    openWithTrigger();
    await searchAndResolve(makeView([prep]));
    expect(screen.getByRole("listbox")).toBeTruthy();

    typeQuery("   ");

    expect(screen.queryByRole("listbox")).toBeNull();
    expect(screen.getByRole("status").textContent).toBe("");
    expect(screen.queryByRole("alert")).toBeNull();
    expect(
      screen.getByText(
        "Search Prep Bank questions, drills, coding challenges, glossary terms, study content and reports.",
        { selector: "p" },
      ),
    ).toBeTruthy();
    await advance(250);
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
  });

  it("shows_error_and_retry_keeps_query_and_filters_through_failure_and_success", async () => {
    const prep = makeItem({ id: "p1", type: "prep_question", title: "Async question" });
    renderSearch();
    const input = openWithTrigger();
    fireEvent.change(screen.getByLabelText("Level"), { target: { value: "mid" } });
    apiFetchMock.mockRejectedValueOnce(new NotReadyError());
    typeQuery("async");
    await advance(250);
    await flushPromises();

    const alert = screen.getByRole("alert");
    expect(alert.textContent).toContain("Couldn't search right now. Try again.");
    expect(screen.queryByRole("listbox")).toBeNull();
    const retry = screen.getByRole("button", { name: "Retry" });
    expect(retry.className).toContain("min-h-11");
    expect(apiFetchMock).toHaveBeenCalledTimes(1);

    apiFetchMock.mockRejectedValueOnce(new NotReadyError());
    fireEvent.click(retry);
    await flushPromises();
    expect(apiFetchMock).toHaveBeenCalledTimes(2);
    expect(apiFetchMock.mock.calls[1][0]).toBe(
      "/api/v1/search?q=async&level=mid&limit=20&offset=0",
    );
    expect(screen.getByRole("alert").textContent).toContain("Couldn't search right now. Try again.");
    const stillRetry = screen.getByRole("button", { name: "Retry" });
    expect(stillRetry.hasAttribute("disabled")).toBe(false);
    expect(input.value).toBe("async");
    expect((screen.getByLabelText("Level") as HTMLSelectElement).value).toBe("mid");

    apiFetchMock.mockResolvedValueOnce(makeView([prep]));
    fireEvent.click(stillRetry);
    await flushPromises();
    expect(apiFetchMock).toHaveBeenCalledTimes(3);
    expect(screen.queryByRole("alert")).toBeNull();
    expect(screen.getByRole("option", { name: /Async question/ })).toBeTruthy();
  });

  it("refocuses_the_combobox_after_retry_failure_and_success_so_arrow_keys_keep_working", async () => {
    const prep = makeItem({
      id: "p1",
      type: "prep_question",
      title: "Async question",
      deepLink: "/drills?question=p1#prep-bank",
    });
    const drill = makeItem({
      id: "d1",
      type: "drill",
      title: "Async drill",
      deepLink: "/drills?drill=d1",
    });
    renderSearch();
    const input = openWithTrigger();
    apiFetchMock.mockRejectedValueOnce(new NotReadyError());
    typeQuery("async");
    await advance(250);
    await flushPromises();
    expect(screen.getByRole("alert")).toBeTruthy();

    const retry = screen.getByRole("button", { name: "Retry" });
    retry.focus();
    apiFetchMock.mockRejectedValueOnce(new NotReadyError());
    fireEvent.click(retry);
    await flushPromises();
    expect(apiFetchMock).toHaveBeenCalledTimes(2);
    expect(screen.getByRole("alert")).toBeTruthy();
    expect(document.activeElement).toBe(input);
    expect(document.activeElement).not.toBe(screen.getByRole("dialog"));

    const secondRetry = screen.getByRole("button", { name: "Retry" });
    secondRetry.focus();
    apiFetchMock.mockResolvedValueOnce(makeView([prep, drill]));
    fireEvent.click(secondRetry);
    await flushPromises();
    expect(apiFetchMock).toHaveBeenCalledTimes(3);
    expect(screen.queryByRole("alert")).toBeNull();
    expect(document.activeElement).toBe(input);
    expect(input.getAttribute("aria-activedescendant")).toBe("search-option-0");

    fireEvent.keyDown(input, { key: "ArrowDown" });
    expect(input.getAttribute("aria-activedescendant")).toBe("search-option-1");
    fireEvent.keyDown(input, { key: "Enter" });
    expect(pushMock).toHaveBeenCalledWith("/drills?drill=d1");
  });

  it("shows_empty_copy_when_no_items_match", async () => {
    renderSearch();
    openWithTrigger();
    await searchAndResolve(makeView([], { groups: [], totalCount: 0 }));

    expect(
      screen.getByText("No matching content. Try a different search or filter."),
    ).toBeTruthy();
    expect(screen.queryByRole("listbox")).toBeNull();
  });

  it("renders_grouped_options_labels_counts_snippets_badges_and_refine_summary", async () => {
    const prep1 = makeItem({
      id: "p1",
      type: "prep_question",
      title: "Prep one",
      snippet: "Prep one",
      deepLink: "/drills?question=p1#prep-bank",
      profileDisplayName: "AI Engineer",
      competencyDisplayName: "How LLMs work",
      level: "mid",
    });
    const prep2 = makeItem({
      id: "p2",
      type: "prep_question",
      title: "How LLMs work",
      snippet: "Secondary snippet",
      competencyDisplayName: "How LLMs work",
    });
    const drill = makeItem({
      id: "d1",
      type: "drill",
      title: "Drill one",
      snippet: "Drill snippet",
      deepLink: "/drills?drill=d1",
      profileDisplayName: "AI Engineer",
      competencyDisplayName: "How LLMs work",
      level: "senior",
      difficulty: "hard",
      language: "python",
    });
    renderSearch();
    openWithTrigger();
    await searchAndResolve(
      makeView([prep1, prep2, drill], {
        groups: [
          { type: "drill", count: 2 },
          { type: "prep_question", count: 5 },
        ],
        totalCount: 7,
      }),
    );

    expect(
      screen.getByText("Showing 3 of 7 results. Refine your search to see more.").className,
    ).toContain("text-sm");
    const groups = screen.getAllByRole("group");
    expect(groups).toHaveLength(2);
    expect(groups[0].getAttribute("aria-labelledby")).toBe("search-group-prep_question");
    expect(groups[1].getAttribute("aria-labelledby")).toBe("search-group-drill");
    expect(document.getElementById("search-group-prep_question")?.textContent).toBe(
      "Prep Bank questions (5)",
    );
    expect(document.getElementById("search-group-drill")?.textContent).toBe("Interview Drills (2)");

    const options = resultOptions();
    expect(options.map((option) => option.id)).toEqual([
      "search-option-0",
      "search-option-1",
      "search-option-2",
    ]);
    expect(options[0].getAttribute("href")).toBe("/drills?question=p1#prep-bank");
    expect(options[0].getAttribute("tabindex")).toBe("-1");
    expect(options[0].className).toContain("min-h-11");
    expect(options[0].className).toContain("bg-primary-subtle");

    const prepOneText = options[0].textContent ?? "";
    expect(prepOneText.match(/Prep one/g)).toHaveLength(1);
    expect(prepOneText).toContain("AI Engineer");
    expect(prepOneText).toContain("How LLMs work");
    expect(prepOneText).toContain("Mid-level");
    expect(prepOneText.indexOf("AI Engineer")).toBeLessThan(
      prepOneText.indexOf("How LLMs work"),
    );
    expect(prepOneText.indexOf("How LLMs work")).toBeLessThan(prepOneText.indexOf("Mid-level"));

    const prepTwoText = options[1].textContent ?? "";
    expect(prepTwoText).toContain("Secondary snippet");
    expect(screen.getByText("Secondary snippet").className).toContain("text-sm");
    expect(prepTwoText.match(/How LLMs work/g)).toHaveLength(1);

    const drillText = options[2].textContent ?? "";
    expect(drillText).toContain("Drill snippet");
    expect(drillText).toContain("Senior");
    expect(drillText).toContain("Hard");
    expect(drillText).toContain("Python");
    expect(drillText.indexOf("Senior")).toBeLessThan(drillText.indexOf("Hard"));
    expect(drillText.indexOf("Hard")).toBeLessThan(drillText.indexOf("Python"));
  });

  it("orders_groups_by_the_server_ranking", async () => {
    renderSearch();
    openWithTrigger();
    await searchAndResolve(
      makeView([
        makeItem({ id: "d1", type: "drill" }),
        makeItem({ id: "p1", type: "prep_question" }),
      ]),
    );

    expect(screen.getAllByRole("group").map((group) => group.getAttribute("aria-labelledby"))).toEqual(
      ["search-group-drill", "search-group-prep_question"],
    );
  });

  it("supports_arrow_home_end_enter_and_option_link_selection", async () => {
    const p1 = makeItem({
      id: "p1",
      type: "prep_question",
      title: "Prep one",
      deepLink: "/drills?question=p1#prep-bank",
    });
    const d1 = makeItem({
      id: "d1",
      type: "drill",
      title: "Drill one",
      deepLink: "/drills?drill=d1",
    });
    const listener = vi.fn();
    window.addEventListener(SEARCH_NAVIGATE_EVENT, listener);
    renderSearch();
    const input = openWithTrigger();
    await searchAndResolve(makeView([p1, d1]));

    const options = () => resultOptions();
    expect(input.getAttribute("aria-activedescendant")).toBe("search-option-0");
    expect(options()[0].getAttribute("aria-selected")).toBe("true");
    expect(options()[1].getAttribute("aria-selected")).toBe("false");

    fireEvent.keyDown(input, { key: "ArrowDown" });
    expect(input.getAttribute("aria-activedescendant")).toBe("search-option-1");
    expect(options()[1].getAttribute("aria-selected")).toBe("true");

    fireEvent.keyDown(input, { key: "ArrowDown" });
    expect(input.getAttribute("aria-activedescendant")).toBe("search-option-0");

    fireEvent.keyDown(input, { key: "ArrowUp" });
    expect(input.getAttribute("aria-activedescendant")).toBe("search-option-1");

    fireEvent.keyDown(input, { key: "Home" });
    expect(input.getAttribute("aria-activedescendant")).toBe("search-option-0");

    fireEvent.keyDown(input, { key: "End" });
    expect(input.getAttribute("aria-activedescendant")).toBe("search-option-1");

    fireEvent.keyDown(input, { key: "Home" });
    fireEvent.keyDown(input, { key: "Enter" });

    expect(listener).toHaveBeenCalledTimes(1);
    const event = listener.mock.calls[0][0] as CustomEvent<string>;
    expect(event.detail).toBe("/drills?question=p1#prep-bank");
    expect(pushMock).toHaveBeenCalledWith("/drills?question=p1#prep-bank");
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(document.activeElement).not.toBe(screen.getByRole("button", { name: "Search" }));

    listener.mockClear();
    pushMock.mockClear();
    openWithTrigger();
    await searchAndResolve(makeView([p1, d1]));
    fireEvent.click(screen.getByRole("option", { name: /Drill one/ }));

    expect(listener).toHaveBeenCalledTimes(1);
    expect((listener.mock.calls[0][0] as CustomEvent<string>).detail).toBe("/drills?drill=d1");
    expect(screen.queryByRole("dialog")).toBeNull();
    window.removeEventListener(SEARCH_NAVIGATE_EVENT, listener);
  });

  it("ignores_navigation_keys_while_loading_or_without_results", async () => {
    renderSearch();
    const input = openWithTrigger();
    apiFetchMock.mockImplementation(() => new Promise(() => {}));
    typeQuery("async");
    await advance(250);

    fireEvent.keyDown(input, { key: "ArrowDown" });
    fireEvent.keyDown(input, { key: "Home" });
    fireEvent.keyDown(input, { key: "End" });
    fireEvent.keyDown(input, { key: "Enter" });
    expect(pushMock).not.toHaveBeenCalled();
    expect(input.getAttribute("aria-activedescendant")).toBeNull();

    apiFetchMock.mockReset();
    apiFetchMock.mockResolvedValueOnce(makeView([]));
    typeQuery("none");
    await advance(250);
    await flushPromises();
    fireEvent.keyDown(input, { key: "ArrowDown" });
    fireEvent.keyDown(input, { key: "Enter" });
    expect(pushMock).not.toHaveBeenCalled();
    expect(input.getAttribute("aria-activedescendant")).toBeNull();
  });

  it("applies_filters_immediately_with_query_parameters_and_renders_profile_options", async () => {
    renderSearch();
    const input = openWithTrigger();
    const typeSelect = screen.getByLabelText("Content type") as HTMLSelectElement;
    const profileSelect = screen.getByLabelText("Career Profile") as HTMLSelectElement;
    const levelSelect = screen.getByLabelText("Level") as HTMLSelectElement;

    expect([...typeSelect.options].map((option) => option.textContent)).toEqual([
      "All types",
      "Prep Bank questions",
      "Interview Drills",
      "Coding Lab challenges",
      "Competencies",
      "Glossary terms",
      "Study workspaces",
      "Study lessons",
      "Study resources",
      "Learning records",
      "Reference documents",
      "Interview reports",
    ]);
    expect([...profileSelect.options].map((option) => option.textContent)).toEqual([
      "All profiles",
      "AI Engineer",
      ".NET Backend Engineer",
    ]);
    expect([...levelSelect.options].map((option) => option.textContent)).toEqual([
      "All levels",
      "Junior",
      "Mid-level",
      "Senior",
      "Architect",
    ]);

    fireEvent.change(typeSelect, { target: { value: "drill" } });
    expect(apiFetchMock).not.toHaveBeenCalled();

    apiFetchMock.mockResolvedValue(makeView([]));
    typeQuery("async");
    await advance(250);
    expect(apiFetchMock).toHaveBeenLastCalledWith(
      "/api/v1/search?q=async&type=drill&limit=20&offset=0",
      expect.objectContaining({ signal: expect.any(AbortSignal) }),
    );

    fireEvent.change(typeSelect, { target: { value: "coding_challenge" } });
    expect(apiFetchMock).toHaveBeenLastCalledWith(
      "/api/v1/search?q=async&type=coding_challenge&limit=20&offset=0",
      expect.objectContaining({ signal: expect.any(AbortSignal) }),
    );

    fireEvent.change(profileSelect, { target: { value: "ai-engineer" } });
    expect(apiFetchMock).toHaveBeenLastCalledWith(
      "/api/v1/search?q=async&type=coding_challenge&profile=ai-engineer&limit=20&offset=0",
      expect.objectContaining({ signal: expect.any(AbortSignal) }),
    );

    fireEvent.change(levelSelect, { target: { value: "senior" } });
    expect(apiFetchMock).toHaveBeenLastCalledWith(
      "/api/v1/search?q=async&type=coding_challenge&profile=ai-engineer&level=senior&limit=20&offset=0",
      expect.objectContaining({ signal: expect.any(AbortSignal) }),
    );

    const callsBeforeBlank = apiFetchMock.mock.calls.length;
    typeQuery("");
    fireEvent.change(typeSelect, { target: { value: "drill" } });
    await advance(250);
    expect(apiFetchMock.mock.calls.length).toBe(callsBeforeBlank);
    expect(input.value).toBe("");
    expect(screen.getByRole("status").textContent).toBe("");
  });

  it("ignores_stale_responses_and_abort_errors_and_close_during_fetch", async () => {
    const pending: {
      url: string;
      resolve: (value: SearchView) => void;
      reject: (reason: unknown) => void;
    }[] = [];
    apiFetchMock.mockImplementation(
      (url, init) =>
        new Promise<SearchView>((resolve, reject) => {
          const signal = init?.signal;
          if (signal?.aborted) {
            reject(new NotReadyError());
            return;
          }
          signal?.addEventListener("abort", () => reject(new NotReadyError()));
          pending.push({ url: String(url), resolve, reject });
        }),
    );
    renderSearch();
    openWithTrigger();
    const firstView = makeView([makeItem({ id: "first", type: "drill", title: "First result" })]);
    const secondView = makeView([makeItem({ id: "second", type: "drill", title: "Second result" })]);

    typeQuery("first");
    await advance(250);
    expect(pending).toHaveLength(1);
    expect(screen.getByRole("status").textContent).toBe("Searching…");

    typeQuery("second");
    await flushPromises();
    expect(screen.queryByRole("alert")).toBeNull();
    expect(screen.getByRole("status").textContent).toBe("Searching…");

    await advance(250);
    expect(pending).toHaveLength(2);
    pending[0].resolve(firstView);
    await flushPromises();
    expect(screen.queryByRole("listbox")).toBeNull();
    expect(screen.getByRole("status").textContent).toBe("Searching…");

    pending[1].resolve(secondView);
    await flushPromises();
    expect(screen.getByRole("option", { name: /Second result/ })).toBeTruthy();
    expect(screen.queryByRole("option", { name: /First result/ })).toBeNull();

    typeQuery("third");
    await advance(250);
    expect(pending).toHaveLength(3);
    typeQuery("fourth");
    await advance(250);
    expect(pending).toHaveLength(4);
    pending[2].reject(new NotReadyError());
    await flushPromises();
    expect(screen.queryByRole("alert")).toBeNull();
    expect(screen.getByRole("status").textContent).toBe("Searching…");
    const fourthView = makeView([makeItem({ id: "fourth", type: "drill", title: "Fourth result" })]);
    pending[3].resolve(fourthView);
    await flushPromises();
    expect(screen.getByRole("option", { name: /Fourth result/ })).toBeTruthy();

    typeQuery("fifth");
    await advance(250);
    expect(pending).toHaveLength(5);
    fireEvent.click(screen.getByRole("button", { name: "Close" }));
    expect(screen.queryByRole("dialog")).toBeNull();
    pending[4].resolve(makeView([makeItem({ id: "fifth", type: "drill", title: "Fifth result" })]));
    await flushPromises();
    const reopened = openWithTrigger();
    expect(reopened.value).toBe("");
    expect(
      screen.getByText(
        "Search Prep Bank questions, drills, coding challenges, glossary terms, study content and reports.",
        { selector: "p" },
      ),
    ).toBeTruthy();
  });

  it("keeps_tab_focus_inside_the_dialog", async () => {
    vi.spyOn(HTMLElement.prototype, "getClientRects").mockReturnValue({
      length: 1,
      item: () => null,
    } as unknown as DOMRectList);
    renderSearch();
    const input = openWithTrigger();
    await searchAndResolve(
      makeView([makeItem({ id: "p1", type: "prep_question", title: "Prep one" })]),
    );
    const close = screen.getByRole("button", { name: "Close" });
    close.focus();

    fireEvent.keyDown(document, { key: "Tab" });

    expect(document.activeElement).toBe(input);
    expect(screen.getByRole("dialog").contains(document.activeElement)).toBe(true);
    expect(within(screen.getByRole("dialog")).getByRole("listbox")).toBeTruthy();
  });
});
