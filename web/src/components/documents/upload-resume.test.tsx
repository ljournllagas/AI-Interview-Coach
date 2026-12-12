// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";

import { UploadResume } from "./upload-resume";

const push = vi.fn();

vi.mock("next/navigation", () => ({ useRouter: () => ({ push, refresh: vi.fn() }) }));
vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn(), invalidateBootstrap: vi.fn() }));

const apiFetchMock = vi.mocked(apiFetch);
const fetchMock = vi.fn();

const intent = {
  uploadId: "upload-token",
  uploadUrl: "https://r2.example/incoming/upload-1",
  requiredHeaders: { "Content-Type": "application/pdf" },
  expiresAt: "2026-12-12T00:10:00Z",
};

function pdfFile(name = "cv.pdf") {
  return new File(["%PDF-1.7"], name, { type: "application/pdf" });
}

function input() {
  return screen.getByLabelText("Upload resume") as HTMLInputElement;
}

beforeEach(() => {
  apiFetchMock.mockReset();
  fetchMock.mockReset();
  push.mockReset();
  vi.stubGlobal("fetch", fetchMock);
  vi.stubGlobal("crypto", {
    subtle: { digest: vi.fn().mockResolvedValue(new Uint8Array(32).buffer) },
  });
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

describe("UploadResume", () => {
  it("uploads_with_intent_put_complete_sequence_and_navigates", async () => {
    apiFetchMock.mockResolvedValueOnce(intent).mockResolvedValueOnce({ id: "resume-1" });
    fetchMock.mockResolvedValue({ ok: true });

    render(<UploadResume label="Upload resume" />);
    const file = pdfFile();
    fireEvent.change(input(), { target: { files: [file] } });

    await waitFor(() => expect(push).toHaveBeenCalledWith("/resumes/resume-1"));

    expect(apiFetchMock.mock.calls[0]?.[0]).toBe("/api/v1/resumes/upload-intents");
    expect(apiFetchMock.mock.calls[0]?.[1]).toEqual(
      expect.objectContaining({
        method: "POST",
        body: JSON.stringify({
          fileName: "cv.pdf",
          contentType: "application/pdf",
          sizeBytes: file.size,
          sha256: "0".repeat(64),
        }),
      }),
    );
    expect(fetchMock).toHaveBeenCalledWith(
      intent.uploadUrl,
      expect.objectContaining({
        method: "PUT",
        headers: intent.requiredHeaders,
        body: file,
      }),
    );
    expect(apiFetchMock.mock.calls[1]?.[0]).toBe("/api/v1/resumes/complete-upload");
    expect(apiFetchMock.mock.calls[1]?.[1]).toEqual(
      expect.objectContaining({ body: JSON.stringify({ uploadId: "upload-token" }) }),
    );

    const intentOrder = apiFetchMock.mock.invocationCallOrder[0];
    const putOrder = fetchMock.mock.invocationCallOrder[0];
    const completeOrder = apiFetchMock.mock.invocationCallOrder[1];
    expect(intentOrder).toBeLessThan(putOrder);
    expect(putOrder).toBeLessThan(completeOrder);
  });

  it("rejects_wrong_type_client_side_without_requests", async () => {
    render(<UploadResume label="Upload resume" />);
    fireEvent.change(input(), {
      target: { files: [new File(["text"], "notes.txt", { type: "text/plain" })] },
    });

    expect(await screen.findByText("Upload a PDF or DOCX file.")).toBeTruthy();
    expect(apiFetchMock).not.toHaveBeenCalled();
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("rejects_over_5MB_client_side_without_requests", async () => {
    render(<UploadResume label="Upload resume" />);
    const file = pdfFile();
    Object.defineProperty(file, "size", { value: 5_242_881 });
    fireEvent.change(input(), { target: { files: [file] } });

    expect(await screen.findByText("Files can be at most 5 MB.")).toBeTruthy();
    expect(apiFetchMock).not.toHaveBeenCalled();
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("failed_put_shows_upload_failed", async () => {
    apiFetchMock.mockResolvedValueOnce(intent);
    fetchMock.mockResolvedValue({ ok: false, status: 500 });

    render(<UploadResume label="Upload resume" />);
    fireEvent.change(input(), { target: { files: [pdfFile()] } });

    expect(await screen.findByText("Upload failed. Try again.")).toBeTruthy();
    expect(apiFetchMock).toHaveBeenCalledTimes(1);
    expect(push).not.toHaveBeenCalled();
    expect(input().value).toBe("");
  });

  it("upload_input_disabled_while_busy", async () => {
    apiFetchMock.mockImplementation(() => new Promise<never>(() => {}));

    render(<UploadResume label="Upload resume" />);
    fireEvent.change(input(), { target: { files: [pdfFile()] } });

    await waitFor(() => expect(input().disabled).toBe(true));
  });

  it("passes_resumeId_for_new_version", async () => {
    apiFetchMock.mockResolvedValueOnce(intent).mockResolvedValueOnce({ id: "resume-1" });
    fetchMock.mockResolvedValue({ ok: true });

    render(<UploadResume label="Upload new version" resumeId="resume-1" />);
    fireEvent.change(screen.getByLabelText("Upload new version"), {
      target: { files: [pdfFile()] },
    });

    await waitFor(() => expect(push).toHaveBeenCalledWith("/resumes/resume-1"));
    expect(JSON.parse(String(apiFetchMock.mock.calls[0]?.[1]?.body))).toEqual(
      expect.objectContaining({ resumeId: "resume-1" }),
    );
  });
});
