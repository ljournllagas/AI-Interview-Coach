"use client";

import { Check, Copy } from "lucide-react";
import { useState } from "react";

import { Button } from "@/components/ui/button";
import type { InAppBrowser } from "@/lib/in-app-browser";

/** Shown above the Google button when the page is open inside another app. */
export function InAppBrowserNotice({ openIn, returnUrl }: InAppBrowser & { returnUrl: string }) {
  const [result, setResult] = useState<{ copied: boolean; address: string } | null>(null);

  const copy = async () => {
    const address = `${window.location.origin}${returnUrl}`;
    try {
      await navigator.clipboard.writeText(address);
      setResult({ copied: true, address });
    } catch {
      // Some in-app browsers have no clipboard, so the address is shown to copy by hand.
      setResult({ copied: false, address });
    }
  };

  return (
    <section
      aria-labelledby="in-app-browser-title"
      className="flex flex-col gap-3 rounded-tile border border-warning/30 bg-warning/5 p-4 text-sm leading-relaxed text-text-secondary"
    >
      <div className="flex flex-col gap-1">
        <h2 id="in-app-browser-title" className="font-medium text-text-primary">
          Open this page in {openIn} to sign in
        </h2>
        <p>
          You opened this link inside another app, such as Facebook or Messenger. Google doesn&apos;t allow sign-in
          there.
        </p>
      </div>
      <ol className="flex list-decimal flex-col gap-1 pl-5 marker:font-medium marker:text-text-primary">
        <li>Press Copy link.</li>
        <li>Open {openIn}, paste the link in the address bar and sign in there.</li>
      </ol>
      <p>
        Facebook and Messenger also have a menu, often three dots in a corner, with a choice to open the page in
        your browser.
      </p>
      <Button type="button" className="w-full" onClick={() => void copy()}>
        {result?.copied ? <Check aria-hidden /> : <Copy aria-hidden />}
        {result?.copied ? "Link copied" : "Copy link"}
      </Button>
      <p role="status" className={result ? "break-words" : "sr-only"}>
        {result === null ? (
          ""
        ) : result.copied ? (
          `Link copied. Now open ${openIn} and paste it.`
        ) : (
          <>
            Couldn&apos;t copy the link. Press and hold this address to copy it:{" "}
            <span className="font-medium text-text-primary select-all">{result.address}</span>
          </>
        )}
      </p>
    </section>
  );
}
