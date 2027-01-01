// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, expect, it } from "vitest";

import { setArrival } from "@/lib/arrival";

import { CertificateHeading } from "./certificate-heading";

afterEach(cleanup);

it("R25 takes the focus one time after the app opened the certificate", () => {
  const path = "/certificates/c1";
  setArrival(path);
  render(<CertificateHeading path={path} />);
  expect(document.activeElement).toBe(screen.getByRole("heading", { level: 1 }));

  // A direct visit.
  cleanup();
  render(<CertificateHeading path={path} />);
  expect(document.activeElement).toBe(document.body);
});
