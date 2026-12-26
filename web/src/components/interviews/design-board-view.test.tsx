// @vitest-environment jsdom
import { cleanup, render, screen, waitFor, within } from "@testing-library/react";
import { afterEach, expect, it, vi } from "vitest";

import { DesignBoardView } from "./design-board-view";

vi.mock("mermaid", () => ({
  default: {
    initialize: vi.fn(),
    render: vi.fn(async () => ({ svg: '<svg xmlns="http://www.w3.org/2000/svg"><g></g></svg>' })),
  },
}));

afterEach(cleanup);

it("shows_the_diagram_and_a_read_only_list_of_components_and_links", async () => {
  render(
    <DesignBoardView
      board={{
        version: 1,
        nodes: [
          { id: "n1", label: "Web app", kind: "client" },
          { id: "n2", label: "Orders API", kind: "service", note: "3 replicas" },
        ],
        links: [{ from: "n1", to: "n2", label: "POST /orders", mode: "async" }],
      }}
    />,
  );

  const components = within(screen.getByRole("list", { name: "Components" })).getAllByRole("listitem");
  expect(components.map((item) => item.textContent)).toEqual([
    "Web app (Client)",
    "Orders API (Service) · 3 replicas",
  ]);
  const links = within(screen.getByRole("list", { name: "Links" })).getAllByRole("listitem");
  expect(links.map((item) => item.textContent)).toEqual(["Web app → Orders API · async · POST /orders"]);
  expect(screen.queryByRole("button")).toBeNull();
  await waitFor(() => expect(screen.getByRole("img")).toBeTruthy());
});
