// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { resolveStop, tourStops, type OpenInterview } from "@/lib/tour/stops";

import TourPlayer from "./tour-player";

const { nav, router } = vi.hoisted(() => ({
  nav: { path: "/" },
  router: { replace: vi.fn(), push: vi.fn() },
}));

vi.mock("next/navigation", () => ({
  usePathname: () => nav.path,
  useRouter: () => router,
}));

const onEnd = vi.fn();
let reducedMotion = false;

type AppProps = {
  openInterview: Promise<OpenInterview>;
  heading?: boolean;
  state?: string;
};

function App({ openInterview, heading = true, state }: AppProps) {
  return (
    <>
      <button data-tour="account-menu">Account menu</button>
      <main id="main-content" data-app-state={state}>
        {heading && <h1>{nav.path}</h1>}
        <input aria-label="On the page" />
        <a data-tour="next-step">Next step</a>
      </main>
      <TourPlayer openInterview={openInterview} onEnd={onEnd} />
    </>
  );
}

const frames = (ms = 100) => act(async () => void (await vi.advanceTimersByTimeAsync(ms)));
const continueButton = () => screen.getByRole("button", { name: /^(Tap anywhere to|Loading…)/ });
const typed = () => document.querySelector("[data-typed]")?.textContent;
const announced = () => document.querySelector("[aria-live]")?.textContent;

async function start(props: Partial<AppProps> = {}) {
  const all = { openInterview: Promise.resolve("none" as const), ...props };
  const view = render(<App {...all} />);
  await frames();

  return {
    async show(path: string, next: Partial<AppProps> = {}) {
      nav.path = path;
      view.rerender(<App {...all} {...next} />);
      await frames();
    },
  };
}

/** Completes the message and opens the next stop. */
async function advance() {
  fireEvent.click(continueButton());
  await frames();
  fireEvent.click(continueButton());
  await frames();
}

/** Goes to a stop, given by its index. */
async function goTo(app: Awaited<ReturnType<typeof start>>, index: number) {
  for (let current = 0; current < index; current++) {
    await advance();
    await app.show(resolveStop(current + 1, "none").page!);
  }
}

beforeEach(() => {
  vi.useFakeTimers();
  nav.path = "/";
  reducedMotion = false;
  onEnd.mockReset();
  router.replace.mockReset();
  router.push.mockReset();
  vi.stubGlobal("matchMedia", () => ({ matches: reducedMotion }));
  vi.spyOn(window, "scrollTo").mockImplementation(() => {});
  vi.spyOn(Element.prototype, "getClientRects").mockReturnValue({ length: 1 } as DOMRectList);
});

afterEach(() => {
  cleanup();
  vi.useRealTimers();
  vi.restoreAllMocks();
  vi.unstubAllGlobals();
});

