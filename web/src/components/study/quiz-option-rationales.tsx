import { renderInlineCode } from "@/lib/glossary/inline-code";

export function QuizOptionRationales({
  selected,
  correct,
}: {
  selected?: string | null;
  correct?: string | null;
}) {
  const selectedText = typeof selected === "string" ? selected.trim() : "";
  const correctText = typeof correct === "string" ? correct.trim() : "";
  if (selectedText === "" && correctText === "") return null;

  return (
    <>
      {selectedText !== "" && (
        <p className="text-sm leading-relaxed text-text-secondary">
          Why your answer is not right: {renderInlineCode(selectedText)}
        </p>
      )}
      {correctText !== "" && (
        <p className="text-sm leading-relaxed text-text-secondary">
          Why the correct answer is right: {renderInlineCode(correctText)}
        </p>
      )}
    </>
  );
}
