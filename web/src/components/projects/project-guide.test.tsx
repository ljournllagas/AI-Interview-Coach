// @vitest-environment jsdom
import { readFileSync } from "node:fs";
import { resolve } from "node:path";

import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { apiFetch } from "@/lib/api/client";
import type { Project, ProjectProgress } from "@/lib/projects/types";

import { ProjectGuide } from "./project-guide";

vi.mock("@/lib/api/client", () => ({ apiFetch: vi.fn() }));
const refresh = vi.fn();
vi.mock("next/navigation", () => ({ useRouter: () => ({ refresh }) }));

const apiFetchMock = vi.mocked(apiFetch);

const project = JSON.parse(
  readFileSync(resolve(process.cwd(), "../content/projects/dotnet-backend-engineer.json"), "utf8").replace(
    /^\uFEFF/,
    "",
  ),
) as Project;

const allIds = project.steps.flatMap((step) => step.checks.map((check) => check.id));
const checksOf = (stepId: string) =>
  project.steps.find((step) => step.id === stepId)!.checks.map((check) => check.id);

const names = Object.fromEntries(
  project.steps
    .flatMap((step) => [...step.readFirst, ...(step.readAfter ? [step.readAfter] : [])])
    .map((link) => [link.competencyKey, `Name of ${link.competencyKey}`]),
);

function renderGuide(progress: Partial<ProjectProgress> = {}, competencyNames: Record<string, string> | null = names) {
  return render(
    <ProjectGuide
      profileKey="dotnet-backend-engineer"
      accountKey={null}
      progress={{ project, doneIds: [], answers: {}, ...progress }}
      competencyNames={competencyNames}
    />,
  );
}

const stepOf = (summary: string) => screen.getByText(summary).closest("details")!;
const firstCheck = () => screen.getByRole("checkbox", { name: "GET /health answers 200" }) as HTMLInputElement;

beforeEach(() => {
  refresh.mockReset();
  apiFetchMock.mockReset();
  apiFetchMock.mockResolvedValue({});
});

afterEach(cleanup);

