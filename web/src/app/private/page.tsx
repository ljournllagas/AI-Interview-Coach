import Link from "next/link";

export default function PrivatePage() {
  return (
    <main className="flex min-h-screen flex-col items-center justify-center gap-4 p-6 text-center">
      <h1 className="font-heading text-3xl leading-tight font-semibold text-text-primary">This app is private</h1>
      <p className="text-sm text-text-secondary">
        Only the account this app was set up for can sign in.
      </p>
      <Link href="/signin" className="text-sm text-primary underline-offset-4 hover:underline">
        Back to sign in
      </Link>
    </main>
  );
}
