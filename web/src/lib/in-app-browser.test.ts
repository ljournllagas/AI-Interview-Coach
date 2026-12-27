import { describe, expect, it } from "vitest";

import { detectInAppBrowser } from "./in-app-browser";

const androidChrome =
  "Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Mobile Safari/537.36";
const webView =
  "Mozilla/5.0 (Linux; Android 14; SM-A546E Build/UP1A.231005.007; wv) AppleWebKit/537.36 (KHTML, like Gecko) Version/4.0 Chrome/143.0.7499.34 Mobile Safari/537.36";
const iPhone =
  "Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko)";

describe("detectInAppBrowser", () => {
  it.each([
    ["Facebook on Android", `${webView} [FB_IAB/FB4A;FBAV/540.0.0.40.148;]`, "Chrome"],
    ["Messenger on Android", `${webView} [FB_IAB/Orca-Android;FBAV/530.0.0.20.107;]`, "Chrome"],
    ["another Android app", webView, "Chrome"],
    ["Facebook on iPhone", `${iPhone} Mobile/22B83 [FBAN/FBIOS;FBAV/540.0.0.30.110;FBDV/iPhone15,2]`, "Safari"],
    ["Messenger on iPhone", `${iPhone} Mobile/22B83 [FBAN/MessengerForiOS;FBAV/530.0.0.30.108]`, "Safari"],
    ["Instagram on iPhone", `${iPhone} Mobile/22B83 Instagram 360.0.0.30.109 (iPhone15,2; iOS 18_1)`, "Safari"],
  ])("finds %s", (_, userAgent, openIn) => {
    expect(detectInAppBrowser(userAgent)).toEqual({ openIn });
  });

  it.each([
    ["Chrome on Android", androidChrome],
    ["Samsung Internet", androidChrome.replace("Chrome/", "SamsungBrowser/28.0 Chrome/")],
    ["Safari on iPhone", `${iPhone} Version/18.1 Mobile/15E148 Safari/604.1`],
    ["Chrome on iPhone", `${iPhone} CriOS/143.0.0.0 Mobile/15E148 Safari/604.1`],
    ["Edge on Windows", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36 Edg/143.0.0.0"],
    ["an empty value", ""],
    ["no value", null],
  ])("leaves %s alone", (_, userAgent) => {
    expect(detectInAppBrowser(userAgent)).toBeNull();
  });
});
