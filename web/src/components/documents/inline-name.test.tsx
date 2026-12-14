// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";

import { InlineName } from "./inline-name";

afterEach(cleanup);

describe("InlineName", () => {
  it("keeps_a_long_title_readable_in_a_wrapping_field", () => {
    render(
      <InlineName
        value="Senior .NET Engineer - payments platform"
        placeholder="Name"
        onSave={async () => {}}
      />,
    );

    const field = screen.getByRole("textbox", { name: "Name" }) as HTMLTextAreaElement;

    expect(field.tagName).toBe("TEXTAREA");
    expect(field.value).toBe("Senior .NET Engineer - payments platform");
    expect(field.rows).toBe(1);
  });
});
