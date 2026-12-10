import type { Metadata } from "next";
import { cookies } from "next/headers";

import { serverApiJson } from "@/lib/api/server-fetch";
import "./globals.css";

// The theme comes from the API on every request, so this layout is never prerendered.
export const instant = false;

const sessionCookie = "__Host-interviewcoach";

type Theme = "light" | "dark" | "system";

export const metadata: Metadata = {
  title: "AI Interview Coach",
  description: "Prepare for interviews with a private AI coach.",
};

async function theme(): Promise<Theme> {
  try {
    const store = await cookies();
    if (!store.has(sessionCookie)) return "system";

    const settings = await serverApiJson<{ theme: Theme }>("/api/v1/settings");
    return settings.theme;
  } catch {
    // No session, an expired one, or an API that isn't ready: System, as before sign-in.
    return "system";
  }
}

export default async function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html lang="en" data-theme={await theme()} className="h-full antialiased">
      <body className="flex min-h-full flex-col">{children}</body>
    </html>
  );
}
