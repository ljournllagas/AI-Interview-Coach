// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";

import { ApiError } from "@/lib/api/errors";

import { GlossaryProvider } from "@/components/glossary/glossary-provider";
import type { GlossaryEntryView } from "@/lib/glossary/types";

import { MarkdownEditor } from "./markdown-editor";
import { profileSampleLanguage } from "./code-samples";
import { MarkdownView } from "./markdown-view";

const mermaidMock = vi.hoisted(() => ({
  initialize: vi.fn(),
  render: vi.fn(async () => ({ svg: "" })),
}));

function riskyMermaidSvg() {
  return [
    '<svg xmlns="http://www.w3.org/2000/svg" onload="window.__xss = 2">',
    "<style>text { fill: red; }</style>",
    '<g><foreignObject><div>raw</div></foreignObject>',
    '<a href="javascript:window.__xss = 3"><text>Start</text></a>',
    '<text onclick="window.__xss = 4">Safe label</text>',
    "<script>window.__xss = 1</script></g></svg>",
  ].join("");
}

vi.mock("mermaid", () => ({ default: mermaidMock }));

afterEach(() => {
  cleanup();
  mermaidMock.render.mockReset();
  mermaidMock.render.mockResolvedValue({ svg: riskyMermaidSvg() });
});

describe("MarkdownView", () => {
  it("renders GFM tables and task lists with house tokens", () => {
    const { container } = render(
      <MarkdownView markdown={"| A | B |\n| - | - |\n| 1 | 2 |\n\n- [x] Done"} />,
    );

    expect(container.querySelector("table")).toBeTruthy();
    expect(screen.getByText("A")).toBeTruthy();
    expect(container.querySelector("input[type=checkbox]")).toBeTruthy();
    expect(container.querySelector("[data-markdown-view]")?.className).toContain("text-text-secondary");
  });

  it("caps lesson prose at a readable measure and scrolls wide tables", () => {
    const { container } = render(
      <MarkdownView
        size="lesson"
        markdown={"| Combined | Stream | Batch |\n| - | - | - |\n| Latency | Low | High |"}
      />,
    );

    const view = container.querySelector("[data-markdown-view]") as HTMLElement;
    expect(view.className).toContain("max-w-[68ch]");
    expect(view.className).toContain("sm:text-base");
    expect(container.querySelector("table")?.parentElement?.className).toContain("overflow-x-auto");
  });

  it("keeps lesson inline code at or above the 12px floor, including table cells", () => {
    const { container } = render(
      <MarkdownView
        size="lesson"
        markdown={
          "Use `Select` in prose.\n\n| Method | Use |\n| - | - |\n| `AsNoTracking` | read-only |\n| `Include` | related rows |"
        }
      />,
    );

    const view = container.querySelector("[data-markdown-view]") as HTMLElement;
    expect(view.className).toContain("[&_code]:text-[max(0.85em,12px)]");
    expect(view.className).not.toContain("[&_code]:text-[0.85em]");
    const tableCodes = [...container.querySelectorAll("td code")].map((code) => code.textContent);
    expect(tableCodes).toEqual(["AsNoTracking", "Include"]);
  });

  it("neutralizes raw HTML, script and event-handler payloads", () => {
    const payload =
      "<script>window.__xss = 1</script>\n\n<img src=x onerror=\"window.__xss = 1\">\n\n<iframe src=\"https://evil.test\"></iframe>";
    const { container } = render(<MarkdownView markdown={payload} />);

    expect(container.querySelector("script")).toBeNull();
    expect(container.querySelector("img")).toBeNull();
    expect(container.querySelector("iframe")).toBeNull();
    expect(container.innerHTML).not.toContain("<script");
    expect([...container.querySelectorAll("*")].some((element) =>
      [...element.attributes].some((attribute) => attribute.name.toLowerCase().startsWith("on")),
    )).toBe(false);
    expect(screen.getByText(/<script>window\.__xss = 1<\/script>/)).toBeTruthy();
  });

  it("shifts lesson markdown headings to H4+ through the heading offset", () => {
    render(
      <MarkdownView
        size="lesson"
        headingOffset={2}
        markdown={"# First\n\n## Second\n\n### Third"}
      />,
    );

    expect(screen.getByRole("heading", { level: 4, name: "First" })).toBeTruthy();
    expect(screen.getByRole("heading", { level: 4, name: "Second" })).toBeTruthy();
    expect(screen.getByRole("heading", { level: 5, name: "Third" })).toBeTruthy();
  });

  it("renders fenced C# and Python code blocks as escaped code", () => {
    const { container } = render(
      <MarkdownView
        markdown={[
          "**Summary.** Two samples follow.",
          "",
          "```csharp",
          'Console.WriteLine("<script>window.__xss = 1</script>");',
          "```",
          "",
          "```python",
          'print("<img src=x onerror=window.__xss=1>")',
          "```",
        ].join("\n")}
      />,
    );

    const csharp = container.querySelector('pre[data-code-block="csharp"] code');
    const python = container.querySelector('pre[data-code-block="python"] code');
    expect(csharp?.textContent).toContain('Console.WriteLine("<script>window.__xss = 1</script>");');
    expect(csharp?.className).toContain("language-csharp");
    expect(csharp?.parentElement?.getAttribute("tabindex")).toBe("0");
    expect(python?.textContent).toContain('print("<img src=x onerror=window.__xss=1>")');
    expect(python?.className).toContain("language-python");
    expect(container.querySelector("script")).toBeNull();
    expect(container.querySelector("img")).toBeNull();
  });

  it("renders a single-line fenced block without a language as a code block", () => {
    const { container } = render(<MarkdownView markdown={"```\nplain line\n```"} />);

    expect(container.querySelector('pre[data-code-block="text"] code')?.textContent).toBe(
      "plain line",
    );
  });

  it("renders a valid Mermaid block to sanitized SVG without script payloads", async () => {
    const { container } = render(
      <MarkdownView
        markdown={["```mermaid", "flowchart TD", '  A["Start"] --> B["End"]', "```"].join("\n")}
      />,
    );

    await waitFor(() => expect(container.querySelector("[data-mermaid-diagram] svg")).toBeTruthy());
    const diagram = container.querySelector("[data-mermaid-diagram]") as HTMLElement;
    expect(diagram.getAttribute("role")).toBe("img");
    expect(diagram.getAttribute("aria-label")).toBe("Diagram: Start, End");
    expect(diagram.querySelector("svg")?.getAttribute("aria-hidden")).toBe("true");
    expect(diagram.querySelector("script")).toBeNull();
    expect(diagram.querySelector("style")).toBeNull();
    expect(diagram.querySelector("foreignObject")).toBeNull();
    expect(diagram.querySelector("[onclick]")).toBeNull();
    expect(diagram.querySelector("svg[onload]")).toBeNull();
    expect(diagram.querySelector("[href]")).toBeNull();
    expect(diagram.innerHTML.toLowerCase()).not.toContain("javascript:");
    expect(diagram.textContent).toContain("Start");
    expect(diagram.textContent).toContain("Safe label");
    expect(mermaidMock.render).toHaveBeenCalledWith(
      expect.stringMatching(/^mermaid-/),
      'flowchart TD\n  A["Start"] --> B["End"]',
    );
  });

  it("names a rendered diagram, hides the drawing and offers a closed text version", async () => {
    mermaidMock.render.mockResolvedValue({
      svg: '<svg xmlns="http://www.w3.org/2000/svg" role="graphics-document document"><g><text>Request</text></g></svg>',
    });
    render(
      <MarkdownView
        markdown={[
          "```mermaid",
          "flowchart LR",
          '    Req["Request"] --> Check{"Supported by cited evidence?"}',
          '    Check -->|"Yes"| Use["Use the answer"]',
          "```",
        ].join("\n")}
      />,
    );

    // Axe's svg-img-alt and role-img-alt checks: exactly one exposed image, and it has a real name.
    const image = await screen.findByRole("img", {
      name: "Diagram: Request, Supported by cited evidence?, Use the answer",
    });
    expect(screen.getAllByRole("img")).toHaveLength(1);
    expect(image.querySelector("svg")?.getAttribute("aria-hidden")).toBe("true");
    expect(screen.queryByRole("graphics-document")).toBeNull();

    const disclosure = image.parentElement!.querySelector("details[data-mermaid-text]") as HTMLDetailsElement;
    expect(disclosure.open).toBe(false);
    const summary = disclosure.querySelector("summary")!;
    expect(summary.textContent).toBe("Diagram as text");
    fireEvent.click(summary);
    expect(disclosure.open).toBe(true);
    const lists = disclosure.querySelectorAll("li");
    expect([...lists].map((item) => item.textContent)).toEqual([
      "Request",
      "Supported by cited evidence?",
      "Use the answer",
      "Request →  to Supported by cited evidence?",
      "Supported by cited evidence? →  to Use the answer (Yes)",
    ]);
  });

  it("names a diagram from accTitle and describes it from accDescr", async () => {
    render(
      <MarkdownView
        markdown={[
          "```mermaid",
          "sequenceDiagram",
          "    accTitle: Tool call loop",
          "    accDescr: The app validates every tool call before it runs.",
          "    participant App as Application",
          "    App->>Tool: Execute",
          "```",
        ].join("\n")}
      />,
    );
    const image = await screen.findByRole("img", { name: "Diagram: Tool call loop" });
    expect(image.getAttribute("aria-describedby")).toBeTruthy();
    expect(document.getElementById(image.getAttribute("aria-describedby")!)?.textContent).toBe(
      "The app validates every tool call before it runs.",
    );
  });

  it("shows the diagram source in the text version when it can't read the diagram", async () => {
    render(<MarkdownView markdown={["```mermaid", "pie title Pets", '  "Dogs" : 3', "```"].join("\n")} />);
    const image = await screen.findByRole("img", { name: "Diagram" });
    const disclosure = image.parentElement!.querySelector("details[data-mermaid-text]")!;
    expect(disclosure.querySelector("figcaption")?.textContent).toBe("Diagram source");
    expect(disclosure.querySelector("pre code")?.textContent).toContain('"Dogs" : 3');
  });

  it("falls back to a safe code block for unsafe Mermaid or rendering failures", async () => {
    const unsafe = render(
      <MarkdownView
        markdown={["```mermaid", '%%{init: {"securityLevel": "loose"}}%%', "flowchart TD", '  A["Start"] --> B["End"]', "```"].join("\n")}
      />,
    );
    expect(unsafe.container.querySelector("[data-mermaid-fallback]")?.textContent).toContain(
      "securityLevel",
    );
    expect(unsafe.container.querySelector("[data-mermaid-diagram]")).toBeNull();
    expect(mermaidMock.render).not.toHaveBeenCalled();
    unsafe.unmount();

    mermaidMock.render.mockRejectedValueOnce(new Error("bad diagram"));
    const failed = render(
      <MarkdownView markdown={["```mermaid", "flowchart TD", "  broken", "```"].join("\n")} />,
    );
    await waitFor(() =>
      expect(failed.container.querySelector("[data-mermaid-fallback]")?.textContent).toContain(
        "broken",
      ),
    );
    expect(failed.container.querySelector("[data-mermaid-diagram]")).toBeNull();
  });

  it("strips javascript urls and marks external links safe", () => {
    const { container } = render(
      <MarkdownView
        markdown={[
          "[bad](javascript:alert(1))",
          "[obfuscated](java\u0000script:alert(1))",
          "[data](data:text/html,boom)",
          "[vb](vbscript:msgbox(1))",
          "[protocol-relative](//evil.example/x)",
          "[relative](docs/guide.md)",
          "[external](https://example.com/learn)",
          "[internal](/study/1)",
        ].join("\n\n")}
      />,
    );

    const anchors = [...container.querySelectorAll("a")];
    expect(anchors.some((anchor) => anchor.getAttribute("href")?.toLowerCase().includes("javascript"))).toBe(false);
    const external = anchors.find((anchor) => anchor.textContent === "external");
    expect(external?.getAttribute("href")).toBe("https://example.com/learn");
    expect(external?.getAttribute("target")).toBe("_blank");
    expect(external?.getAttribute("rel")).toBe("noopener noreferrer");
    const internal = anchors.find((anchor) => anchor.textContent === "internal");
    expect(internal?.getAttribute("href")).toBe("/study/1");
    expect(internal?.getAttribute("target")).toBeNull();
    const relative = anchors.find((anchor) => anchor.textContent === "relative");
    expect(relative?.getAttribute("href")).toBe("docs/guide.md");
    const protocolRelative = anchors.find((anchor) => anchor.textContent === "protocol-relative");
    expect(protocolRelative).toBeUndefined();
    for (const label of ["data", "vb"]) {
      const link = anchors.find((anchor) => anchor.textContent === label);
      expect(link?.getAttribute("href")).toBeUndefined();
    }
  });
});

