import { SignOutButton } from "@/components/app-shell/sign-out-button";

export function AccountSection({ email }: { email: string }) {
  return (
    <div className="flex flex-col gap-4">
      <p className="text-sm text-text-secondary">
        Signed in as <span className="font-medium text-text-primary">{email}</span>
      </p>
      <div>
        <SignOutButton showLabel />
      </div>
    </div>
  );
}
