import ReactMarkdown, { type UrlTransform } from "react-markdown";
import remarkGfm from "remark-gfm";

import { cn } from "@/lib/utils";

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

/** GFM Markdown with house tokens. Raw HTML is never rendered or injected. */
export function MarkdownView({
  markdown,
  className,
  size = "default",
}: {
  markdown: string;
  className?: string;
  size?: "default" | "lesson";
}) {
  const lesson = size === "lesson";

  return (
    <div
      data-markdown-view
      className={cn(
        "markdown-view min-w-0 [overflow-wrap:anywhere]",
        lesson
          ? "max-w-[68ch] text-[15px] leading-7 text-text-secondary sm:text-base"
          : "text-sm leading-relaxed text-text-secondary",
        "[&_p]:my-2 [&_p:first-child]:mt-0 [&_p:last-child]:mb-0",
        lesson
          ? "[&_h1]:mt-6 [&_h1]:mb-2.5 [&_h1]:font-heading [&_h1]:text-2xl [&_h1]:font-semibold [&_h1]:tracking-[-0.025em] [&_h1]:text-text-primary [&_h2]:mt-6 [&_h2]:mb-2.5 [&_h2]:font-heading [&_h2]:text-xl [&_h2]:font-semibold [&_h2]:tracking-[-0.02em] [&_h2]:text-text-primary [&_h3]:mt-5 [&_h3]:mb-2 [&_h3]:font-heading [&_h3]:text-lg [&_h3]:font-semibold [&_h3]:text-text-primary [&_h4]:mt-4 [&_h4]:mb-1.5 [&_h4]:font-semibold [&_h4]:text-text-primary"
          : "[&_h1]:mt-4 [&_h1]:mb-2 [&_h1]:font-heading [&_h1]:text-xl [&_h1]:font-semibold [&_h1]:tracking-[-0.025em] [&_h1]:text-text-primary [&_h2]:mt-4 [&_h2]:mb-2 [&_h2]:font-heading [&_h2]:text-lg [&_h2]:font-semibold [&_h2]:tracking-[-0.02em] [&_h2]:text-text-primary [&_h3]:mt-3 [&_h3]:mb-1.5 [&_h3]:font-heading [&_h3]:text-base [&_h3]:font-semibold [&_h3]:text-text-primary [&_h4]:mt-3 [&_h4]:mb-1 [&_h4]:font-semibold [&_h4]:text-text-primary",
        "[&_a]:font-medium [&_a]:text-primary [&_a]:underline [&_a]:underline-offset-2 hover:[&_a]:text-primary-hover",
        "[&_ul]:my-2 [&_ul]:list-disc [&_ul]:pl-5 [&_ol]:my-2 [&_ol]:list-decimal [&_ol]:pl-5 [&_li]:my-1",
        "[&_blockquote]:my-3 [&_blockquote]:border-l-2 [&_blockquote]:border-primary [&_blockquote]:pl-3 [&_blockquote]:text-text-secondary",
        "[&_code]:rounded [&_code]:bg-surface [&_code]:px-1 [&_code]:py-0.5 [&_code]:font-mono [&_code]:text-xs [&_code]:text-text-primary",
        lesson && "[&_code]:text-[0.85em]",
        "[&_pre]:my-3 [&_pre]:overflow-x-auto [&_pre]:rounded-field [&_pre]:border [&_pre]:border-border [&_pre]:bg-surface [&_pre]:p-3 [&_pre_code]:bg-transparent [&_pre_code]:p-0",
        "[&_table]:my-3 [&_table]:w-full [&_table]:min-w-[22rem] [&_table]:border-collapse [&_table]:text-xs [&_table]:[overflow-wrap:normal]",
        "[&_th]:border [&_th]:border-border [&_th]:bg-surface [&_th]:px-2 [&_th]:py-1.5 [&_th]:text-left [&_th]:font-semibold [&_th]:whitespace-nowrap [&_th]:text-text-primary",
        "[&_td]:border [&_td]:border-border [&_td]:px-2 [&_td]:py-1.5 [&_td]:align-top",
        "[&_hr]:my-4 [&_hr]:border-border",
        "[&_input[type=checkbox]]:mr-1 [&_input[type=checkbox]]:align-middle",
        className,
      )}
    >
      <ReactMarkdown
        remarkPlugins={[remarkGfm]}
        urlTransform={urlTransform}
        components={{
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
        }}
      >
        {markdown}
      </ReactMarkdown>
    </div>
  );
}
