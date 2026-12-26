// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { readdirSync } from "node:fs";
import path from "node:path";
import { afterEach, describe, expect, it } from "vitest";

import SignInPage from "./page";

afterEach(cleanup);

describe("SignInPage", () => {
  it("R27 links to the sample report", async () => {
    render(await SignInPage({ searchParams: Promise.resolve({}) }));

    expect(screen.getByRole("link", { name: "See a sample report" }).getAttribute("href")).toBe("/sample-report");
  });

  it("renders_button_with_return_url", async () => {
    render(await SignInPage({ searchParams: Promise.resolve({ returnUrl: "/settings?x=1" }) }));

    expect(screen.getAllByText("AI Interview Coach").length).toBeGreaterThan(0);
    expect(
      screen.getByText(/stores only the text transcript and does not keep audio/),
    ).toBeTruthy();
    expect(screen.getByText(/Google may temporarily retain Live session context/)).toBeTruthy();
    expect(
      screen.getByRole("link", { name: "Continue with Google" }).getAttribute("href"),
    ).toBe("/auth/login?returnUrl=%2Fsettings%3Fx%3D1");
    expect(screen.getByText(/any verified Google account/)).toBeTruthy();
    const accountCopy = screen.getByText(/content stays private to your account/);
    expect(screen.getByText(/create your own private workspace/)).toBeTruthy();
    expect(accountCopy.textContent).toContain("other signed-in users see your leaderboard name and results");
    expect(accountCopy.className).toContain("text-sm");
    expect(
      screen.getByText("Built for focused, private interview practice.").className,
    ).toContain("text-sm");
  });

  it("keeps the mobile grid column shrinkable and the Google CTA compact", async () => {
    const { container } = render(
      await SignInPage({ searchParams: Promise.resolve({}) }),
    );

    const main = container.querySelector("main");
    expect(main?.className).toContain("grid-cols-[minmax(0,1fr)]");
    expect(main?.className).toContain("lg:grid-cols-[1.12fr_0.88fr]");
    const cta = screen.getByRole("link", { name: "Continue with Google" });
    expect(cta.className).toContain("w-full");
    expect(cta.className).toContain("h-11");
    expect(cta.className).not.toContain("whitespace-normal");
    const report = screen.getByText("Evidence-backed report");
    expect(report.className).toContain("whitespace-nowrap");
    expect(report.parentElement?.className).toContain("flex-wrap");
    expect(report.querySelector("[aria-hidden]")?.textContent).toBe("·");
  });

  it("feature_list_names_the_real_breadth_of_career_profiles", async () => {
    render(await SignInPage({ searchParams: Promise.resolve({}) }));

    const profileDirs = readdirSync(path.resolve(__dirname, "../../../../content/career-profiles"), {
      withFileTypes: true,
    }).filter((entry) => entry.isDirectory());
    expect(screen.getByText(`${profileDirs.length} Career Profiles`)).toBeTruthy();
    expect(
      screen.getByText(/Engineering, data, AI, cloud, security and engineering management roles/),
    ).toBeTruthy();
    expect(screen.queryByText(".NET and AI roles")).toBeNull();
  });

  it("shows_error_message_on_error_param", async () => {
    render(await SignInPage({ searchParams: Promise.resolve({ error: "1" }) }));

    expect(screen.getByRole("alert").textContent).toBe("Sign-in didn't work. Please try again.");
    expect(
      screen.getByRole("link", { name: "Continue with Google" }).getAttribute("href"),
    ).toBe("/auth/login?returnUrl=%2F");
  });
});
