// @vitest-environment jsdom
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import { BANNED_WORDS, copyLine } from "@/lib/certificates/texts";
import type { CertificateView } from "@/lib/certificates/types";

import { CertificateActions } from "./certificate-actions";

const push = vi.fn();
const refresh = vi.fn();
vi.mock("next/navigation", () => ({ useRouter: () => ({ push, refresh }) }));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);
const writeText = vi.fn();
const print = vi.fn();

const certificate: CertificateView = {
  id: "c1",
  kind: "coding_track",
  careerProfileKey: "data-engineer",
  holderName: "Ada",
  code: "ABCD-EFGH-JKLM-NPQR",
  issuedAt: "2026-12-30T00:00:00Z",
  facts: {
    trackName: "Data Engineer",
    languages: ["python"],
    total: 8,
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
    passedAt: "2026-12-29T00:00:00Z",
  },
};

const show = (shown: CertificateView = certificate) =>
  render(<CertificateActions certificate={shown} />);
const press = (name: string) => fireEvent.click(screen.getByRole("button", { name }));

beforeEach(() => {
  apiFetchMock.mockReset();
  writeText.mockReset();
  push.mockReset();
  refresh.mockReset();
  print.mockReset();
  Object.defineProperty(navigator, "clipboard", { value: { writeText }, configurable: true });
  vi.stubGlobal("print", print);
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("CertificateActions", () => {
  it("prints with the browser", () => {
    show();
    press("Print or save as PDF");

    expect(print).toHaveBeenCalledOnce();
  });

  it("copies the line for a CV", async () => {
    writeText.mockResolvedValue(undefined);
    show();
    press("Copy a line for your CV");

    expect((await screen.findByRole("status")).textContent).toBe("Copied.");
    expect(writeText).toHaveBeenCalledWith(
      "Certificate of practice, Coding Lab, Data Engineer track (Python), AI Interview Coach, December 2026",
    );
  });

  it("shows the line when the copy fails", async () => {
    writeText.mockRejectedValue(new Error("denied"));
    show();
    press("Copy a line for your CV");

    expect((await screen.findByRole("alert")).textContent).toBe(
      "Couldn't copy. Copy this line yourself:",
    );
    expect(screen.getByText(copyLine(certificate))).toBeTruthy();
  });

  it("changes the name", async () => {
    apiFetchMock.mockResolvedValue(certificate as never);
    show();
    press("Change name");
    const input = screen.getByLabelText(
      "Your name, as you want it on the certificate.",
    ) as HTMLInputElement;

    expect(input.value).toBe("Ada");
    fireEvent.change(input, { target: { value: "Grace" } });
    press("Save name");

    await vi.waitFor(() => expect(refresh).toHaveBeenCalled());
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/certificates/c1/name", {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ holderName: "Grace" }),
    });
    expect(screen.queryByRole("textbox")).toBeNull();
  });

  it("deletes after a confirmation and opens Certificates on the profile", async () => {
    apiFetchMock.mockResolvedValue(undefined as never);
    show();
    press("Delete");

    expect(screen.getByRole("dialog").textContent).toContain(
      "This removes the certificate, your name on it and its code. Your Coding Lab results stay.",
    );
    expect(screen.getByRole("heading", { name: "Delete this certificate?" })).toBeTruthy();
    const buttons = screen.getAllByRole("button", { name: "Delete" });
    fireEvent.click(buttons[buttons.length - 1]);

    await vi.waitFor(() =>
      expect(push).toHaveBeenCalledWith("/certificates?profile=data-engineer"),
    );
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/certificates/c1", { method: "DELETE" });
  });

  it("copies the Knowledge Check line and deletes with its own text", async () => {
    writeText.mockResolvedValue(undefined);
    apiFetchMock.mockResolvedValue(undefined as never);
    show(knowledge);
    press("Copy a line for your CV");

    expect((await screen.findByRole("status")).textContent).toBe("Copied.");
    expect(writeText).toHaveBeenCalledWith(
      "Certificate of practice, Knowledge Check, Data Engineer, AI Interview Coach, December 2026",
    );

    press("Delete");
    expect(screen.getByRole("dialog").textContent).toContain(
      "This removes the certificate, your name on it and its code. Your Knowledge Check result stays.",
    );
    const buttons = screen.getAllByRole("button", { name: "Delete" });
    fireEvent.click(buttons[buttons.length - 1]);

    await vi.waitFor(() =>
      expect(push).toHaveBeenCalledWith("/certificates?profile=data-engineer"),
    );
    expect(apiFetchMock).toHaveBeenCalledWith("/api/v1/certificates/c2", { method: "DELETE" });
  });

  it("uses no banned word", () => {
    const { container } = show();
    const shown = (container.textContent ?? "").toLowerCase();

    for (const word of [...BANNED_WORDS, "score"]) expect(shown).not.toContain(word);
  });

  it("returns to Change name and says that the name was saved", async () => {
    apiFetchMock.mockResolvedValue(undefined as never);
    show();
    press("Change name");
    press("Save name");

    expect((await screen.findByRole("status")).textContent).toBe("Name saved.");
    expect(document.activeElement).toBe(screen.getByRole("button", { name: "Change name" }));
  });

  it("returns to Change name after Cancel", () => {
    show();
    press("Change name");
    press("Cancel");

    expect(document.activeElement).toBe(screen.getByRole("button", { name: "Change name" }));
  });

  it("leaves focus alone when the learner moved on during a slow save", async () => {
    let saved: () => void = () => {};
    apiFetchMock.mockReturnValue(new Promise<never>((resolve) => (saved = resolve as () => void)));
    show();
    press("Change name");
    press("Save name");
    const copy = screen.getByRole("button", { name: "Copy a line for your CV" });
    copy.focus();
    await act(async () => saved());

    expect(document.activeElement).toBe(copy);
  });
});
