import { BarChart3, FileCheck2, Lock, ShieldCheck, Target } from "lucide-react";
import { headers } from "next/headers";
import type { CSSProperties } from "react";

import { BrandLockup } from "@/components/app-shell/brand-mark";
import { ThemeToggle } from "@/components/app-shell/header";
import { SampleReportLink } from "@/components/sample-report/sample-report-link";
import { InAppBrowserNotice } from "@/components/sign-in/in-app-browser-notice";
import { buttonVariants } from "@/components/ui/button";
import { ScoreRing } from "@/components/ui/score-ring";
import { SignalWave } from "@/components/ui/signal-wave";
import { detectInAppBrowser } from "@/lib/in-app-browser";
import { cn } from "@/lib/utils";

type SignInPageProps = {
  searchParams: Promise<Record<string, string | string[] | undefined>>;
};

/** Only a local path survives; the API sanitizes it again before redirecting. */
function localPath(value: string | string[] | undefined): string {
  if (typeof value !== "string") return "/";
  if (!value.startsWith("/") || value.startsWith("//") || value.includes("\\")) return "/";

  return value;
}

const highlights = [
  {
    icon: BarChart3,
    title: "11 Career Profiles",
    body: "Engineering, data, AI, cloud, security and engineering management roles, with adaptive sessions on the competencies that get assessed.",
  },
  {
    icon: FileCheck2,
    title: "Evidence first",
    body: "Every score comes with the evidence behind it and the next practice step.",
  },
  {
    icon: Lock,
    title: "Private by default",
    body: "The app stores only the text transcript and does not keep audio; Google may temporarily retain Live session context for resumption.",
  },
];

const tilt = (degrees: string) => ({ "--tilt": degrees }) as CSSProperties;

/** Illustrative product still-life: shows the rehearsal → evidence loop at a glance. */
function StageStill() {
  return (
    <div aria-hidden className="relative mt-2 h-[17rem] w-full max-w-[42rem] select-none xl:h-[21.5rem]">
      <div className="absolute top-3 left-1/2 z-10 w-80 -translate-x-1/2">
        <div
          className="stage-float stage-card rounded-modal p-5 backdrop-blur"
          style={tilt("-2.5deg")}
        >
          <div className="flex items-center justify-between gap-3">
            <span className="inline-flex items-center gap-2 rounded-full border border-stage-mint-strong/25 bg-stage-mint-strong/10 px-2.5 py-1 text-xs font-medium text-stage-mint">
              <span className="size-1.5 rounded-full bg-stage-mint-strong" />
              Live rehearsal
            </span>
            <span className="text-xs text-stage-muted">Question 02</span>
          </div>
          <p className="mt-4 font-heading text-xl leading-[1.15] font-medium tracking-[-0.025em] text-stage-text">
            How would you make this API retry safe under a burst of traffic?
          </p>
          <div className="mt-5 h-10">
            <SignalWave count={38} seed={17} active />
          </div>
          <div className="mt-4 flex items-center justify-between text-xs text-stage-muted">
            <span>Mock interview · Senior</span>
            <span className="rounded-full bg-white/[0.06] px-2.5 py-1 text-stage-soft">
              Text or voice
            </span>
          </div>
        </div>
      </div>

      <div className="absolute top-0 right-0 z-20 hidden w-40 min-[1400px]:block">
        <div
          className="stage-float-reverse stage-card stage-card-raised rounded-panel p-3"
          style={tilt("4deg")}
        >
          <div className="flex items-center gap-2.5">
            <ScoreRing value={7.5} label="Report preview overall score" size={48} tone="stage" />
            <div className="min-w-0 flex-1">
              <p className="text-xs leading-tight font-semibold tracking-[0.1em] text-stage-muted uppercase">
                Report preview
              </p>
              <p className="mt-1 text-xs leading-tight font-medium text-stage-text">
                Strong performance
              </p>
            </div>
          </div>
        </div>
      </div>

      <div className="absolute bottom-0 left-0 z-20 hidden w-40 min-[1400px]:block">
        <div
          className="stage-float stage-card stage-card-raised rounded-panel p-4"
          style={{ ...tilt("-4deg"), animationDelay: "1.2s" }}
        >
          <span className="grid size-8 place-items-center rounded-field bg-stage-mint-strong/12 text-stage-mint">
            <Target className="size-4" />
          </span>
          <p className="mt-3 text-xs font-semibold tracking-[0.12em] text-stage-muted uppercase">
            Focus next
          </p>
          <p className="mt-1 text-sm leading-snug text-stage-faint">
            Quantify retry budgets and cut-off limits.
          </p>
        </div>
      </div>

      <div className="absolute right-2 bottom-0 z-20 hidden min-[1400px]:block">
        <div
          className="stage-float-reverse stage-card flex items-center gap-2.5 rounded-full py-2 pr-4 pl-2.5"
          style={{ ...tilt("3deg"), animationDelay: "0.6s" }}
        >
          <span className="grid size-7 place-items-center rounded-full bg-stage-cyan-strong/15 text-stage-cyan">
            <FileCheck2 className="size-3.5" />
          </span>
          <span className="text-xs font-medium text-stage-faint">
            Evidence on every score
          </span>
        </div>
      </div>
    </div>
  );
}

