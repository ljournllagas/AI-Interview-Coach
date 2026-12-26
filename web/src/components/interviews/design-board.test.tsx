// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { useState } from "react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { boardLimits, type DesignBoard } from "@/lib/interviews/design-board";
import { draftFromBoard, type BoardDraft } from "@/lib/interviews/mermaid-board";

import { DesignBoardEditor } from "./design-board";

const mermaidMock = vi.hoisted(() => ({
  initialize: vi.fn(),
  render: vi.fn(async () => ({ svg: '<svg xmlns="http://www.w3.org/2000/svg"><g></g></svg>' })),
  parse: vi.fn(async () => true),
}));
vi.mock("mermaid", () => ({ default: mermaidMock }));

afterEach(cleanup);

let latest: BoardDraft = draftFromBoard(null);

function renderEditor(board: DesignBoard | null = null, disabled = false, draft = draftFromBoard(board)) {
  latest = draft;
  function Harness() {
    const [value, setValue] = useState<BoardDraft>(draft);
    return (
      <DesignBoardEditor
        value={value}
        disabled={disabled}
        onChange={(next) => {
          latest = next;
          setValue(next);
        }}
      />
    );
  }
  return render(<Harness />);
}

const field = (name: string) => screen.getByLabelText(name) as HTMLInputElement;
const button = (name: string) => screen.getByRole("button", { name }) as HTMLButtonElement;
const type = (name: string, value: string) => fireEvent.change(field(name), { target: { value } });

/** Enter in a text box submits its form. */
const pressEnter = (name: string) => fireEvent.submit(field(name).closest("form")!);

function addComponent(name: string, kind = "service") {
  type("Component name", name);
  type("Component type", kind);
  pressEnter("Component name");
}

const two: DesignBoard = {
  version: 1,
  nodes: [
    { id: "n1", label: "Web app", kind: "client" },
    { id: "n2", label: "Orders API", kind: "service" },
  ],
  links: [{ from: "n1", to: "n2", label: "POST /orders", mode: "sync" }],
};

