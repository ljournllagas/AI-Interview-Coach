// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

import { ApiError, NotReadyError, UnauthorizedError } from "@/lib/api/errors";
import { serverApiJson, serverApiJsonOrNull } from "@/lib/api/server-fetch";

import GlossaryPage from "./page";

vi.mock("next/headers", () => ({
  headers: async () => new Headers({ "x-pathname": "/glossary" }),
}));

vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    throw new Error(`redirect:${url}`);
  },
  usePathname: () => "/glossary",
  useRouter: () => ({ push: vi.fn(), refresh: vi.fn(), replace: vi.fn() }),
}));

vi.mock("@/lib/api/server-fetch", () => ({ serverApiJson: vi.fn(), serverApiJsonOrNull: vi.fn() }));

const serverApiJsonMock = vi.mocked(serverApiJson);
const serverApiJsonOrNullMock = vi.mocked(serverApiJsonOrNull);

function validEntry(id = "alpha-source") {
  return {
    id,
    term: "Alpha Source",
    aliases: ["shared"],
    definition: "A shared definition for the source term.",
    example: null,
    relatedTermIds: [],
    relatedCompetencies: [],
    relatedQuestions: [],
  };
}

function relatedCompetency(
  profileKey: string,
  profileDisplayName: string,
  competencyKey: string,
  competencyDisplayName: string,
) {
  return {
    profileKey,
    profileDisplayName,
    competencyKey,
    competencyDisplayName,
    deepLink: `/career-profiles/${profileKey}/competencies/${competencyKey}`,
  };
}

function relatedEntries() {
  return [
    {
      ...validEntry("alpha-source"),
      relatedCompetencies: [
        relatedCompetency(
          "dotnet-backend-engineer",
          ".NET Backend Engineer",
          "dotnet.async-concurrency",
          "Async and concurrency",
        ),
      ],
    },
    {
      ...validEntry("beta-target"),
      term: "Beta Target",
      relatedCompetencies: [relatedCompetency("ai-engineer", "AI Engineer", "ai.rag", "RAG")],
    },
  ];
}

beforeEach(() => {
  serverApiJsonMock.mockReset();
  serverApiJsonOrNullMock.mockReset();
  serverApiJsonOrNullMock.mockResolvedValue([]);
  window.history.replaceState(null, "", "/glossary");
});

afterEach(cleanup);

