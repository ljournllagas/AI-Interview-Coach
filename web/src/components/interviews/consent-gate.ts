"use client";

import { useCallback, useRef, useState } from "react";

import { getBootstrap } from "@/lib/api/client";
import { withConsent } from "@/lib/consent/with-consent";

/** Runs an AI call, letting the user accept the notice before one retry. */
export function runWithConsent<T>(
  call: () => Promise<T>,
  openConsentModal: () => Promise<boolean>,
): Promise<T | undefined> {
  return withConsent(call, openConsentModal);
}

/** Modal state for the ConsentModal the caller renders, matching the bootstrap notice version. */
export function useConsentGate() {
  const [open, setOpen] = useState(false);
  const [version, setVersion] = useState("");
  const pending = useRef<((accepted: boolean) => void) | null>(null);

  const openConsentModal = useCallback(async () => {
    setVersion((await getBootstrap()).consentVersion);
    setOpen(true);

    pending.current?.(false);
    return new Promise<boolean>((resolve) => {
      pending.current = resolve;
    });
  }, []);

  const onResult = useCallback((accepted: boolean) => {
    setOpen(false);
    pending.current?.(accepted);
    pending.current = null;
  }, []);

  const run = useCallback(
    <T,>(call: () => Promise<T>) => runWithConsent(call, openConsentModal),
    [openConsentModal],
  );

  return { run, consent: { version, open, onResult } };
}
