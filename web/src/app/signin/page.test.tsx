// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import SignInPage from "./page";

afterEach(cleanup);

describe("SignInPage", () => {
  it("renders_button_with_return_url", async () => {
    render(await SignInPage({ searchParams: Promise.resolve({ returnUrl: "/settings?x=1" }) }));

    expect(screen.getAllByText("AI Interview Coach").length).toBeGreaterThan(0);
    expect(
      screen.getByText(/stores only the text transcript and does not keep audio/),
    ).toBeTruthy();
    expect(screen.getByText(/Google may temporarily retain Live session context/)).toBeTruthy();
    expect(
      screen.getByRole("link", { name: "Sign in or create an account with Google" }).getAttribute("href"),
    ).toBe("/auth/login?returnUrl=%2Fsettings%3Fx%3D1");
    expect(screen.getByText(/any verified Google account/)).toBeTruthy();
    expect(screen.getByText(/isolated from other users/)).toBeTruthy();
  });

  it("shows_error_message_on_error_param", async () => {
    render(await SignInPage({ searchParams: Promise.resolve({ error: "1" }) }));

    expect(screen.getByRole("alert").textContent).toBe("Sign-in didn't work. Please try again.");
    expect(
      screen.getByRole("link", { name: "Sign in or create an account with Google" }).getAttribute("href"),
    ).toBe("/auth/login?returnUrl=%2F");
  });
});
