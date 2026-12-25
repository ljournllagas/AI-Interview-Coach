"use client";

import { ChevronRight } from "lucide-react";
import { useMemo, useState, type ReactNode } from "react";
import ReactMarkdown, { type Components, type UrlTransform } from "react-markdown";
import remarkGfm from "remark-gfm";

import { GlossaryOpenContext, GlossaryTerm, type GlossaryOpenState } from "@/components/glossary/glossary-term";
import { useGlossaryEntries } from "@/components/glossary/glossary-provider";
import { remarkGlossaryTerms } from "@/lib/glossary/remark-glossary";
import type { GlossaryEntryView } from "@/lib/glossary/types";
import { cn } from "@/lib/utils";

import {
  altSampleProperty,
  remarkPairedCodeSamples,
  sampleLanguage,
  sampleLanguageLabels,
  type SampleLanguage,
} from "./code-samples";
import { MermaidDiagram } from "./mermaid-diagram";

const allowedSchemes = /^(https?:|mailto:)/i;

function safeUrl(url: string): string {
  const value = url.trim();
  if (!value || value.startsWith("//")) return "";

  const compact = value.replace(/[\u0000-\u0020\u007f]+/g, "").toLowerCase();
  if (/^(javascript|vbscript|data|file):/.test(compact)) return "";

  const scheme = value.match(/^([a-z][a-z0-9+.-]*):/i);
  if (scheme) {
    return allowedSchemes.test(`${scheme[1]}:`) ? value : "";
  }

  return value;
}

const urlTransform: UrlTransform = (url) => safeUrl(url);

function glossaryEntryFor(
  node: unknown,
  props: Record<string, unknown>,
  entriesById: ReadonlyMap<string, GlossaryEntryView>,
): GlossaryEntryView | undefined {
  const properties =
    typeof node === "object" && node !== null && "properties" in node
      ? (node as { properties?: Record<string, unknown> }).properties
      : undefined;
  const id = properties?.["data-glossary-term"] ?? props["data-glossary-term"];
  return typeof id === "string" ? entriesById.get(id) : undefined;
}

function codeLanguage(className: string | undefined): string {
  const match = /(?:^|\s)language-([\w-]+)/.exec(className ?? "");
  return match ? match[1].toLowerCase() : "";
}

function CodeBlock({ code, language }: { code: string; language: string }) {
  if (language === "mermaid") {
    return (
      <div data-code-block="mermaid" className="my-3">
        <MermaidDiagram code={code} />
      </div>
    );
  }
  return (
    // Focusable so the keyboard can scroll a long line sideways.
    <pre
      data-code-block={language || "text"}
      tabIndex={0}
      className="outline-none focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)]"
    >
      <code className={language ? `language-${language}` : undefined}>{code}</code>
    </pre>
  );
}

/** The off-track sample of a C#/Python pair, closed until the learner asks for it. */
function AltCodeSample({ code, language }: { code: string; language: SampleLanguage }) {
  return (
    <details
      data-code-sample-alt={language}
      className="group/sample my-3 rounded-field border border-border px-3 [&_pre]:mt-1 [&_pre]:mb-3"
    >
      <summary className="flex min-h-11 cursor-pointer list-none items-center gap-1.5 text-sm font-medium text-primary outline-none hover:underline focus-visible:ring-2 focus-visible:ring-[var(--color-focus-ring)] focus-visible:ring-offset-2 focus-visible:ring-offset-background">
        <ChevronRight
          aria-hidden
          className="size-4 shrink-0 transition-transform group-open/sample:rotate-90"
        />
        {`${sampleLanguageLabels[language]} version`}
      </summary>
      <CodeBlock code={code} language={language} />
    </details>
  );
}

function altSampleOf(node: unknown): SampleLanguage | null {
  const properties =
    typeof node === "object" && node !== null && "properties" in node
      ? (node as { properties?: Record<string, unknown> }).properties
      : undefined;
  return sampleLanguage(properties?.[altSampleProperty]);
}

