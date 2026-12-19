"use client";

import { createContext, useCallback, useContext, useState } from "react";

import { getBootstrap, invalidateBootstrap, type AiAccess, type Bootstrap } from "@/lib/api/client";
import type { AiConsentStateValue } from "@/lib/ai/key-state";

type AiAccessContextValue = {
  aiAccess: AiAccess;
  aiConsentState: AiConsentStateValue;
  refreshAiAccess: () => Promise<AiAccess | null>;
  setAiAccess: (next: AiAccess) => void;
};

const defaultAccess: AiAccess = {
  keyState: "active",
  keySource: "personal",
  maskedKey: null,
  tier: "unknown",
  limitedMode: false,
  aiAvailable: true,
};

const AiAccessContext = createContext<AiAccessContextValue>({
  aiAccess: defaultAccess,
  aiConsentState: "current",
  refreshAiAccess: async () => null,
  setAiAccess: () => undefined,
});

export function AiAccessProvider({
  initialAiAccess,
  initialAiConsentState,
  children,
}: {
  initialAiAccess?: AiAccess;
  initialAiConsentState?: Bootstrap["aiConsentState"];
  children: React.ReactNode;
}) {
  const [aiAccess, setAiAccess] = useState<AiAccess>(initialAiAccess ?? defaultAccess);
  const [aiConsentState, setAiConsentState] = useState<AiConsentStateValue>(
    initialAiConsentState ?? "current",
  );

  const refreshAiAccess = useCallback(async () => {
    invalidateBootstrap();
    try {
      const bootstrap = await getBootstrap();
      if (bootstrap.aiConsentState) setAiConsentState(bootstrap.aiConsentState);
      if (bootstrap.aiAccess) {
        setAiAccess(bootstrap.aiAccess);
        return bootstrap.aiAccess;
      }
    } catch {
      // Keep the previous state; the next API error or reload refreshes it.
    }
    return null;
  }, []);

  return (
    <AiAccessContext.Provider
      value={{ aiAccess, aiConsentState, refreshAiAccess, setAiAccess }}
    >
      {children}
    </AiAccessContext.Provider>
  );
}

export function useAiAccess() {
  return useContext(AiAccessContext);
}