describe("GlossaryPage", () => {
  it("redirects unauthorized sessions to sign-in with the return URL", async () => {
    serverApiJsonMock.mockRejectedValue(new UnauthorizedError());

    await expect(GlossaryPage({ searchParams: Promise.resolve({}) })).rejects.toThrow(
      "redirect:/signin?returnUrl=%2Fglossary",
    );
  });

  it("renders the connecting shell while the API is not ready", async () => {
    serverApiJsonMock.mockRejectedValue(new NotReadyError());

    render(await GlossaryPage({ searchParams: Promise.resolve({}) }));

    expect(screen.getByText("Connecting")).toBeTruthy();
  });

  it("shows the load failure state for other API errors", async () => {
    serverApiJsonMock.mockRejectedValue(new ApiError(500, "boom"));

    render(await GlossaryPage({ searchParams: Promise.resolve({}) }));

    expect(screen.getByRole("alert").textContent).toContain("Couldn't load the glossary. Try again.");
  });

  it("renders the page header, description and normalized entries", async () => {
    serverApiJsonMock.mockResolvedValue([
      validEntry(),
      {
        id: "valid-but-incomplete",
        term: "Missing definition",
        definition: "",
      },
      { ...validEntry("alpha-source"), term: "Duplicate ignored" },
    ]);

    render(
      await GlossaryPage({
        searchParams: Promise.resolve({ q: "  Alpha  " }),
      }),
    );

    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/glossary");
    expect(screen.getByRole("heading", { level: 1, name: "Glossary" })).toBeTruthy();
    expect(
      screen.getByText(
        "Plain-language definitions for technical terms in lessons, Prep Bank answers and drills. No Gemini API key needed.",
      ),
    ).toBeTruthy();
    expect((screen.getByLabelText("Search glossary") as HTMLInputElement).value).toBe("Alpha");
    expect(screen.getByRole("heading", { level: 3, name: "Alpha Source" })).toBeTruthy();
    expect(screen.queryByRole("heading", { level: 3, name: "Missing definition" })).toBeNull();
  });

  it("normalizes malformed payloads to the empty catalog state", async () => {
    serverApiJsonMock.mockResolvedValue({ not: "an array" });

    render(await GlossaryPage({ searchParams: Promise.resolve({}) }));

    expect(screen.getByText("No glossary terms are available yet.")).toBeTruthy();
  });

  it("uses the first query value, trims blank values and caps query length at 100", async () => {
    serverApiJsonMock.mockResolvedValue([validEntry()]);

    render(
      await GlossaryPage({
        searchParams: Promise.resolve({ q: ["  first  ", "second"] }),
      }),
    );
    expect((screen.getByLabelText("Search glossary") as HTMLInputElement).value).toBe("first");
    cleanup();

    render(await GlossaryPage({ searchParams: Promise.resolve({ q: "   " }) }));
    expect((screen.getByLabelText("Search glossary") as HTMLInputElement).value).toBe("");
    cleanup();

    const long = "x".repeat(140);
    render(await GlossaryPage({ searchParams: Promise.resolve({ q: long }) }));
    expect((screen.getByLabelText("Search glossary") as HTMLInputElement).value).toBe("x".repeat(100));
  });

  it("prefills profile and composite competency filters from valid raw query keys", async () => {
    serverApiJsonMock.mockResolvedValue(relatedEntries());

    render(
      await GlossaryPage({
        searchParams: Promise.resolve({
          profile: "dotnet-backend-engineer",
          competency: "dotnet.async-concurrency",
        }),
      }),
    );

    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe(
      "dotnet-backend-engineer",
    );
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe(
      "dotnet-backend-engineer:dotnet.async-concurrency",
    );
    expect(screen.getByRole("status").textContent).toBe("Showing 1 of 2 terms.");
    expect(screen.getByRole("heading", { level: 3, name: "Alpha Source" })).toBeTruthy();
    expect(screen.queryByRole("heading", { level: 3, name: "Beta Target" })).toBeNull();
  });

  it("prefills only the profile when the competency is missing or unknown", async () => {
    serverApiJsonMock.mockResolvedValue(relatedEntries());

    render(
      await GlossaryPage({
        searchParams: Promise.resolve({ profile: "dotnet-backend-engineer" }),
      }),
    );
    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe(
      "dotnet-backend-engineer",
    );
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe("all");
    expect(screen.getByRole("status").textContent).toBe("Showing 1 of 2 terms.");
    cleanup();

    render(
      await GlossaryPage({
        searchParams: Promise.resolve({
          profile: "dotnet-backend-engineer",
          competency: "dotnet.unknown",
        }),
      }),
    );
    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe(
      "dotnet-backend-engineer",
    );
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe("all");
  });

  it("ignores the competency when the profile is missing, blank or unknown", async () => {
    serverApiJsonMock.mockResolvedValue(relatedEntries());

    for (const profile of [undefined, "   ", "unknown-profile"]) {
      render(
        await GlossaryPage({
          searchParams: Promise.resolve({
            ...(profile === undefined ? {} : { profile }),
            competency: "dotnet.async-concurrency",
          }),
        }),
      );
      expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe("all");
      expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe("all");
      expect(screen.getByRole("status").textContent).toBe("Showing 2 of 2 terms.");
      cleanup();
    }
  });

  it("uses the first array value, trims it and caps prefilter keys at 100", async () => {
    serverApiJsonMock.mockResolvedValue(relatedEntries());

    render(
      await GlossaryPage({
        searchParams: Promise.resolve({
          profile: ["  dotnet-backend-engineer  ", "ai-engineer"],
          competency: ["  dotnet.async-concurrency  ", "ai.rag"],
        }),
      }),
    );
    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe(
      "dotnet-backend-engineer",
    );
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe(
      "dotnet-backend-engineer:dotnet.async-concurrency",
    );
    cleanup();

    render(
      await GlossaryPage({
        searchParams: Promise.resolve({
          profile: `dotnet-backend-engineer${"x".repeat(120)}`,
          competency: `dotnet.async-concurrency${"x".repeat(120)}`,
        }),
      }),
    );
    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe("all");
    expect((screen.getByLabelText("Competency") as HTMLSelectElement).value).toBe("all");
  });

  it("loads glossary progress server-side and passes normalized progress to the browser", async () => {
    serverApiJsonMock.mockResolvedValue([validEntry()]);
    serverApiJsonOrNullMock.mockResolvedValue([
      {
        termId: "alpha-source",
        rating: "needs-practice",
        ratedAt: "2026-12-20T08:00:00Z",
        saved: true,
        updatedAt: "2026-12-20T09:00:00Z",
      },
      { termId: "broken", rating: "solid" },
    ]);

    render(await GlossaryPage({ searchParams: Promise.resolve({}) }));

    expect(serverApiJsonOrNullMock).toHaveBeenCalledWith("/api/v1/glossary-progress");
    expect(screen.getByRole("heading", { level: 3, name: "Alpha Source" })).toBeTruthy();
    expect(screen.getByText("Progress: Needs practice · Bookmarked")).toBeTruthy();
    expect(screen.getByRole("button", { name: "Bookmarked Alpha Source" })).toBeTruthy();
  });

  it("keeps entries visible and shows the progress error for null, non-array or failed progress loads", async () => {
    for (const setup of [
      () => serverApiJsonOrNullMock.mockResolvedValue(null),
      () => serverApiJsonOrNullMock.mockResolvedValue({ not: "an array" }),
      () => serverApiJsonOrNullMock.mockRejectedValue(new ApiError(500, "boom")),
    ]) {
      serverApiJsonMock.mockReset();
      serverApiJsonMock.mockResolvedValue([validEntry()]);
      setup();
      render(await GlossaryPage({ searchParams: Promise.resolve({}) }));

      expect(screen.getByRole("heading", { level: 3, name: "Alpha Source" })).toBeTruthy();
      expect(screen.getByText("Couldn't load glossary progress. Try again.")).toBeTruthy();
      expect(
        (screen.getByRole("button", { name: "Bookmarked only" }) as HTMLButtonElement).disabled,
      ).toBe(true);
      expect(
        (screen.getByRole("button", { name: "Practice terms" }) as HTMLButtonElement).disabled,
      ).toBe(true);
      cleanup();
      serverApiJsonOrNullMock.mockReset();
      serverApiJsonOrNullMock.mockResolvedValue([]);
    }

    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/glossary");
  });

  it("redirects and shows the connecting shell when progress reports auth or not-ready errors", async () => {
    serverApiJsonMock.mockResolvedValue([validEntry()]);
    serverApiJsonOrNullMock.mockRejectedValue(new UnauthorizedError());
    await expect(GlossaryPage({ searchParams: Promise.resolve({}) })).rejects.toThrow(
      "redirect:/signin?returnUrl=%2Fglossary",
    );

    serverApiJsonMock.mockResolvedValue([validEntry()]);
    serverApiJsonOrNullMock.mockRejectedValue(new NotReadyError());
    render(await GlossaryPage({ searchParams: Promise.resolve({}) }));
    expect(screen.getByText("Connecting")).toBeTruthy();
  });

  it("opens on the primary Career Profile when the URL has no profile, query, practice or hash context", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/glossary") return relatedEntries();
      if (path === "/api/v1/bootstrap") {
        return { primaryCareerProfileKey: "dotnet-backend-engineer" } as never;
      }
      throw new Error(`unexpected path: ${path}`);
    });

    render(
      await GlossaryPage({
        searchParams: Promise.resolve({ profile: undefined }),
      }),
    );

    const profile = screen.getByLabelText("Career Profile") as HTMLSelectElement;
    expect(profile.value).toBe("dotnet-backend-engineer");
    expect([...profile.options].some((option) => option.value === "all")).toBe(true);
    expect(screen.getByText("Showing 1 of 2 terms.")).toBeTruthy();
    expect(screen.getByRole("heading", { level: 3, name: "Alpha Source" })).toBeTruthy();
    expect(screen.queryByRole("heading", { level: 3, name: "Beta Target" })).toBeNull();
    expect(serverApiJsonMock).toHaveBeenCalledWith("/api/v1/bootstrap");
  });

  it("shows all profiles when the bootstrap call fails or has no primary profile", async () => {
    for (const bootstrap of [
      () => Promise.reject(new Error("offline")),
      () => Promise.resolve(null),
      () => Promise.resolve({ primaryCareerProfileKey: "missing-profile" }),
    ]) {
      serverApiJsonMock.mockReset();
      serverApiJsonMock.mockImplementation(async (path: string) => {
        if (path === "/api/v1/glossary") return relatedEntries();
        if (path === "/api/v1/bootstrap") return bootstrap();
        throw new Error(`unexpected path: ${path}`);
      });
      render(await GlossaryPage({ searchParams: Promise.resolve({}) }));

      expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe("all");
      expect(screen.getByText("Showing 2 of 2 terms.")).toBeTruthy();
      cleanup();
    }
  });

  it("does not apply the primary profile default when the URL has a query or practice term", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/glossary") return relatedEntries();
      if (path === "/api/v1/bootstrap") {
        return { primaryCareerProfileKey: "dotnet-backend-engineer" } as never;
      }
      throw new Error(`unexpected path: ${path}`);
    });

    render(await GlossaryPage({ searchParams: Promise.resolve({ q: "Alpha" }) }));
    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe("all");
    expect(screen.getByText("Showing 1 of 2 terms.")).toBeTruthy();
    cleanup();

    render(await GlossaryPage({ searchParams: Promise.resolve({ practice: "beta-target" }) }));
    const panel = screen.getByRole("region", { name: "Glossary practice" });
    expect(within(panel).getByText("Term 1 of 2")).toBeTruthy();
    fireEvent.click(within(panel).getByRole("button", { name: "Exit practice" }));
    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe("all");
  });

  it("reaches a hash-linked term from another profile even when the primary profile opens by default", async () => {
    serverApiJsonMock.mockImplementation(async (path: string) => {
      if (path === "/api/v1/glossary") return relatedEntries();
      if (path === "/api/v1/bootstrap") {
        return { primaryCareerProfileKey: "dotnet-backend-engineer" } as never;
      }
      throw new Error(`unexpected path: ${path}`);
    });
    window.history.replaceState(null, "", "/glossary#beta-target");

    render(await GlossaryPage({ searchParams: Promise.resolve({}) }));

    expect(document.activeElement?.id).toBe("beta-target");
    expect((screen.getByLabelText("Career Profile") as HTMLSelectElement).value).toBe("all");
    expect(screen.getByRole("heading", { level: 3, name: "Beta Target" })).toBeTruthy();
  });

  it("passes the first trimmed practice query value and opens practice with that term first", async () => {
    serverApiJsonMock.mockResolvedValue(relatedEntries());

    render(
      await GlossaryPage({
        searchParams: Promise.resolve({ practice: ["  beta-target  ", "alpha-source"] }),
      }),
    );

    const panel = screen.getByRole("region", { name: "Glossary practice" });
    expect(within(panel).getByRole("heading", { level: 3, name: "Beta Target" })).toBeTruthy();
    expect(within(panel).getByText("Term 1 of 2")).toBeTruthy();
    cleanup();

    render(
      await GlossaryPage({
        searchParams: Promise.resolve({ practice: "unknown-term" }),
      }),
    );
    expect(screen.queryByRole("region", { name: "Glossary practice" })).toBeNull();
  });
});