describe("ProjectGuide", () => {
  it("keeps unsaved notes for the account that it is given", () => {
    const view = (
      <ProjectGuide
        profileKey="dotnet-backend-engineer"
        accountKey="account-a"
        progress={{ project, doneIds: checksOf("s5"), answers: {} }}
        competencyNames={null}
      />
    );
    const box = () => screen.getAllByRole("textbox")[0] as HTMLTextAreaElement;
    render(view);
    fireEvent.change(box(), { target: { value: "Kept." } });
    cleanup();

    render(view);

    expect(box().value).toBe("Kept.");
    sessionStorage.clear();
  });

  it("drops the cached page after a saved tick, not after a failed one", async () => {
    apiFetchMock.mockRejectedValueOnce(new Error("network"));
    renderGuide();
    fireEvent.click(firstCheck());
    await waitFor(() => expect(screen.getByRole("alert")).toBeTruthy());
    expect(refresh).not.toHaveBeenCalled();

    fireEvent.click(firstCheck());

    await waitFor(() => expect(refresh).toHaveBeenCalledTimes(1));
  });

  it("does not say Saved next to the error of another tick of the step", async () => {
    apiFetchMock.mockRejectedValueOnce(new Error("network"));
    renderGuide();
    const [one, two] = screen.getAllByRole("checkbox");

    fireEvent.click(one);
    fireEvent.click(two);

    await waitFor(() => expect(refresh).toHaveBeenCalled());
    expect(screen.getByRole("alert")).toBeTruthy();
    expect(screen.queryByText("Saved")).toBeNull();
  });

  it("shows the title, the two lines, the story, the five rules, the tools and the eight steps", () => {
    renderGuide();

    expect(screen.getByRole("heading", { level: 1, name: "Build a loan desk API" })).toBeTruthy();
    expect(screen.getByText("You build it on your own computer and keep it in your own GitHub. This page keeps your place.")).toBeTruthy();
    expect(screen.getByText("The app does not look at your code. You tick what is done.")).toBeTruthy();
    expect(screen.getByText(project.story)).toBeTruthy();
    expect(screen.getByRole("list", { name: "Rules" }).children).toHaveLength(5);
    expect(screen.getByText(project.tools)).toBeTruthy();
    expect(screen.getByText(project.aiNote)).toBeTruthy();
    expect(screen.getByText("Step 1 · An empty API that runs · 0 of 3")).toBeTruthy();
    expect(screen.getAllByRole("heading", { level: 2 }).filter((heading) => heading.textContent!.startsWith("Step "))).toHaveLength(8);
    expect(screen.getByText(project.steps[0].safety!)).toBeTruthy();
  });

  it("opens only the first step that is not done", () => {
    renderGuide({ doneIds: checksOf("s1") });

    const open = [...document.querySelectorAll("details[open]")];
    expect(open).toHaveLength(1);
    expect(open[0].textContent).toContain(project.steps[1].title);
    expect(screen.getByText("Step 1 · An empty API that runs · Done")).toBeTruthy();
  });

  it("saves a tick, says so, and keeps the step open", async () => {
    renderGuide();

    fireEvent.click(firstCheck());

    await waitFor(() => expect(screen.getByText("Saved")).toBeTruthy());
    expect(apiFetchMock).toHaveBeenCalledWith(
      "/api/v1/projects/dotnet-loan-desk/checks/s1-1",
      expect.objectContaining({ method: "PUT", body: JSON.stringify({ done: true }) }),
    );
    expect(screen.getByText("Saved").closest('[role="status"]')).toBeTruthy();
    expect(screen.getByText("Step 1 · An empty API that runs · 1 of 3")).toBeTruthy();
    expect(stepOf("Step 1 · An empty API that runs · 1 of 3").open).toBe(true);
  });

  it("ignores a second press while a save runs and keeps the focus", async () => {
    let finish = () => {};
    apiFetchMock.mockReturnValue(new Promise((done) => (finish = () => done({}))));
    renderGuide();
    const box = firstCheck();
    box.focus();

    fireEvent.click(box);
    expect(box.getAttribute("aria-disabled")).toBe("true");
    fireEvent.click(box);

    expect(apiFetchMock).toHaveBeenCalledTimes(1);
    expect(box.checked).toBe(true);
    expect(box.disabled).toBe(false);
    expect(document.activeElement).toBe(box);
    finish();
    await waitFor(() => expect(box.getAttribute("aria-disabled")).toBeNull());
  });

  it("puts the tick back and says why when the save fails", async () => {
    apiFetchMock.mockRejectedValue(new Error("network"));
    renderGuide();

    fireEvent.click(firstCheck());

    await waitFor(() => expect(screen.getByRole("alert").textContent).toBe("Couldn't save your tick. Try again."));
    expect(firstCheck().checked).toBe(false);
    expect(screen.getByText("Step 1 · An empty API that runs · 0 of 3")).toBeTruthy();
  });

  it("shows a closed hint and the read-first link of each step", () => {
    renderGuide();

    const hints = screen.getAllByText("I am stuck, show me a hint");
    expect(hints).toHaveLength(8);
    expect(hints.every((summary) => !summary.closest("details")!.open)).toBe(true);
    const link = project.steps[0].readFirst[0];
    const anchor = screen.getAllByRole("link", { name: `Read first: ${names[link.competencyKey]}` })[0];
    expect(anchor.getAttribute("href")).toBe(
      `/drills?profile=dotnet-backend-engineer&competency=${link.competencyKey}&question=${encodeURIComponent(link.questionId)}#prep-bank`,
    );
  });

  it("numbers the links within a step when the competency names are missing", () => {
    renderGuide({}, null);

    expect(screen.getAllByRole("link", { name: "Read first, question 1" })).toHaveLength(8);
    expect(screen.getAllByText("Step 1 · An empty API that runs · 0 of 3")).toHaveLength(1);
  });

  it("offers the extra link only after the last tick of step 5", () => {
    const extra = `Read first: ${names["dotnet.relational-modeling"]}`;
    const s5 = checksOf("s5");
    const before = renderGuide({ doneIds: s5.slice(1) });
    const count = screen.queryAllByRole("link", { name: extra }).length;
    before.unmount();

    renderGuide({ doneIds: s5 });

    expect(screen.queryAllByRole("link", { name: extra })).toHaveLength(count + 1);
  });

  it("opens a link to another site in a new tab and says so", () => {
    renderGuide();

    const anchor = screen.getByRole("link", { name: "Indexes in EF Core, Microsoft Learn (opens in a new tab)" });
    expect(anchor.getAttribute("target")).toBe("_blank");
    expect(anchor.getAttribute("rel")).toContain("noreferrer");
  });

  it("never says that the app checked the code", () => {
    renderGuide({ doneIds: allIds });

    expect(document.body.textContent).not.toMatch(
      /\b(verified|completed course|certified|certification|qualified|accredited|expert|passed the interview|ready to be hired|job-ready|hired|guaranteed|official|score)\b/i,
    );
  });
});
