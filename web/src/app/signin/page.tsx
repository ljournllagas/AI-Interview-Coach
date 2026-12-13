import { BarChart3, FileCheck2, Lock } from "lucide-react";

import { ThemeToggle } from "@/components/app-shell/header";
import { buttonVariants } from "@/components/ui/button";
import { SignalWave } from "@/components/ui/signal-wave";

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
    title: "Built for .NET and AI roles",
    body: "Adaptive sessions across the competencies that actually get assessed.",
  },
  {
    icon: FileCheck2,
    title: "Evidence, not vibes",
    body: "Every score comes with the evidence behind it and the next practice step.",
  },
  {
    icon: Lock,
    title: "Private by default",
    body: "Transcripts are stored as text. Audio is never retained.",
  },
];

function BrandLockup() {
  return (
    <span className="flex items-center gap-2.5">
      <span
        aria-hidden
        className="grid size-9 place-items-center overflow-hidden rounded-[10px] [background:linear-gradient(135deg,var(--palette-mint-300),var(--palette-cyan-400))] shadow-[0_8px_24px_-10px_var(--palette-mint-500)]"
      >
        <span className="flex h-3.5 items-center gap-[2px]">
          <span className="w-[2px] rounded-full bg-[var(--palette-neutral-950)]/80 [height:6px]" />
          <span className="w-[2px] rounded-full bg-[var(--palette-neutral-950)] [height:13px]" />
          <span className="w-[2px] rounded-full bg-[var(--palette-neutral-950)]/80 [height:8px]" />
        </span>
      </span>
      <span className="font-heading text-sm font-semibold text-[var(--palette-neutral-50)]">
        AI Interview Coach
      </span>
    </span>
  );
}