describe("TourPlayer", () => {
  it("is_a_modal_dialog_named_product_tour_with_focus_on_the_continue_button", async () => {
    await start();

    const dialog = screen.getByRole("dialog", { name: "Product tour" });
    expect(dialog.getAttribute("aria-modal")).toBe("true");
    expect(document.activeElement).toBe(continueButton());
    expect(continueButton().textContent).toBe("Tap anywhere to continue");
  });

  it("types_the_message_after_the_cursor_arrives", async () => {
    await start();
    expect(typed()).toBe("");

    await frames(1000);
    const part = typed()!;
    expect(part.length).toBeGreaterThan(0);
    expect(tourStops[0].message.startsWith(part)).toBe(true);
    expect(part).not.toBe(tourStops[0].message);

    await frames(2000);
    expect(typed()).toBe(tourStops[0].message);
  });

  it("first_click_completes_the_message_and_the_second_opens_the_next_stop", async () => {
    await start();

    fireEvent.click(screen.getByRole("dialog"));
    await frames();
    expect(typed()).toBe(tourStops[0].message);
    expect(router.replace).not.toHaveBeenCalled();

    fireEvent.click(screen.getByRole("dialog"));
    await frames();
    expect(router.replace.mock.calls).toEqual([["/career-profiles"]]);
    expect(router.push).not.toHaveBeenCalled();
  });

  it("skip_ends_the_tour_and_does_not_continue_it", async () => {
    await start();
    await frames(3000);

    fireEvent.click(screen.getByRole("button", { name: "Skip" }));
    await frames();

    expect(onEnd.mock.calls).toEqual([["skipped"]]);
    expect(router.replace).not.toHaveBeenCalled();
  });

  it("right_arrow_advances_while_skip_has_focus", async () => {
    await start();
    await frames(3000);
    const skip = screen.getByRole("button", { name: "Skip" });
    skip.focus();

    fireEvent.keyDown(skip, { key: "ArrowRight" });
    await frames();

    expect(router.replace).toHaveBeenCalledWith("/career-profiles");
    expect(onEnd).not.toHaveBeenCalled();
    expect(document.activeElement).toBe(continueButton());
  });

  it("held_keys_do_not_advance", async () => {
    await start();
    await frames(3000);

    // The browser sends a click for each keydown whose default is not prevented.
    for (const key of ["Enter", " ", "ArrowRight"]) {
      expect(fireEvent.keyDown(continueButton(), { key, repeat: true })).toBe(false);
    }
    expect(fireEvent.keyDown(continueButton(), { key: "Enter" })).toBe(true);
    await frames();

    expect(router.replace).not.toHaveBeenCalled();
  });

  it("shows_loading_and_ignores_clicks_until_the_page_is_ready", async () => {
    const app = await start();
    await advance();
    expect(continueButton().textContent).toBe("Loading…");
    expect(continueButton().getAttribute("aria-disabled")).toBe("true");
    expect(document.activeElement).toBe(continueButton());

    fireEvent.click(continueButton());
    await app.show("/career-profiles", { heading: false });
    fireEvent.click(continueButton());
    await frames();
    expect(continueButton().textContent).toBe("Loading…");
    expect(router.replace).toHaveBeenCalledTimes(1);

    await app.show("/career-profiles");
    expect(continueButton().textContent).toBe("Tap anywhere to continue");
  });

  it("escape_and_skip_work_while_the_page_loads", async () => {
    await start({ heading: false });
    expect(screen.getByRole("button", { name: "Skip" })).toBeTruthy();

    fireEvent.keyDown(continueButton(), { key: "Escape" });
    await frames();

    expect(onEnd.mock.calls).toEqual([["skipped"]]);
  });

  it.each(["Skip", "Escape"])("%s_returns_to_the_page_where_the_tour_started", async (how) => {
    const app = await start();
    await goTo(app, 2);
    await frames(3000);
    router.replace.mockReset();

    if (how === "Skip") fireEvent.click(screen.getByRole("button", { name: "Skip" }));
    else fireEvent.keyDown(continueButton(), { key: "Escape" });
    await frames();

    expect(onEnd.mock.calls).toEqual([["skipped"]]);
    expect(router.replace.mock.calls).toEqual([["/"]]);
  });

  it.each(["Skip", "Escape", "finishing"])("%s_leaves_the_page_scrolled_to_the_top", async (how) => {
    const app = await start();
    if (how === "finishing") {
      await goTo(app, tourStops.length - 1);
      fireEvent.click(continueButton());
      await frames();
    }
    expect(window.scrollTo).not.toHaveBeenCalled();

    if (how === "Skip") fireEvent.click(screen.getByRole("button", { name: "Skip" }));
    else if (how === "Escape") fireEvent.keyDown(continueButton(), { key: "Escape" });
    else fireEvent.click(continueButton());
    await frames();

    expect(window.scrollTo).toHaveBeenCalledWith({ top: 0, behavior: "instant" });
    expect(onEnd.mock.calls).toEqual([[how === "finishing" ? "finished" : "skipped"]]);
  });

  it("popstate_does_not_send_the_learner_back_to_the_start_page", async () => {
    const app = await start();
    await goTo(app, 2);
    router.replace.mockReset();

    fireEvent.popState(window);
    await frames();

    expect(onEnd.mock.calls).toEqual([["skipped"]]);
    expect(router.replace).not.toHaveBeenCalled();
  });

  it("stop_4_waits_for_the_open_interview_result", async () => {
    let resolve!: (value: OpenInterview) => void;
    const app = await start({ openInterview: new Promise((done) => (resolve = done)) });
    await goTo(app, 2);
    await advance();

    expect(continueButton().textContent).toBe("Loading…");
    expect(router.replace).not.toHaveBeenCalledWith("/interviews/new");

    resolve("none");
    await frames();
    expect(router.replace).toHaveBeenLastCalledWith("/interviews/new");
  });

  it("stop_4_with_an_open_interview_opens_no_page", async () => {
    const app = await start({ openInterview: Promise.resolve("open") });
    await goTo(app, 2);
    await advance();
    await frames(3000);

    expect(router.replace).not.toHaveBeenCalledWith("/interviews/new");
    expect(typed()).toBe("You have an interview in progress. Resume it from the menu.");
  });

  it.each(["click", "Escape"])("last_stop_hides_skip_and_finishes_on_%s", async (how) => {
    const app = await start();
    await goTo(app, 8);
    await frames(3000);

    expect(screen.queryByRole("button", { name: "Skip" })).toBeNull();
    expect(continueButton().textContent).toBe("Tap anywhere to finish");
    if (how === "click") fireEvent.click(continueButton());
    else fireEvent.keyDown(continueButton(), { key: "Escape" });
    await frames();

    expect(onEnd.mock.calls).toEqual([["finished"]]);
  });

  it("popstate_ends_the_tour_as_skipped_one_time", async () => {
    const app = await start();
    await goTo(app, 1);

    fireEvent.popState(window);
    await app.show("/somewhere");

    expect(onEnd.mock.calls).toEqual([["skipped"]]);
  });

  it("error_screen_ends_the_tour_as_aborted", async () => {
    const app = await start();
    await advance();
    await app.show("/career-profiles", { state: "error" });

    expect(onEnd.mock.calls).toEqual([["aborted"]]);
  });

  it("redirect_ends_the_tour_as_aborted", async () => {
    const app = await start();
    await advance();
    await app.show("/onboarding");

    expect(onEnd.mock.calls).toEqual([["aborted"]]);
    expect(router.replace).toHaveBeenCalledTimes(1);
  });

  it("reduced_motion_shows_the_full_message_at_once", async () => {
    reducedMotion = true;
    await start();

    expect(typed()).toBe(tourStops[0].message);
  });

  it("announces_step_and_full_message_one_time_for_each_stop", async () => {
    const app = await start();
    const first = `Step 1 of 9. ${tourStops[0].message}`;
    expect(announced()).toBe(first);
    await frames(3000);
    expect(announced()).toBe(first);
    expect(document.querySelector("[data-typed]")?.closest('[aria-hidden="true"]')).toBeTruthy();

    await goTo(app, 1);
    expect(announced()).toBe(`Step 2 of 9. ${tourStops[1].message}`);
  });

  it("returns_focus_to_the_continue_button_when_the_page_takes_it", async () => {
    await start();

    act(() => screen.getByLabelText("On the page", { selector: "input" }).focus());
    await frames();

    expect(document.activeElement).toBe(continueButton());
  });
});
