import type { ReactNode } from "react";

export const inlineCodeClassName =
  "rounded bg-surface px-1 py-0.5 font-mono text-xs text-text-primary";

export const inlineCodeHeadingClassName =
  "rounded bg-surface px-1 py-0.5 font-mono text-[0.9em] text-text-primary";

/** Removes backtick delimiters where only plain text is possible. */
export function stripInlineCodeDelimiters(text: string): string {
  return text.replace(/`/g, "");
}

/** Renders single-backtick spans as inline code without running glossary linking. */
export function renderInlineCode(
  text: string,
  codeClassName: string = inlineCodeClassName,
): ReactNode {
  return text.split("`").map((part, index) =>
    index % 2 === 1 && part.length > 0 ? (
      <code key={index} className={codeClassName}>
        {part}
      </code>
    ) : (
      part
    ),
  );
}
