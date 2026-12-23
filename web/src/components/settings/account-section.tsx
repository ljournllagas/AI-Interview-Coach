"use client";

import { SignOutButton } from "@/components/app-shell/sign-out-button";
import { DeleteAccountDialog } from "@/components/settings/delete-account-dialog";

export function AccountSection({ email }: { email: string }) {
  return (
    <div className="flex flex-col gap-4">
      <p className="text-sm text-text-secondary">
        Signed in as <span className="font-medium text-text-primary">{email}</span>
      </p>
      <div className="flex flex-wrap items-center gap-3">
        <a
          href="/api/v1/account/export"
          download
          className="tap-link inline-flex min-h-11 items-center rounded-field border border-border px-4 py-2 text-sm font-medium text-text-primary hover:bg-background"
        >
          Export my data
        </a>
        <SignOutButton showLabel />
      </div>
      <div className="border-t border-border pt-4">
        <DeleteAccountDialog email={email} />
      </div>
    </div>
  );
}
