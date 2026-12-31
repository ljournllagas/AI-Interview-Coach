// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import { BANNED_WORDS, copyLine, datesText, languagesText } from "@/lib/certificates/texts";
import type { CertificateView } from "@/lib/certificates/types";

import { CertificateSheet } from "./certificate-sheet";

const certificate: CertificateView = {
  id: "c1",
  kind: "coding_track",
  careerProfileKey: "dotnet-backend-engineer",
  holderName: "J.R. Smith",
  code: "ABCD-EFGH-JKLM-NPQR",
  issuedAt: "2026-12-30T20:00:00Z",
  facts: {
    trackName: ".NET Backend Engineer",
    languages: ["csharp"],
    total: 9,
    ownPassed: 7,
    firstPassAt: "2026-12-01T00:00:00Z",
    lastPassAt: "2026-12-30T00:00:00Z",
  },
};

afterEach(cleanup);

const boxText =
  "This is not a professional certification, and no company or school stands behind it. Nobody checked who did the work or if they had help. It does not predict a job offer.";

describe("CertificateSheet", () => {
  it("shows every part as text, with the heading as h1", () => {
    const { container } = render(<CertificateSheet certificate={certificate} />);
    const text = container.textContent ?? "";

    expect(screen.getByRole("heading", { level: 1 }).textContent).toBe("Certificate of practice");
    for (const part of [
      "AI Interview Coach",
      "This records that",
      "J.R. Smith",
      "passed all 9 coding challenges of the .NET Backend Engineer track in C#.",
      "7 of 9 solved before opening the solution.",
      "Each solution passed all hidden tests on the app's server.",
      "Between Dec 1, 2026 and Dec 30, 2026.",
      // 20:00 UTC on 30 December is 31 December in Manila.
      "Issued Dec 31, 2026 · Code ABCD-EFGH-JKLM-NPQR",
      "What this does not say",
      boxText,
      "How this is earned: see Progress in the app.",
    ]) {
      expect(text).toContain(part);
    }
  });

  it("uses no banned word and shows no score outside the box", () => {
    const { container } = render(<CertificateSheet certificate={certificate} />);
    const shown = [container.textContent!.replace(boxText, ""), copyLine(certificate)]
      .join(" ")
      .toLowerCase();

    for (const word of [...BANNED_WORDS, "score"]) expect(shown).not.toContain(word);
  });

  // The global print styles hide these elements.
  it("uses no header, aside or nav element", () => {
    const { container } = render(<CertificateSheet certificate={certificate} />);

    expect(container.querySelector("header, aside, nav")).toBeNull();
  });

  it("says On for two passes on one day", () => {
    expect(
      datesText({ ...certificate.facts, lastPassAt: "2026-12-01T05:00:00Z" }),
    ).toBe("On Dec 1, 2026.");
  });

  it("joins two languages", () => {
    expect(languagesText(["csharp", "python"])).toBe("C# and Python");
  });

  it("builds the line for a CV with the month in Manila", () => {
    expect(copyLine({ ...certificate, issuedAt: "2026-12-31T20:00:00Z" })).toBe(
      "Certificate of practice, Coding Lab, .NET Backend Engineer track (C#), AI Interview Coach, January 2027",
    );
  });
});
