// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const { apiFetch, nav, player } = vi.hoisted(() => ({
  apiFetch: vi.fn(),
  nav: { path: "/" },
  player: { fails: false },
}));

vi.mock("@/lib/api/client", () => ({ apiFetch }));
vi.mock("next/navigation", () => ({ usePathname: () => nav.path }));
vi.mock("@/components/tour/tour-player", () => ({
  get default() {
    if (player.fails) throw new Error("chunk failed");
    return function Player({
      openInterview,
      onEnd,
    }: {
      openInterview: Promise<string>;
      onEnd: (outcome: string) => void;
    }) {
      return (
        <div role="dialog">
          <button onClick={() => onEnd("finished")}>finish</button>
          <button onClick={() => onEnd("skipped")}>skip</button>
          <button onClick={() => onEnd("aborted")}>abort</button>
          <button
            onClick={async (event) => {
              const button = event.currentTarget;
              button.dataset.open = await openInterview;
            }}
          >
            read
          </button>
        </div>
      );
    };
  },
}));

let interviews: () => Promise<unknown>;

const saves = () => apiFetch.mock.calls.filter(([path]) => path === "/api/v1/settings");
const settle = () => act(async () => void (await new Promise((done) => setTimeout(done, 30))));

// The provider remembers an ended tour for the life of the page, so each test loads it again.
async function load() {
  const { TourProvider, useTour } = await import("./tour-provider");
  const results: string[] = [];
  const controller = new AbortController();

  function Starter() {
    const { startTour } = useTour();
    return (
      <button onClick={async () => void results.push(await startTour(controller.signal))}>
        start
      </button>
    );
  }

  return {
    results,
    controller,
    ui: (autoStart: boolean) => (
      <TourProvider autoStart={autoStart}>
        <Starter />
      </TourProvider>
    ),
  };
}

beforeEach(() => {
  vi.resetModules();
  nav.path = "/";
  player.fails = false;
  interviews = async () => [{ status: "completed" }];
  apiFetch.mockReset();
  apiFetch.mockImplementation((path: string) =>
    path === "/api/v1/interviews" ? interviews() : Promise.resolve(undefined),
  );
});

afterEach(cleanup);

describe("automatic start", () => {
  it("starts_on_the_dashboard_when_no_interview_is_open", async () => {
    const { ui } = await load();
    render(ui(true));

    expect(await screen.findByRole("dialog")).toBeTruthy();
  });

  it("does_not_start_when_autoStart_is_false_or_the_path_is_not_the_dashboard", async () => {
    const { ui } = await load();
    const view = render(ui(false));
    await settle();
    expect(screen.queryByRole("dialog")).toBeNull();
    view.unmount();

    nav.path = "/study";
    render(ui(true));
    await settle();
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(apiFetch).not.toHaveBeenCalled();
  });

  it("does_not_start_with_an_open_interview_or_after_a_failed_list_request", async () => {
    const { ui } = await load();
    interviews = async () => [{ status: "active" }];
    const view = render(ui(true));
    await settle();
    expect(screen.queryByRole("dialog")).toBeNull();
    view.unmount();

    interviews = () => Promise.reject(new Error("offline"));
    render(ui(true));
    await settle();
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("does_not_start_after_the_user_leaves_the_dashboard", async () => {
    let answer!: (value: unknown) => void;
    interviews = () => new Promise((done) => (answer = done));
    const { ui } = await load();
    const view = render(ui(true));

    nav.path = "/study";
    view.rerender(ui(true));
    answer([]);
    await settle();

    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("shows_nothing_and_saves_nothing_when_the_tour_code_fails_on_automatic_start", async () => {
    player.fails = true;
    const { ui } = await load();
    render(ui(true));
    await settle();

    expect(screen.queryByRole("dialog")).toBeNull();
    expect(screen.queryByRole("alert")).toBeNull();
    expect(saves()).toEqual([]);
  });
});

describe("end", () => {
  it.each(["finish", "skip"])("saves_tourSeen_after_%s", async (how) => {
    const { ui } = await load();
    render(ui(true));
    fireEvent.click(await screen.findByRole("button", { name: how }));

    expect(screen.queryByRole("dialog")).toBeNull();
    expect(saves()).toEqual([
      [
        "/api/v1/settings",
        expect.objectContaining({ method: "PUT", body: JSON.stringify({ tourSeen: true }) }),
      ],
    ]);
  });

  it("saves_nothing_when_aborted_or_unmounted", async () => {
    const { ui } = await load();
    const view = render(ui(true));
    await screen.findByRole("dialog");
    view.unmount();
    expect(saves()).toEqual([]);

    render(ui(true));
    fireEvent.click(await screen.findByRole("button", { name: "abort" }));
    expect(screen.queryByRole("dialog")).toBeNull();
    expect(saves()).toEqual([]);
  });

  it.each(["finish", "skip", "abort"])(
    "does_not_start_again_in_this_tab_after_%s_even_if_the_save_fails",
    async (how) => {
      apiFetch.mockImplementation((path: string) =>
        path === "/api/v1/interviews" ? interviews() : Promise.reject(new Error("offline")),
      );
      const { ui } = await load();
      const view = render(ui(true));
      fireEvent.click(await screen.findByRole("button", { name: how }));
      await settle();
      expect(screen.queryByRole("dialog")).toBeNull();
      view.unmount();

      render(ui(true));
      await settle();
      expect(screen.queryByRole("dialog")).toBeNull();
    },
  );
});

describe("start from the menu", () => {
  it("passes_unknown_when_the_list_request_fails", async () => {
    interviews = () => Promise.reject(new Error("offline"));
    nav.path = "/study";
    const { ui, results } = await load();
    render(ui(false));

    fireEvent.click(screen.getByRole("button", { name: "start" }));
    const read = await screen.findByRole("button", { name: "read" });
    fireEvent.click(read);

    await waitFor(() => expect(read.dataset.open).toBe("unknown"));
    expect(results).toEqual(["started"]);
  });

  it("reports_a_failed_load_and_a_cancelled_start", async () => {
    const { ui, results, controller } = await load();
    render(ui(false));

    player.fails = true;
    fireEvent.click(screen.getByRole("button", { name: "start" }));
    await waitFor(() => expect(results).toEqual(["failed"]));

    player.fails = false;
    fireEvent.click(screen.getByRole("button", { name: "start" }));
    controller.abort();
    await waitFor(() => expect(results).toEqual(["failed", "cancelled"]));
    expect(screen.queryByRole("dialog")).toBeNull();
  });
});
