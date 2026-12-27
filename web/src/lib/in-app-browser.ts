export type InAppBrowser = { openIn: "Chrome" | "Safari" };

/**
 * Browsers inside other apps. Google refuses its sign-in page there (error `disallowed_useragent`),
 * so the sign-in page has to send people to a real browser first.
 * Facebook and Messenger: FBAN, FBAV, FB_IAB, Orca. Any other Android app: the "; wv" WebView marker.
 */
const inAppMarkers =
  /\bFBAN\b|\bFBAV\b|\bFB_IAB\b|\bOrca-Android\b|\bInstagram\b|\bLinkedInApp\b|\bLine\/|\bMicroMessenger\b|\bTwitter for iPhone\b|\bBytedanceWebview\b|\bmusical_ly\b|Android[^)]*;\s*wv\)/i;

export function detectInAppBrowser(userAgent: string | null | undefined): InAppBrowser | null {
  if (!userAgent || !inAppMarkers.test(userAgent)) return null;

  return { openIn: /iPhone|iPad|iPod/.test(userAgent) ? "Safari" : "Chrome" };
}
