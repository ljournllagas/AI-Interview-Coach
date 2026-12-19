"use client";

import { createContext, useCallback, useContext, useState } from "react";

import { getBootstrap, invalidateBootstrap, type AiAccess } from "@/lib/api/client";

type AiAccessContextValue = {
  aiAccess: AiAccess;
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
  refreshAiAccess: async () => null,
  setAiAccess: () => undefined,
});

export function AiAccessProvider({
  initialAiAccess,
  children,
}: {
  initialAiAccess?: AiAccess;
  children: React.ReactNode;
}) {
  const [aiAccess, setAiAccess] = useState<AiAccess>(initialAiAccess ?? defaultAccess);

  const refreshAiAccess = useCallback(async () => {
    invalidateBootstrap();
    try {
      const bootstrap = await getBootstrap();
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
    <AiAccessContext.Provider value={{ aiAccess, refreshAiAccess, setAiAccess }}>
      {children}
    </AiAccessContext.Provider>
  );
}

export function useAiAccess() {
  return useContext(AiAccessContext);
}