describe("DesignBoardEditor", () => {
  it("adds_components_and_a_link_from_labelled_controls", () => {
    renderEditor();

    addComponent("Web app", "client");
    addComponent("Orders API");
    expect(document.activeElement).toBe(field("Component name"));
    expect(field("Component name").value).toBe("");
    type("From", "n2");
    type("To", "n1");
    type("Link label (optional)", "updates");
    type("Call type", "async");
    pressEnter("Link label (optional)");

    expect(latest.board).toEqual({
      version: 1,
      source: "list",
      nodes: [
        { id: "n1", label: "Web app", kind: "client" },
        { id: "n2", label: "Orders API", kind: "service" },
      ],
      links: [{ from: "n2", to: "n1", label: "updates", mode: "async" }],
    });
    expect(screen.getByText("2 of 30 components")).toBeTruthy();
    expect(screen.getByText("1 of 60 links")).toBeTruthy();
  });

  it("starts_a_link_from_the_first_component_to_the_second", () => {
    renderEditor({ ...two, links: [] });

    expect(field("From").value).toBe("n1");
    expect(field("To").value).toBe("n2");
  });

  it("edits_a_component_and_returns_focus_to_its_edit_button", () => {
    renderEditor(two);

    fireEvent.click(button("Edit component Orders API"));
    expect(document.activeElement).toBe(field("Component name"));
    expect(field("Component name").value).toBe("Orders API");
    type("Component name", "Order service");
    type("Note (optional)", "3 replicas");
    pressEnter("Component name");

    expect(latest.board!.nodes[1]).toEqual({
      id: "n2",
      label: "Order service",
      kind: "service",
      note: "3 replicas",
    });
    expect(latest.board!.links).toEqual(two.links);
    expect(document.activeElement).toBe(button("Edit component Order service"));
  });

  it("edits_a_link", () => {
    renderEditor(two);

    fireEvent.click(button("Edit link Web app to Orders API"));
    expect(field("Link label (optional)").value).toBe("POST /orders");
    type("Link label (optional)", "PUT /orders");
    pressEnter("Link label (optional)");

    expect(latest.board!.links).toEqual([{ from: "n1", to: "n2", label: "PUT /orders", mode: "sync" }]);
    expect(document.activeElement).toBe(button("Edit link Web app to Orders API"));
  });

  it("removes_a_component_with_its_links_and_keeps_focus", () => {
    renderEditor(two);

    fireEvent.click(button("Remove component Orders API"));

    expect(latest.board!.nodes).toEqual([two.nodes[0]]);
    expect(latest.board!.links).toEqual([]);
    expect(document.activeElement).toBe(field("Component name"));
  });

  it("removes_a_link_and_keeps_focus", () => {
    renderEditor(two);

    fireEvent.click(button("Remove link Web app to Orders API"));

    expect(latest.board!.links).toEqual([]);
    expect(document.activeElement).toBe(field("From"));
  });

  it("drops_the_board_when_its_last_component_goes", () => {
    renderEditor({ version: 1, nodes: [two.nodes[0]], links: [] });

    fireEvent.click(button("Remove component Web app"));

    expect(latest.board).toBeNull();
  });

  it("does_not_add_a_component_with_a_blank_name", () => {
    renderEditor();

    addComponent("   ");

    expect(latest.board).toBeNull();
    expect(button("Add component").disabled).toBe(true);
  });

  it("shows_the_counts_and_stops_adding_at_the_limits", () => {
    const nodes = Array.from({ length: boardLimits.nodes }, (_, index) => ({
      id: `n${index + 1}`,
      label: `Part ${index + 1}`,
      kind: "other" as const,
    }));
    const links = Array.from({ length: boardLimits.links }, () => ({ from: "n1", to: "n2", mode: "sync" as const }));
    renderEditor({ version: 1, nodes, links });
    type("Component name", "One more");

    expect(screen.getByText("30 of 30 components")).toBeTruthy();
    expect(screen.getByText("60 of 60 links")).toBeTruthy();
    expect(button("Add component").disabled).toBe(true);
    expect(button("Add link").disabled).toBe(true);
  });

  it("shows_a_hostile_name_as_plain_text_and_names_the_diagram_as_written", async () => {
    const label = "<script>x</script> onerror=1 javascript:a";
    const { container } = renderEditor({
      version: 1,
      nodes: [
        { id: "n1", label: "API: v2 #1", kind: "service" },
        { id: "n2", label, kind: "other" },
      ],
      links: [{ from: "n1", to: "n2", label: "a|b", mode: "sync" }],
    });

    expect(screen.getByRole("list", { name: "Components" }).textContent).toContain(label);
    expect(container.querySelector("script")).toBeNull();
    await waitFor(() => expect(screen.getByRole("img").getAttribute("aria-label")).toContain("API: v2 #1"));
    expect(screen.getByText("Diagram as text").closest("details")!.textContent).toContain("a|b");
  });

  it("locks_every_control_while_disabled", () => {
    renderEditor(two, true);

    for (const control of [
      field("Component name"),
      field("From"),
      button("Add link"),
      button("Edit component Web app"),
      button("Remove link Web app to Orders API"),
    ]) {
      expect(control.matches(":disabled")).toBe(true);
    }
  });
});

