import type { Metadata } from "next";
import { Inter, Space_Grotesk } from "next/font/google";
import { cookies } from "next/headers";

import { PrintTheme } from "@/components/print-theme";
import { serverApiJson } from "@/lib/api/server-fetch";
import { sessionCookie } from "@/lib/session";
import { effectiveTheme, type Theme } from "@/lib/theme-preference";
import "./globals.css";

// The theme comes from the API on every request, so this layout is never prerendered.

// Inter carries the UI; Space Grotesk gives headings and metric numerals a studio voice.
const uiSans = Inter({
  subsets: ["latin"],
  variable: "--font-ui-sans",
  display: "swap",
});

const displayFace = Space_Grotesk({
  subsets: ["latin"],
  variable: "--font-display-face",
  display: "swap",
});

type Theme = "light" | "dark" | "system";

export const metadata: Metadata = {
  title: "AI Interview Coach",
  description: "Prepare for interviews with a private AI coach.",
};

async function theme(): Promise<Theme> {
  const store = await cookies();

  return effectiveTheme(store.has(sessionCookie), store.get(themeCookie)?.value, async () => {
    const settings = await serverApiJson<{ theme: Theme }>("/api/v1/settings");
    return settings.theme;
  });
}

export default async function RootLayout({ children }: LayoutProps<"/">) {
  return (
    <html
      lang="en"
      data-theme={await theme()}
      className={`h-full antialiased ${uiSans.variable} ${displayFace.variable}`}
    >
      <body className="flex min-h-full flex-col">
        <PrintTheme />
        {children}
      </body>
    </html>
  );
}
