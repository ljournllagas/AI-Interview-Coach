// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, expect, it, vi } from "vitest";

import { latestUpdate, updates } from "@/lib/whats-new/updates";

const { apiFetch } = vi.hoisted(() => ({ apiFetch: vi.fn() }));

vi.mock("@/lib/api/client", () => ({ apiFetch }));

// The provider remembers a seen Update for the life of the page, so each test loads it again.
async function load() {
  const { WhatsNewProvider } = await import("./whats-new-provider");
  const { WhatsNewCard } = await import("./whats-new-card");
  const { default: WhatsNewPage } = await import("@/app/(app)/whats-new/page");

  return { WhatsNewProvider, WhatsNewCard, WhatsNewPage };
}

const saved = [
  "/api/v1/settings",
  expect.objectContaining({
    method: "PUT",
    body: JSON.stringify({ whatsNewSeenId: latestUpdate.id }),
  }),
];

beforeEach(() => {
  vi.resetModules();
  apiFetch.mockReset();
  apiFetch.mockResolvedValue(undefined);
});

afterEach(cleanup);

it("card_shows_the_latest_update_and_dismiss_hides_it", async () => {
  const { WhatsNewProvider, WhatsNewCard } = await load();
  render(
    <WhatsNewProvider initialUnread>
      <WhatsNewCard />
    </WhatsNewProvider>,
  );

  expect(screen.getByText(latestUpdate.title)).toBeTruthy();
  expect(screen.getByText(latestUpdate.body)).toBeTruthy();
  expect(screen.getByRole("link", { name: "See all updates" }).getAttribute("href")).toBe(
    "/whats-new",
  );

  fireEvent.click(screen.getByRole("button", { name: "Dismiss update" }));

  expect(screen.queryByText(latestUpdate.title)).toBeNull();
  expect(apiFetch.mock.calls).toEqual([saved]);
});

it("card_is_hidden_when_nothing_is_unread", async () => {
  const { WhatsNewProvider, WhatsNewCard } = await load();
  render(
    <WhatsNewProvider initialUnread={false}>
      <WhatsNewCard />
    </WhatsNewProvider>,
  );

  expect(screen.queryByText(latestUpdate.title)).toBeNull();
});

it("failed_save_keeps_the_card_hidden_without_an_error", async () => {
  apiFetch.mockRejectedValue(new Error("offline"));
  const { WhatsNewProvider, WhatsNewCard } = await load();
  render(
    <WhatsNewProvider initialUnread>
      <WhatsNewCard />
    </WhatsNewProvider>,
  );

  fireEvent.click(screen.getByRole("button", { name: "Dismiss update" }));
  await waitFor(() => expect(apiFetch).toHaveBeenCalled());

  expect(screen.queryByText(latestUpdate.title)).toBeNull();
  expect(screen.queryByRole("alert")).toBeNull();
});

it("card_stays_hidden_after_a_failed_save_when_the_provider_mounts_again", async () => {
  apiFetch.mockRejectedValue(new Error("offline"));
  const { WhatsNewProvider, WhatsNewCard } = await load();
  const shell = (
    <WhatsNewProvider initialUnread>
      <WhatsNewCard />
    </WhatsNewProvider>
  );
  const first = render(shell);
  fireEvent.click(screen.getByRole("button", { name: "Dismiss update" }));
  first.unmount();

  render(shell);

  expect(screen.queryByText(latestUpdate.title)).toBeNull();
});

it("opening_the_page_marks_the_latest_update_as_seen_only_while_unread", async () => {
  const { WhatsNewProvider, WhatsNewPage } = await load();
  const read = render(
    <WhatsNewProvider initialUnread={false}>
      <WhatsNewPage />
    </WhatsNewProvider>,
  );
  expect(apiFetch).not.toHaveBeenCalled();
  read.unmount();

  render(
    <WhatsNewProvider initialUnread>
      <WhatsNewPage />
    </WhatsNewProvider>,
  );
  await waitFor(() => expect(apiFetch.mock.calls).toEqual([saved]));
});

it("page_lists_every_update_newest_first_with_h1_whats_new", async () => {
  const { WhatsNewPage } = await load();
  render(<WhatsNewPage />);

  expect(screen.getByRole("heading", { level: 1 }).textContent).toBe("What's new");
  const items = screen.getAllByRole("article");
  expect(items.map((item) => within(item).getByRole("heading", { level: 2 }).textContent)).toEqual(
    updates.map((update) => update.title),
  );
  items.forEach((item, index) => {
    const { body, link, publishedAt } = updates[index];
    expect(within(item).getByText(body)).toBeTruthy();
    expect(item.querySelector("time")?.getAttribute("datetime")).toBe(publishedAt);
    if (link) {
      expect(within(item).getByRole("link", { name: link.label }).getAttribute("href")).toBe(link.href);
    }
  });
});