export default async function SignInPage({ searchParams }: SignInPageProps) {
  const params = await searchParams;
  const returnUrl = localPath(params.returnUrl);
  const failed = typeof params.error === "string";

  return (
    <main className="relative grid min-h-screen bg-background lg:grid-cols-[1.08fr_1fr]">
      <div className="absolute top-4 right-4 z-20">
        <ThemeToggle />
      </div>

      {/* The studio hero stays dark in both themes: it sells the product, not the workspace. */}
      <section className="relative hidden flex-col justify-between overflow-hidden bg-[var(--palette-neutral-950)] p-12 lg:flex">
        <div
          aria-hidden
          className="absolute inset-0 opacity-[0.16] [background-image:linear-gradient(to_right,var(--palette-mint-400)_1px,transparent_1px),linear-gradient(to_bottom,var(--palette-mint-400)_1px,transparent_1px)] [background-size:56px_56px] [mask-image:radial-gradient(70%_60%_at_30%_20%,black,transparent)]"
        />
        <div
          aria-hidden
          className="absolute -top-32 -left-24 size-[26rem] rounded-full bg-[var(--palette-mint-500)]/25 blur-[110px]"
        />
        <div
          aria-hidden
          className="absolute -right-20 bottom-0 size-[22rem] rounded-full bg-[var(--palette-cyan-500)]/20 blur-[110px]"
        />

        <div className="relative">
          <BrandLockup />
        </div>

        <div className="relative flex max-w-lg flex-col gap-8">
          <div className="flex flex-col gap-4">
            <p className="flex items-center gap-2 text-xs font-semibold tracking-[0.14em] text-[var(--palette-mint-300)] uppercase">
              <span
                aria-hidden
                className="size-1.5 rounded-full bg-[var(--palette-mint-400)] shadow-[0_0_10px_var(--palette-mint-400)]"
              />
              Interview practice for engineers
            </p>
            <p className="font-heading text-4xl leading-[1.05] font-semibold text-balance text-[var(--palette-neutral-50)]">
              Prepare the way the interview actually works.
            </p>
            <p className="text-[var(--palette-neutral-300)]">
              Adaptive technical interviews, evidence-backed feedback, and a report you can act on.
            </p>
          </div>

          <div className="flex flex-col gap-2 rounded-[var(--radius-card)] border border-white/10 bg-white/[0.04] p-3 backdrop-blur">
            <div className="h-12">
              <SignalWave count={56} seed={23} active />
            </div>
            <div className="flex items-center justify-between px-1">
              <span className="text-xs font-semibold tracking-[0.16em] text-[var(--palette-neutral-400)] uppercase">
                Coaching signal · preview
              </span>
            </div>
          </div>

          <ul className="flex flex-col gap-5">
            {highlights.map(({ icon: Icon, title, body }) => (
              <li key={title} className="flex gap-3">
                <span className="grid size-9 shrink-0 place-items-center rounded-full border border-[var(--palette-mint-500)]/40 bg-[var(--palette-mint-500)]/15 text-[var(--palette-mint-300)]">
                  <Icon aria-hidden className="size-4" />
                </span>
                <span className="flex flex-col gap-0.5">
                  <span className="text-sm font-medium text-[var(--palette-neutral-100)]">{title}</span>
                  <span className="text-sm text-[var(--palette-neutral-400)]">{body}</span>
                </span>
              </li>
            ))}
          </ul>
        </div>

        <p className="relative text-xs text-[var(--palette-neutral-500)]">
          Built for focused, private interview practice.
        </p>
      </section>

      <section className="relative flex items-center justify-center bg-background p-6">
        <div
          aria-hidden
          className="pointer-events-none absolute inset-0 bg-[radial-gradient(60%_50%_at_50%_0%,color-mix(in_srgb,var(--palette-mint-400)_10%,transparent),transparent_70%)]"
        />
        <div className="rise-in relative flex w-full max-w-sm flex-col gap-6">
          <div className="flex items-center gap-2.5 lg:hidden">
            <span
              aria-hidden
              className="grid size-9 place-items-center overflow-hidden rounded-[10px] [background:linear-gradient(135deg,var(--palette-mint-300),var(--palette-cyan-400))]"
            >
              <span className="flex h-3.5 items-center gap-[2px]">
                <span className="w-[2px] rounded-full bg-[var(--palette-neutral-950)]/80 [height:6px]" />
                <span className="w-[2px] rounded-full bg-[var(--palette-neutral-950)] [height:13px]" />
                <span className="w-[2px] rounded-full bg-[var(--palette-neutral-950)]/80 [height:8px]" />
              </span>
            </span>
            <span className="font-heading text-sm font-semibold text-text-primary">
              AI Interview Coach
            </span>
          </div>

          <div className="flex flex-col gap-2">
            <h1 className="font-heading text-3xl font-semibold text-text-primary">Sign in</h1>
            <p className="text-sm text-text-secondary">
              Use your Google account to keep your sessions and reports together.
            </p>
          </div>

          {failed && (
            <p
              role="alert"
              className="rounded-[var(--radius-control)] border border-danger/30 bg-danger/5 dark:border-danger/50 dark:bg-danger/10 px-3 py-2 text-sm text-danger"
            >
              Sign-in didn&apos;t work. Please try again.
            </p>
          )}

          <a
            href={`/auth/login?returnUrl=${encodeURIComponent(returnUrl)}`}
            className={buttonVariants({ size: "lg", className: "h-12 w-full rounded-[var(--radius-pill)]" })}
          >
            <span
              aria-hidden
              className="grid size-5 place-items-center rounded-full bg-white text-xs font-bold text-[#4285F4]"
            >
              G
            </span>
            Sign in with Google
          </a>

          <p className="text-xs text-text-muted">
            Your transcripts stay private to this workspace. Read the{" "}
            <a href="/privacy" className="font-medium text-primary underline-offset-2 hover:underline">
              privacy and data-use notice
            </a>
            . You can delete every interview, document and setting at any time.
          </p>
        </div>
      </section>
    </main>
  );
}