describe("DesignBoardEditor Mermaid tab", () => {
  const tab = (name: string) => screen.getByRole("tab", { name });
  const textBox = () => screen.getByLabelText("Mermaid text") as HTMLTextAreaElement;
  const write = (value: string) => fireEvent.change(textBox(), { target: { value } });
  const names = () => latest.board?.nodes.map((node) => node.label);
  const oldNotice = "This text is older than the list.";
  const commented = "flowchart LR\n  %% mine\n  a[Web app]";

  function typedDraft(mermaidText = commented): BoardDraft {
    return {
      board: { version: 1, nodes: [{ id: "n1", label: "Web app", kind: "other" }], links: [] },
      mermaidText,
      ids: { a: "n1" },
      setKinds: [],
      textIsOld: false,
    };
  }

  it("moves_between_the_tabs_with_the_arrow_keys", () => {
    renderEditor();

    fireEvent.keyDown(tab("List"), { key: "ArrowRight" });
    expect(tab("Mermaid").getAttribute("aria-selected")).toBe("true");
    expect(document.activeElement).toBe(tab("Mermaid"));
    fireEvent.keyDown(tab("Mermaid"), { key: "ArrowLeft" });
    expect(tab("List").getAttribute("aria-selected")).toBe("true");
  });

  it("reads_the_typed_text_after_a_pause_and_shows_the_subset_with_an_example", async () => {
    renderEditor();
    fireEvent.click(tab("Mermaid"));
    expect(screen.getByText(/Supported:/)).toBeTruthy();
    expect(screen.getByText(/web\[Web app\] --> api\[Orders API\]/)).toBeTruthy();

    write("flowchart LR\n  a[Web app] --> b[(Orders)]");

    expect(latest.board).toBeNull();
    await waitFor(() => expect(names()).toEqual(["Web app", "Orders"]));
    expect(screen.getByText("2 of 30 components")).toBeTruthy();
  });

  it("shows_the_line_of_a_bad_text_and_keeps_the_last_good_board", async () => {
    renderEditor(null, false, typedDraft());
    fireEvent.click(tab("Mermaid"));

    write("flowchart LR\n  subgraph x");

    const message = await screen.findByRole("alert");
    expect(message.textContent).toBe("Line 2: this Mermaid feature is not supported on the design board yet.");
    expect(names()).toEqual(["Web app"]);
  });

  it("keeps_the_text_when_the_list_changed_nothing", () => {
    renderEditor(null, false, typedDraft());

    fireEvent.click(tab("Mermaid"));
    fireEvent.click(tab("List"));
    fireEvent.click(tab("Mermaid"));

    expect(textBox().value).toBe(commented);
    expect(screen.queryByText(oldNotice)).toBeNull();
  });

  it("writes_the_board_as_text_after_a_list_change", () => {
    renderEditor(null, false, typedDraft("flowchart LR\n  a[Web app]"));
    addComponent("Orders", "database");
    expect(latest.textIsOld).toBe(true);
    expect(latest.setKinds).toEqual(["n2"]);

    fireEvent.click(tab("Mermaid"));

    expect(textBox().value).toBe('flowchart LR\n  n1["Web app"]\n  n2[("Orders")]');
    expect(latest.textIsOld).toBe(false);
    expect(latest.ids).toEqual({ n1: "n1", n2: "n2" });
  });

  it("asks_before_it_replaces_text_that_has_comments", () => {
    renderEditor(null, false, typedDraft());
    addComponent("Orders");
    fireEvent.click(tab("Mermaid"));
    expect(textBox().value).toBe(commented);

    fireEvent.click(button("Replace my text"));

    expect(textBox().value).toContain('n2["Orders"]');
    expect(textBox().value).not.toContain("%%");
    expect(document.activeElement).toBe(textBox());
    expect(screen.queryByRole("button", { name: "Replace my text" })).toBeNull();
  });

  it("keeps_the_declined_text_and_changes_the_board_only_after_an_edit", async () => {
    renderEditor(null, false, typedDraft());
    addComponent("Orders");
    fireEvent.click(tab("Mermaid"));

    fireEvent.click(button("Keep my text"));

    expect(screen.getByText(oldNotice)).toBeTruthy();
    expect(document.activeElement).toBe(textBox());
    await act(() => new Promise((resolve) => setTimeout(resolve, 500)));
    expect(names()).toEqual(["Web app", "Orders"]);

    write(`${commented}\n  c[Cache]`);

    expect(screen.queryByText(oldNotice)).toBeNull();
    await waitFor(() => expect(names()).toEqual(["Web app", "Cache"]));
  });

  it("forgets_the_mermaid_id_and_set_kind_of_a_removed_component", () => {
    renderEditor(null, false, { ...typedDraft(), setKinds: ["n1"] });

    fireEvent.click(button("Remove component Web app"));

    expect(latest.ids).toEqual({});
    expect(latest.setKinds).toEqual([]);
  });

  it("marks_a_kind_as_set_only_when_an_edit_changes_it", () => {
    renderEditor(null, false, typedDraft());

    fireEvent.click(button("Edit component Web app"));
    type("Component name", "Website");
    pressEnter("Component name");
    expect(latest.setKinds).toEqual([]);

    fireEvent.click(button("Edit component Website"));
    type("Component type", "cache");
    pressEnter("Component name");
    expect(latest.setKinds).toEqual(["n1"]);
  });

  it("keeps_what_was_typed_while_a_read_was_running", async () => {
    let finish!: () => void;
    mermaidMock.parse.mockImplementationOnce(
      () => new Promise<boolean>((resolve) => (finish = () => resolve(true))),
    );
    renderEditor();
    fireEvent.click(tab("Mermaid"));
    write("flowchart LR\n  a");
    await waitFor(() => expect(finish).toBeTruthy());

    write("flowchart LR\n  a --> b");
    await act(async () => finish());

    expect(textBox().value).toBe("flowchart LR\n  a --> b");
    await waitFor(() => expect(names()).toEqual(["a", "b"]));
  });

  it("locks_the_text_box_while_disabled", () => {
    renderEditor(null, true, typedDraft());
    fireEvent.click(tab("Mermaid"));

    expect(textBox().disabled).toBe(true);
  });
});