/** Shift lesson prose headings to H4+ so they nest under the lesson title. */
function shiftedHeadings(offset: number): Components {
  const make = (level: number) => {
    const Tag = `h${Math.min(6, Math.max(4, level + offset))}` as
      | "h4"
      | "h5"
      | "h6";
    function Heading({ children }: { children?: ReactNode }) {
      return <Tag>{children}</Tag>;
    }
    return Heading;
  };

  return { h1: make(1), h2: make(2), h3: make(3), h4: make(4), h5: make(5), h6: make(6) };
}

/** GFM Markdown with house tokens. Raw HTML is never rendered or injected. */
export function MarkdownView({
  markdown,
  className,
  size = "default",
  headingOffset = 0,
  preferredSampleLanguage = null,
}: {
  markdown: string;
  className?: string;
  size?: "default" | "lesson";
  /** Added to each markdown heading level (clamped to h6). */
  headingOffset?: number;
  /**
   * The learner's code-sample language. In each adjacent C#/Python pair this sample shows
   * first and the other sits in a closed disclosure. Null or omitted keeps both open.
   */
  preferredSampleLanguage?: SampleLanguage | null;
}) {
  const lesson = size === "lesson";
  const entries = useGlossaryEntries();
  const [openState, setOpenState] = useState<GlossaryOpenState>(null);
  const remarkPlugins = useMemo(
    () => [
      remarkGfm,
      ...(entries.length > 0 ? [remarkGlossaryTerms(entries)] : []),
      ...(preferredSampleLanguage ? [remarkPairedCodeSamples(preferredSampleLanguage)] : []),
    ],
    [entries, preferredSampleLanguage],
  );
  const components = useMemo<Components>(() => {
    const entriesById = new Map(entries.map((entry) => [entry.id, entry]));
    return {
      ...(headingOffset !== 0 ? shiftedHeadings(headingOffset) : {}),
      span({ node, children, ...props }) {
        const entry = glossaryEntryFor(node, props as Record<string, unknown>, entriesById);
        if (entry) {
          return <GlossaryTerm entry={entry}>{children}</GlossaryTerm>;
        }
        return <span {...props}>{children}</span>;
      },
      pre({ children }) {
        return <>{children}</>;
      },
      code({ node, className, children }) {
        const raw = String(children ?? "");
        const text = raw.replace(/\n$/, "");
        const language = codeLanguage(className);
        const alt = altSampleOf(node);
        if (alt) {
          return <AltCodeSample code={text} language={alt} />;
        }
        if (language || raw.includes("\n")) {
          return <CodeBlock code={text} language={language} />;
        }
        return <code className={className}>{children}</code>;
      },
      table({ children }) {
        return (
          <div className="my-3 max-w-full overflow-x-auto rounded-field border border-border">
            <table className="m-0 w-full border-collapse text-xs [overflow-wrap:normal]">
              {children}
            </table>
          </div>
        );
      },
      a({ href, children, title }) {
        if (!href) {
          return <span>{children}</span>;
        }

        const external = /^https?:\/\//i.test(href);
        return (
          <a
            href={href}
            title={title}
            target={external ? "_blank" : undefined}
            rel={external ? "noopener noreferrer" : undefined}
          >
            {children}
          </a>
        );
      },
    };
  }, [entries, headingOffset]);
  const openContext = useMemo(() => ({ openState, setOpenState }), [openState]);

  return (
    <div
      data-markdown-view
      className={cn(
        "markdown-view min-w-0 [overflow-wrap:anywhere]",
        lesson
          ? "max-w-[68ch] text-[15px] leading-7 text-text-secondary sm:text-base"
          : "text-sm leading-relaxed text-text-secondary",
        "[&_p]:my-2 [&_p:first-child]:mt-0 [&_p:last-child]:mb-0 [&_:is(p,li)]:max-w-[60ch]",
        lesson
          ? "[&_h1]:mt-6 [&_h1]:mb-2.5 [&_h1]:font-heading [&_h1]:text-2xl [&_h1]:font-semibold [&_h1]:tracking-[-0.025em] [&_h1]:text-text-primary [&_h2]:mt-6 [&_h2]:mb-2.5 [&_h2]:font-heading [&_h2]:text-xl [&_h2]:font-semibold [&_h2]:tracking-[-0.02em] [&_h2]:text-text-primary [&_h3]:mt-5 [&_h3]:mb-2 [&_h3]:font-heading [&_h3]:text-lg [&_h3]:font-semibold [&_h3]:text-text-primary [&_h4]:mt-6 [&_h4]:mb-2.5 [&_h4]:font-heading [&_h4]:text-lg [&_h4]:font-semibold [&_h4]:tracking-[-0.02em] [&_h4]:text-text-primary sm:[&_h4]:text-xl [&_h5]:mt-4 [&_h5]:mb-1.5 [&_h5]:font-heading [&_h5]:text-base [&_h5]:font-semibold [&_h5]:text-text-primary [&_h6]:mt-3 [&_h6]:mb-1 [&_h6]:text-sm [&_h6]:font-semibold [&_h6]:text-text-primary"
          : "[&_h1]:mt-4 [&_h1]:mb-2 [&_h1]:font-heading [&_h1]:text-xl [&_h1]:font-semibold [&_h1]:tracking-[-0.025em] [&_h1]:text-text-primary [&_h2]:mt-4 [&_h2]:mb-2 [&_h2]:font-heading [&_h2]:text-lg [&_h2]:font-semibold [&_h2]:tracking-[-0.02em] [&_h2]:text-text-primary [&_h3]:mt-3 [&_h3]:mb-1.5 [&_h3]:font-heading [&_h3]:text-base [&_h3]:font-semibold [&_h3]:text-text-primary [&_h4]:mt-3 [&_h4]:mb-1 [&_h4]:font-semibold [&_h4]:text-text-primary",
        "[&_a]:font-medium [&_a]:text-primary [&_a]:underline [&_a]:underline-offset-2 hover:[&_a]:text-primary-hover",
        "[&_ul]:my-2 [&_ul]:list-disc [&_ul]:pl-5 [&_ol]:my-2 [&_ol]:list-decimal [&_ol]:pl-5 [&_li]:my-1",
        "[&_blockquote]:my-3 [&_blockquote]:border-l-2 [&_blockquote]:border-primary [&_blockquote]:pl-3 [&_blockquote]:text-text-secondary",
        "[&_code]:rounded [&_code]:bg-surface [&_code]:px-1 [&_code]:py-0.5 [&_code]:font-mono [&_code]:text-xs [&_code]:text-text-primary",
        lesson && "[&_code]:text-[max(0.85em,12px)]",
        "[&_pre]:my-3 [&_pre]:overflow-x-auto [&_pre]:rounded-field [&_pre]:border [&_pre]:border-border [&_pre]:bg-surface [&_pre]:p-3 [&_pre_code]:bg-transparent [&_pre_code]:p-0",
        "[&_table]:my-3 [&_table]:w-full [&_table]:min-w-[22rem] [&_table]:border-collapse [&_table]:text-xs [&_table]:[overflow-wrap:normal]",
        "[&_th]:border [&_th]:border-border [&_th]:bg-surface [&_th]:px-2 [&_th]:py-1.5 [&_th]:text-left [&_th]:font-semibold [&_th]:whitespace-nowrap [&_th]:text-text-primary",
        "[&_td]:border [&_td]:border-border [&_td]:px-2 [&_td]:py-1.5 [&_td]:align-top",
        "[&_hr]:my-4 [&_hr]:border-border",
        "[&_input[type=checkbox]]:mr-1 [&_input[type=checkbox]]:align-middle",
        className,
      )}
    >
      <GlossaryOpenContext.Provider value={openContext}>
      <ReactMarkdown
        remarkPlugins={remarkPlugins}
        urlTransform={urlTransform}
        components={components}
      >
        {markdown}
      </ReactMarkdown>
      </GlossaryOpenContext.Provider>
    </div>
  );
}
