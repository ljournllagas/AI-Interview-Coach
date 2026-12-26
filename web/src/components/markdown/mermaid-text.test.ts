import { describe, expect, it } from "vitest";

import { describeMermaid, diagramAccessibleName } from "./mermaid-text";

describe("describeMermaid", () => {
  it("reads flowchart steps in order and connections with their labels", () => {
    const text = describeMermaid(
      [
        "flowchart LR",
        '    Req["Request"] --> Tok["Split text into tokens"]',
        '    Tok --> Check{"Supported by cited evidence?"}',
        '    Check -->|"Yes"| Use["Use the answer"]',
        "    Check -->|No| Fix(Add grounding)",
        "    Use -.-> Done([Done])",
      ].join("\n"),
    );
    expect(text).toEqual({
      kind: "flowchart",
      title: null,
      description: null,
      nodes: [
        "Request",
        "Split text into tokens",
        "Supported by cited evidence?",
        "Use the answer",
        "Add grounding",
        "Done",
      ],
      edges: [
        { from: "Request", to: "Split text into tokens", label: null },
        { from: "Split text into tokens", to: "Supported by cited evidence?", label: null },
        { from: "Supported by cited evidence?", to: "Use the answer", label: "Yes" },
        { from: "Supported by cited evidence?", to: "Add grounding", label: "No" },
        { from: "Use the answer", to: "Done", label: null },
      ],
    });
  });

  it("handles chains, & groups, text links, bare ids and labels with brackets or semicolons", () => {
    const text = describeMermaid(
      [
        "graph TD",
        "  A & B --> C --> D",
        '  C -- "on retry" --> A',
        '  D["Beta(4, 6); prior"]',
        "  subgraph Group",
        "  E---F",
        "  end",
        "  %% a comment",
      ].join("\n"),
    );
    expect(text.kind).toBe("flowchart");
    if (text.kind !== "flowchart") return;
    expect(text.nodes).toEqual(["A", "B", "C", "Beta(4, 6); prior", "E", "F"]);
    expect(text.edges).toEqual([
      { from: "A", to: "C", label: null },
      { from: "B", to: "C", label: null },
      { from: "C", to: "Beta(4, 6); prior", label: null },
      { from: "C", to: "A", label: "on retry" },
      { from: "E", to: "F", label: null },
    ]);
  });

  it("reads sequence participants and messages in order", () => {
    const text = describeMermaid(
      [
        "sequenceDiagram",
        "    participant C as Client",
        "    participant A as ASP.NET Core action",
        "    C->>A: Send request",
        "    loop Every row",
        "    A-->>C: Send response",
        "    end",
        "    Note over C,A: Both sides time out",
      ].join("\n"),
    );
    expect(text).toEqual({
      kind: "sequence",
      title: null,
      description: null,
      participants: ["Client", "ASP.NET Core action"],
      messages: [
        { from: "Client", to: "ASP.NET Core action", text: "Send request" },
        { from: "ASP.NET Core action", to: "Client", text: "Send response" },
        { from: "Client", to: "ASP.NET Core action", text: "Note: Both sides time out" },
      ],
    });
  });

  it("takes accTitle and accDescr, one-line or as a block", () => {
    const oneLine = describeMermaid(
      ["flowchart TD", "  accTitle: Token flow", "  accDescr: How a request becomes an answer", "  A --> B"].join(
        "\n",
      ),
    );
    expect(oneLine.title).toBe("Token flow");
    expect(oneLine.description).toBe("How a request becomes an answer");

    const block = describeMermaid(
      ["sequenceDiagram", "  accDescr {", "    Two lines", "    of description", "  }", "  A->>B: Hi"].join("\n"),
    );
    expect(block.description).toBe("Two lines of description");
    expect(block.kind).toBe("sequence");
  });

  it("falls back to the source for diagrams it can't read in full", () => {
    expect(describeMermaid("pie title Pets\n  \"Dogs\" : 3").kind).toBe("source");
    expect(describeMermaid('flowchart TD\n  A["never closed --> B').kind).toBe("source");
    expect(describeMermaid("sequenceDiagram\n  something odd here").kind).toBe("source");
  });
});

describe("diagramAccessibleName", () => {
  it("prefers accTitle, else lists the labels, cut with a count past the budget", () => {
    expect(diagramAccessibleName(describeMermaid("flowchart TD\n  accTitle: Token flow\n  A --> B"))).toBe(
      "Diagram: Token flow",
    );
    expect(diagramAccessibleName(describeMermaid('flowchart TD\n  A["Start"] --> B["End"]'))).toBe(
      "Diagram: Start, End",
    );
    const long = Array.from({ length: 12 }, (_, index) => `N${index}["Step number ${index} of the flow"]`);
    const name = diagramAccessibleName(describeMermaid(["flowchart TD", long.join(" --> ")].join("\n")));
    expect(name.startsWith("Diagram: Step number 0 of the flow, Step number 1 of the flow")).toBe(true);
    expect(name).toMatch(/ and \d+ more$/);
    expect(name.length).toBeLessThan(170);

    expect(
      diagramAccessibleName(describeMermaid("sequenceDiagram\n  participant U as User\n  U->>App: Request")),
    ).toBe("Sequence diagram: User, App");
    expect(diagramAccessibleName(describeMermaid("pie\n  \"A\" : 1"))).toBe("Diagram");
  });
});

it("decodes_entity_codes_once_after_the_other_label_steps", () => {
  const text = describeMermaid('flowchart LR\n  a["#96;x#96; #lt;br#gt; #35;58; #999999999;"]');

  expect(text.kind === "flowchart" && text.nodes).toEqual(["`x` <br> #58; #999999999;"]);
});