describe("MarkdownEditor", () => {
  it("shows raw markdown, previews it, saves and cancels", async () => {
    const onSave = vi.fn(async () => undefined);
    const onCancel = vi.fn();
    render(
      <MarkdownEditor
        label="Lesson notes"
        value={"# Draft\n\n- [x] one"}
        onSave={onSave}
        onCancel={onCancel}
      />,
    );

    const textarea = screen.getByLabelText("Lesson notes") as HTMLTextAreaElement;
    expect(textarea.value).toBe("# Draft\n\n- [x] one");
    expect(screen.getByRole("heading", { name: "Draft" })).toBeTruthy();
    expect(screen.getByLabelText("Lesson notes preview")).toBeTruthy();
    expect((screen.getByRole("button", { name: "Save" }) as HTMLButtonElement).disabled).toBe(true);

    fireEvent.change(textarea, { target: { value: "| A |\n| - |\n| 1 |" } });
    expect(screen.getByRole("button", { name: "Save" })).toBeTruthy();
    fireEvent.click(screen.getByRole("button", { name: "Save" }));
    await waitFor(() => expect(onSave).toHaveBeenCalledWith("| A |\n| - |\n| 1 |"));
    expect(screen.getByRole("button", { name: "Save" }) as HTMLButtonElement).toBeTruthy();

    fireEvent.change(textarea, { target: { value: "changed again" } });
    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));
    expect(onCancel).toHaveBeenCalled();
    expect(textarea.value).toBe("| A |\n| - |\n| 1 |");
  });

  it("shows busy state and an error alert when saving fails", async () => {
    let rejectSave: (error: unknown) => void = () => undefined;
    const onSave = vi.fn(
      () =>
        new Promise<void>((_resolve, reject) => {
          rejectSave = reject;
        }),
    );
    render(<MarkdownEditor label="Notes" value="old" onSave={onSave} />);

    fireEvent.change(screen.getByLabelText("Notes"), { target: { value: "new" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    const busy = await screen.findByRole("button", { name: "Saving…" });
    expect(busy.getAttribute("aria-busy")).toBe("true");
    expect((busy as HTMLButtonElement).disabled).toBe(true);

    rejectSave(new ApiError(409, "Study save conflicted.", "STUDY_CONFLICT"));
    expect((await screen.findByRole("alert")).textContent).toContain("Study save conflicted.");
    expect(screen.getByRole("button", { name: "Save" })).toBeTruthy();
  });

  it("guards unsaved edits against leaving the page", () => {
    render(<MarkdownEditor label="Notes" value="saved" onSave={vi.fn()} />);

    fireEvent.change(screen.getByLabelText("Notes"), { target: { value: "unsaved" } });
    const event = new Event("beforeunload", { cancelable: true });
    window.dispatchEvent(event);
    expect(event.defaultPrevented).toBe(true);

    fireEvent.change(screen.getByLabelText("Notes"), { target: { value: "saved" } });
    const cleanEvent = new Event("beforeunload", { cancelable: true });
    window.dispatchEvent(cleanEvent);
    expect(cleanEvent.defaultPrevented).toBe(false);
  });
});

function glossaryEntry(
  id: string,
  term: string,
  aliases: string[] = [],
): GlossaryEntryView {
  return {
    id,
    term,
    aliases,
    definition: "A short definition for the term.",
    example: null,
    relatedTermIds: [],
    relatedCompetencies: [],
    relatedQuestions: [],
  };
}

describe("MarkdownView glossary explainers", () => {
  it("renders a real glossary term button for the first occurrence only", () => {
    const { container } = render(
      <GlossaryProvider entries={[glossaryEntry("idempotency", "Idempotency", ["idempotent"])]}>
        <MarkdownView markdown={"Use Idempotency today. Idempotency again and idempotent once."} />
      </GlossaryProvider>,
    );

    const buttons = container.querySelectorAll('button[data-glossary-term="idempotency"]');
    expect(buttons).toHaveLength(1);
    expect(buttons[0].tagName).toBe("BUTTON");
    expect(buttons[0].textContent).toBe("Idempotency");
    expect(buttons[0].getAttribute("type")).toBe("button");
    expect(container.querySelector("div[data-glossary-term]")).toBeNull();
    expect(container.querySelector("span[data-glossary-term]")).toBeNull();
    expect(container.textContent).toContain("Idempotency again and idempotent once.");
  });

  it("matches aliases case-insensitively and prefers the longest surface", () => {
    const { container } = render(
      <GlossaryProvider
        entries={[
          glossaryEntry("language-model", "language model"),
          glossaryEntry("model", "model", ["MODEL"]),
        ]}
      >
        <MarkdownView markdown={"A LANGUAGE MODEL beats a model."} />
      </GlossaryProvider>,
    );

    const buttons = [...container.querySelectorAll("button[data-glossary-term]")];
    expect(buttons.map((button) => [button.getAttribute("data-glossary-term"), button.textContent])).toEqual([
      ["language-model", "LANGUAGE MODEL"],
      ["model", "model"],
    ]);
  });

  it("skips headings, links, code, tables and raw HTML while matching prose, emphasis, lists and quotes", () => {
    const markdown = [
      "# alpha heading",
      "",
      "Normal alpha prose with **beta** and [alpha link](https://example.com).",
      "",
      "- alpha list item",
      "",
      "> alpha quote",
      "",
      "`alpha` inline",
      "",
      "```csharp",
      "var alpha = 1;",
      "```",
      "",
      "| alpha |",
      "| --- |",
      "| alpha |",
      "",
      "<script>alpha</script>",
    ].join("\n");
    const { container } = render(
      <GlossaryProvider entries={[glossaryEntry("alpha", "alpha", ["beta"])]}>
        <MarkdownView markdown={markdown} />
      </GlossaryProvider>,
    );

    const buttons = [...container.querySelectorAll("button[data-glossary-term]")];
    expect(buttons).toHaveLength(1);
    expect(buttons[0].closest("p")?.textContent).toContain("Normal alpha prose");
    expect(container.querySelector("h1 button")).toBeNull();
    expect(container.querySelector("a button")).toBeNull();
    expect(container.querySelector("pre button")).toBeNull();
    expect(container.querySelector("code button")).toBeNull();
    expect(container.querySelector("table button")).toBeNull();
    expect(container.querySelector("script")).toBeNull();
    expect(container.querySelector("h1")?.textContent).toBe("alpha heading");
    expect(container.querySelector("a")?.textContent).toBe("alpha link");
    expect(container.querySelector("table")?.textContent).toContain("alpha");
  });

  it("renders identically without a provider or with empty entries", () => {
    const markdown = "Plain alpha text stays unchanged.";
    const without = render(<MarkdownView markdown={markdown} />);
    const withoutHtml = without.container.innerHTML;
    without.unmount();

    const empty = render(
      <GlossaryProvider entries={[]}>
        <MarkdownView markdown={markdown} />
      </GlossaryProvider>,
    );

    expect(empty.container.innerHTML).toBe(withoutHtml);
    expect(empty.container.querySelector("button")).toBeNull();
    expect(empty.container.textContent).toContain(markdown);
  });
});

describe("MarkdownView paired code samples", () => {
  const paired = [
    "Intro paragraph.",
    "",
    "```csharp",
    'Console.WriteLine("hi");',
    "```",
    "",
    "```python",
    'print("hi")',
    "```",
    "",
    "Outro paragraph.",
  ].join("\n");

  it("keeps both samples open when no language is preferred", () => {
    const { container } = render(<MarkdownView markdown={paired} />);
    expect(container.querySelector("details")).toBeNull();
    expect(container.querySelector("[data-code-block='csharp']")).toBeTruthy();
    expect(container.querySelector("[data-code-block='python']")).toBeTruthy();
  });

  it("shows the C# sample open and the Python sample in a closed disclosure for a C# track", () => {
    const { container } = render(<MarkdownView markdown={paired} preferredSampleLanguage="csharp" />);
    const details = container.querySelectorAll("details");
    expect(details).toHaveLength(1);
    const disclosure = details[0];
    expect(disclosure.open).toBe(false);
    expect(disclosure.getAttribute("data-code-sample-alt")).toBe("python");
    expect(disclosure.querySelector("summary")?.textContent).toBe("Python version");
    expect(disclosure.querySelector("[data-code-block='python']")?.textContent).toBe('print("hi")');
    const open = container.querySelector("[data-code-block='csharp']") as HTMLElement;
    expect(open.closest("details")).toBeNull();
    expect(open.compareDocumentPosition(disclosure) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(screen.getByText("Intro paragraph.")).toBeTruthy();
    expect(screen.getByText("Outro paragraph.")).toBeTruthy();
  });

  it("puts the Python sample first and C# in a disclosure for a Python track", () => {
    const { container } = render(<MarkdownView markdown={paired} preferredSampleLanguage="python" />);
    const disclosure = container.querySelector("details") as HTMLDetailsElement;
    expect(disclosure.querySelector("summary")?.textContent).toBe("C# version");
    const open = container.querySelector("[data-code-block='python']") as HTMLElement;
    expect(open.closest("details")).toBeNull();
    expect(open.compareDocumentPosition(disclosure) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();

    fireEvent.click(disclosure.querySelector("summary") as HTMLElement);
    expect(disclosure.querySelector("[data-code-block='csharp']")?.textContent).toBe(
      'Console.WriteLine("hi");',
    );
  });

  const triple = `\`\`\`typescript\nconsole.log("hi");\n\`\`\`\n\n${paired.split("\n").slice(2, 9).join("\n")}`;

  it.each([
    ["typescript" as const, "typescript", ["C# version", "Python version"]],
    ["csharp" as const, "csharp", ["TypeScript version", "Python version"]],
    ["python" as const, "python", ["TypeScript version", "C# version"]],
  ])("opens only the %s sample of three", (preferred, open, closed) => {
    const { container } = render(
      <MarkdownView markdown={triple} preferredSampleLanguage={preferred} />,
    );
    expect([...container.querySelectorAll("summary")].map((item) => item.textContent)).toEqual(closed);
    const first = container.querySelector("[data-code-block]") as HTMLElement;
    expect(first.getAttribute("data-code-block")).toBe(open);
    expect(first.closest("details")).toBeNull();
  });

  it("opens C# for a TypeScript track when the answer has no TypeScript sample", () => {
    const { container } = render(
      <MarkdownView markdown={paired} preferredSampleLanguage="typescript" />,
    );
    expect(container.querySelector("summary")?.textContent).toBe("Python version");
    expect(container.querySelector("[data-code-block='csharp']")?.closest("details")).toBeNull();
  });

  it("leaves a lone sample and non-adjacent samples open", () => {
    const lone = "```csharp\nvar x = 1;\n```\n\nText between.\n\n```python\nx = 1\n```";
    const { container } = render(<MarkdownView markdown={lone} preferredSampleLanguage="csharp" />);
    expect(container.querySelector("details")).toBeNull();
    expect(container.querySelector("[data-code-block='python']")).toBeTruthy();
  });

  it("maps Career Profiles to their coding-track language", () => {
    expect(profileSampleLanguage("dotnet-backend-engineer")).toBe("csharp");
    expect(profileSampleLanguage("full-stack-product-engineer")).toBe("typescript");
    expect(profileSampleLanguage("data-scientist")).toBe("python");
    expect(profileSampleLanguage("engineering-manager")).toBeNull();
    expect(profileSampleLanguage("constructor")).toBeNull();
    expect(profileSampleLanguage(null)).toBeNull();
  });
});
