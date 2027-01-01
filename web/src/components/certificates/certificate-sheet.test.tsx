// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import { BANNED_WORDS, certificateTitle, copyLine, datesText, languagesText } from "@/lib/certificates/texts";
import type { CertificateView } from "@/lib/certificates/types";
import { formatManilaDateTime } from "@/lib/dates";

import { CertificateSheet } from "./certificate-sheet";
import { HowEarned } from "./how-earned";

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

const knowledge: CertificateView = {
  id: "c2",
  kind: "knowledge_check",
  careerProfileKey: "data-engineer",
  holderName: "Ada",
  code: "ABCD-EFGH-JKLM-NPQR",
  issuedAt: "2026-12-30T00:00:00Z",
  facts: {
    profileName: "Data Engineer",
    questionCount: 30,
    correctCount: 26,
    // 20:00 UTC on 28 December is 29 December in Manila.
    passedAt: "2026-12-28T20:00:00Z",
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
      "How this is earned: see Certificates in the app.",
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

describe("CertificateSheet of a Knowledge Check", () => {
  it("states the result, the pass mark and the day", () => {
    const { container } = render(<CertificateSheet certificate={knowledge} />);
    const text = container.textContent ?? "";

    expect(screen.getByRole("heading", { level: 1 }).textContent).toBe("Certificate of practice");
    for (const part of [
      "Ada",
      "answered 26 of 30 multiple-choice questions correctly in the Data Engineer Knowledge Check.",
      "The pass mark is 24 of 30. Passed on Dec 29, 2026.",
      "Issued Dec 30, 2026 · Code ABCD-EFGH-JKLM-NPQR",
      boxText,
      "How this is earned: see Certificates in the app.",
    ]) {
      expect(text).toContain(part);
    }
    expect(text).not.toContain("coding challenges");
    expect(container.querySelector("strong")?.textContent).toBe("Data Engineer");
  });

  it("uses no banned word outside the box", () => {
    const { container } = render(<CertificateSheet certificate={knowledge} />);
    const shown = [container.textContent!.replace(boxText, ""), copyLine(knowledge)]
      .join(" ")
      .toLowerCase();

    for (const word of BANNED_WORDS) expect(shown).not.toContain(word);
  });

  it("has its own line for a CV and its own title", () => {
    expect(copyLine(knowledge)).toBe(
      "Certificate of practice, Knowledge Check, Data Engineer, AI Interview Coach, December 2026",
    );
    expect(certificateTitle(knowledge)).toBe(
      "Certificate of practice, Data Engineer Knowledge Check, Dec 30, 2026",
    );
  });
});

describe("HowEarned", () => {
  it("states the three rules of a Knowledge Check", () => {
    render(<HowEarned kind="knowledge_check" />);

    expect(screen.getAllByRole("listitem").map((item) => item.textContent)).toEqual([
      "Each attempt has 30 multiple-choice questions, with at least one for each competency of the Career Profile.",
      "You need 24 of 30 to pass.",
      "After a try that does not pass, you can try again 24 hours later.",
    ]);
  });
});

it("formats a Manila date with its time", () => {
  // Newer ICU data puts a narrow no-break space before PM.
  expect(formatManilaDateTime("2026-12-31T20:05:00Z").replace(/\s/g, " ")).toBe("Jan 1, 2027, 4:05 AM");
});
