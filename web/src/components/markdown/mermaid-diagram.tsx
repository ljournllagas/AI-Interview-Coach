"use client";

import { ChevronRight } from "lucide-react";
import { useEffect, useId, useMemo, useState } from "react";

import { describeMermaid, diagramAccessibleName, type DiagramText } from "./mermaid-text";

export const unsafeSource = /%%\{|^\s*(click|style|classDef|linkStyle)\s|<script|onerror\s*=|javascript:/im;

function sanitizeSvg(svg: string): string | null {
  if (typeof DOMParser === "undefined" || typeof XMLSerializer === "undefined") return null;
  const parsed = new DOMParser().parseFromString(svg, "image/svg+xml");
  if (parsed.querySelector("parsererror") || parsed.documentElement.tagName.toLowerCase() !== "svg") {
    return null;
  }
  for (const element of [...parsed.querySelectorAll("script, style, foreignObject, iframe, object, embed")]) {
    element.remove();
  }
  for (const element of [...parsed.querySelectorAll("*")]) {
    for (const attribute of [...element.attributes]) {
      const name = attribute.name.toLowerCase();
      if (name.startsWith("on")) element.removeAttribute(attribute.name);
      if (
        (name === "href" || name === "xlink:href") &&
        !attribute.value.trim().startsWith("#")
      ) {
        element.removeAttribute(attribute.name);
      }
    }
  }
  // The wrapper carries the name and the text version follows it, so the drawing itself is hidden.
  parsed.documentElement.setAttribute("aria-hidden", "true");
  return new XMLSerializer().serializeToString(parsed.documentElement);
}

let mermaidLoader: Promise<(typeof import("mermaid"))["default"]> | null = null;

export async function loadMermaid() {
  if (!mermaidLoader) {
    mermaidLoader = import("mermaid").then((module) => {
      const mermaid = module.default;
      mermaid.initialize({
        startOnLoad: false,
        securityLevel: "strict",
        theme: "neutral",
        sequence: { useMaxWidth: true },
      });
      return mermaid;
    });
  }
  return mermaidLoader;
}

function Arrow() {
  return (
    <>
      <span aria-hidden="true"> → </span>
      <span className="sr-only"> to </span>
    </>
  );
}

/** The closed "Diagram as text" disclosure: steps and connections, or the source when unreadable. */
function DiagramAsText({ text, code }: { text: DiagramText; code: string }) {
  return (
    <details
      data-mermaid-text="true"
      className="group/diagram mt-2 rounded-field border border-border px-3 text-sm"
    >
      <summary className="flex min-h-11 cursor-pointer list-none items-center gap-1.5 font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
        <ChevronRight
          aria-hidden
          className="size-4 shrink-0 transition-transform group-open/diagram:rotate-90"
        />
        Diagram as text
      </summary>
      <div className="pb-3">
        {text.description && <p className="text-text-secondary">{text.description}</p>}
        {text.kind === "flowchart" && (
          <>
            <p className="font-medium text-text-primary">Steps</p>
            <ol>
              {text.nodes.map((node, index) => (
                <li key={`${index}-${node}`}>{node}</li>
              ))}
            </ol>
            {text.edges.length > 0 && (
              <>
                <p className="font-medium text-text-primary">Connections</p>
                <ul>
                  {text.edges.map((edge, index) => (
                    <li key={`${index}-${edge.from}-${edge.to}`}>
                      {edge.from}
                      <Arrow />
                      {edge.to}
                      {edge.label && <span className="text-text-muted">{` (${edge.label})`}</span>}
                    </li>
                  ))}
                </ul>
              </>
            )}
          </>
        )}
        {text.kind === "sequence" && (
          <>
            <p className="font-medium text-text-primary">Participants</p>
            <ul>
              {text.participants.map((participant, index) => (
                <li key={`${index}-${participant}`}>{participant}</li>
              ))}
            </ul>
            {text.messages.length > 0 && (
              <>
                <p className="font-medium text-text-primary">Messages in order</p>
                <ol>
                  {text.messages.map((message, index) => (
                    <li key={`${index}-${message.from}-${message.to}`}>
                      {message.from}
                      <Arrow />
                      {`${message.to}: ${message.text}`}
                    </li>
                  ))}
                </ol>
              </>
            )}
          </>
        )}
        {text.kind === "source" && (
          <figure className="m-0">
            <figcaption className="font-medium text-text-primary">Diagram source</figcaption>
            <pre>
              <code>{code}</code>
            </pre>
          </figure>
        )}
      </div>
    </details>
  );
}

/**
 * Renders a Mermaid source block to SVG on the client. Unsafe or invalid
 * diagrams fall back to a plain code block so no raw HTML or links reach the DOM.
 * The drawing is named from its accTitle or labels, with a closed text version below it.
 */
export function MermaidDiagram({ code }: { code: string }) {
  const reactId = useId();
  const [svg, setSvg] = useState<string | null>(null);
  const [failed, setFailed] = useState(false);
  const text = useMemo(() => describeMermaid(code), [code]);
  const descriptionId = `${reactId}-description`;

  useEffect(() => {
    let cancelled = false;
    if (unsafeSource.test(code)) {
      // eslint-disable-next-line react-hooks/set-state-in-effect -- reject unsafe input before rendering.
      setFailed(true);
      return;
    }
    setFailed(false);
    setSvg(null);
    const id = `mermaid-${reactId.replace(/[^a-zA-Z0-9_-]/g, "")}`;
    void loadMermaid()
      .then((mermaid) => mermaid.render(id, code))
      .then((result) => {
        if (cancelled) return;
        const clean = sanitizeSvg(result.svg);
        if (clean) setSvg(clean);
        else setFailed(true);
      })
      .catch(() => {
        if (!cancelled) setFailed(true);
      });
    return () => {
      cancelled = true;
    };
  }, [code, reactId]);

  if (failed) {
    return (
      <pre data-mermaid-fallback="true" className="mermaid-fallback">
        <code>{code}</code>
      </pre>
    );
  }
  if (!svg) {
    return (
      <pre data-mermaid-pending="true" aria-busy="true">
        <code>{code}</code>
      </pre>
    );
  }
  return (
    <div data-mermaid-figure="true" className="my-3">
      <div
        data-mermaid-diagram="true"
        role="img"
        aria-label={diagramAccessibleName(text)}
        aria-describedby={text.description ? descriptionId : undefined}
        className="max-w-full overflow-x-auto rounded-field border border-border bg-background/60 p-3 [&_svg]:mx-auto [&_svg]:h-auto [&_svg]:max-w-full"
        // The SVG is generated by Mermaid in strict mode and sanitized before insertion.
        dangerouslySetInnerHTML={{ __html: svg }}
      />
      {text.description && (
        <span id={descriptionId} className="sr-only">
          {text.description}
        </span>
      )}
      <DiagramAsText text={text} code={code} />
    </div>
  );
}