export default async function SignInPage({ searchParams }: SignInPageProps) {
  const params = await searchParams;
  const returnUrl = localPath(params.returnUrl);
  const failed = typeof params.error === "string";
  const inAppBrowser = detectInAppBrowser((await headers()).get("user-agent"));

  return (
    <main className="relative grid min-h-screen grid-cols-[minmax(0,1fr)] overflow-hidden bg-background lg:grid-cols-[1.12fr_0.88fr]">
      <div className="absolute top-4 right-4 z-30 sm:top-5 sm:right-5">
        <ThemeToggle localOnly />
      </div>

      {/* The stage stays dark in both themes: it sells the room, not the workspace. */}
      <section className="studio-rail relative hidden min-h-screen overflow-hidden p-10 lg:flex lg:flex-col lg:justify-between xl:p-14">
        <div aria-hidden className="studio-hero-grid absolute inset-0" />
        <div
          aria-hidden
          className="hero-aura hero-aura-mint absolute -top-32 -left-24 size-[30rem]"
        />
        <div
          aria-hidden
          className="hero-aura hero-aura-cyan absolute -right-24 bottom-0 size-[26rem]"
        />

        <div className="relative">
          <BrandLockup onDark />
        </div>

        <div className="relative flex max-w-[42rem] flex-col gap-7">
          <div className="flex flex-col gap-5">
            <p className="font-heading text-5xl leading-[0.98] font-semibold tracking-[-0.045em] text-balance text-stage-text xl:text-6xl">
              Rehearse the interview{" "}
              <span className="block text-stage-mint">before it counts.</span>
            </p>
            <p className="max-w-[30rem] text-base leading-relaxed text-stage-secondary">
              Adaptive technical interviews, evidence-backed feedback, and a report you can act on.
            </p>
          </div>

          <StageStill />
        </div>

        <ul className="relative grid grid-cols-3 gap-5 border-t border-white/10 pt-7">
          {highlights.map(({ icon: Icon, title, body }) => (
            <li key={title} className="flex flex-col gap-2">
              <span className="flex items-center gap-2.5">
                <span className="grid size-7 shrink-0 place-items-center rounded-field border border-white/10 bg-white/[0.05] text-stage-mint">
                  <Icon aria-hidden className="size-3.5" />
                </span>
                <span className="text-sm font-medium text-stage-faint">
                  {title}
                </span>
              </span>
              <span className="text-sm leading-relaxed text-stage-muted">{body}</span>
            </li>
          ))}
        </ul>
      </section>

      <section className="relative flex min-h-screen min-w-0 w-full items-center justify-center bg-background px-5 py-20 sm:px-8 lg:px-12">
        <div aria-hidden className="studio-page-glow pointer-events-none absolute inset-0" />
        <div aria-hidden className="paper-dots pointer-events-none absolute inset-0 opacity-35 [mask-image:radial-gradient(70%_60%_at_50%_35%,black,transparent)]" />

        <div className="rise-in relative flex w-full min-w-0 max-w-[27rem] flex-col gap-6">
          <div className="flex flex-col gap-5 lg:hidden">
            <BrandLockup />
            <div className="stage-panel p-5">
              <p className="font-heading text-3xl leading-[1.04] font-semibold tracking-[-0.04em] text-white">
                Rehearse the interview{" "}
                <span className="block text-stage-mint">before it counts.</span>
              </p>
              <p className="mt-3 text-sm leading-relaxed text-stage-secondary">
                Adaptive technical interviews, evidence-backed feedback, and a report you can act on.
              </p>
              <div className="mt-4 flex flex-wrap items-center gap-x-3 gap-y-1 border-t border-white/10 pt-4 text-xs text-stage-secondary">
                <span className="inline-flex items-center gap-1.5 whitespace-nowrap text-stage-mint">
                  <span className="size-1.5 rounded-full bg-stage-mint-strong" />
                  Live rehearsal
                </span>
                <span className="inline-flex items-center gap-1.5 whitespace-nowrap">
                  <span aria-hidden className="text-white/30">
                    ·
                  </span>
                  Evidence-backed report
                </span>
              </div>
            </div>
          </div>

          <div className="rounded-modal border border-border bg-surface/95 p-6 shadow-[var(--shadow-floating)] backdrop-blur sm:p-8">
            <div className="flex flex-col gap-3">
              <span className="inline-flex w-fit items-center gap-1.5 rounded-full border border-border bg-background/80 px-2.5 py-1 text-xs font-medium text-text-secondary">
                <ShieldCheck aria-hidden className="size-3.5 text-primary" />
                Public sign-up
              </span>
              <div className="flex flex-col gap-1.5">
                <h1 className="font-heading text-4xl leading-tight font-semibold tracking-[-0.04em] text-text-primary">
                  Sign in or create an account
                </h1>
                <p className="text-sm leading-relaxed text-text-secondary">
                  Use any verified Google account to create your own private workspace and keep your sessions and reports together.
                </p>
              </div>
            </div>

            <div className="mt-6 flex flex-col gap-4">
              {failed && (
                <p
                  role="alert"
                  className="rounded-field border border-danger/30 bg-danger/5 px-3 py-2 text-sm text-danger dark:border-danger/50 dark:bg-danger/10"
                >
                  Sign-in didn&apos;t work. Please try again.
                </p>
              )}

              {inAppBrowser && <InAppBrowserNotice openIn={inAppBrowser.openIn} returnUrl={returnUrl} />}

              {/* Stays usable inside another app, in case the browser was recognized wrongly. */}
              <a
                href={`/auth/login?returnUrl=${encodeURIComponent(returnUrl)}`}
                className={cn(buttonVariants({ variant: inAppBrowser ? "outline" : "default" }), "w-full")}
              >
                <svg
                  aria-hidden
                  viewBox="0 0 48 48"
                  className="size-5 shrink-0 rounded-full bg-white p-0.5"
                >
                  <path
                    fill="#EA4335"
                    d="M24 9.5c3.54 0 6.71 1.22 9.21 3.6l6.85-6.85C35.9 2.38 30.47 0 24 0 14.62 0 6.51 5.38 2.56 13.22l7.98 6.19C12.43 13.72 17.74 9.5 24 9.5z"
                  />
                  <path
                    fill="#4285F4"
                    d="M46.98 24.55c0-1.57-.15-3.09-.38-4.55H24v9.02h12.94c-.58 2.96-2.26 5.48-4.78 7.18l7.73 6c4.51-4.18 7.09-10.36 7.09-17.65z"
                  />
                  <path
                    fill="#FBBC05"
                    d="M10.53 28.59c-.48-1.45-.76-2.99-.76-4.59s.27-3.14.76-4.59l-7.98-6.19C.92 16.46 0 20.12 0 24c0 3.88.92 7.54 2.56 10.78l7.97-6.19z"
                  />
                  <path
                    fill="#34A853"
                    d="M24 48c6.48 0 11.93-2.13 15.89-5.81l-7.73-6c-2.15 1.45-4.92 2.3-8.16 2.3-6.26 0-11.57-4.22-13.47-9.91l-7.98 6.19C6.51 42.62 14.62 48 24 48z"
                  />
                </svg>
                Continue with Google
              </a>

              <SampleReportLink className="self-center" />

              <p className="text-sm leading-relaxed text-text-muted">
                Your content stays private to your account. If you show yourself on leaderboards, other signed-in users see your leaderboard name and results. Read the{" "}
                <a
                  href="/privacy"
                  className="tap-link font-medium text-primary underline-offset-2 hover:underline"
                >
                  privacy and data-use notice
                </a>
                . You can delete every interview, document and setting at any time.
              </p>
            </div>
          </div>

          <p className="text-center text-sm text-text-muted">
            Built for focused, private interview practice.
          </p>
        </div>
      </section>
    </main>
  );
}

