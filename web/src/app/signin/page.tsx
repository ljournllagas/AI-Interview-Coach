import { buttonVariants } from "@/components/ui/button";

type SignInPageProps = {
  searchParams: Promise<Record<string, string | string[] | undefined>>;
};

/** Only a local path survives; the API sanitizes it again before redirecting. */
function localPath(value: string | string[] | undefined): string {
  if (typeof value !== "string") return "/";
  if (!value.startsWith("/") || value.startsWith("//") || value.includes("\\")) return "/";

  return value;
}

export default async function SignInPage({ searchParams }: SignInPageProps) {
  const params = await searchParams;
  const returnUrl = localPath(params.returnUrl);
  const failed = typeof params.error === "string";

  return (
    <main className="flex min-h-screen flex-col items-center justify-center gap-6 p-6 text-center">
      <h1 className="font-heading text-2xl font-semibold text-text-primary">AI Interview Coach</h1>

      {failed && (
        <p role="alert" className="text-sm text-danger">
          Sign-in didn&apos;t work. Please try again.
        </p>
      )}

      <a
        href={`/auth/login?returnUrl=${encodeURIComponent(returnUrl)}`}
        className={buttonVariants({ size: "lg" })}
      >
        Sign in with Google
      </a>
    </main>
  );
}
