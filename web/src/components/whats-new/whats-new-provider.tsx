"use client";

import { createContext, useCallback, useContext, useMemo, useState } from "react";

import { apiFetch } from "@/lib/api/client";
import { latestUpdate } from "@/lib/whats-new/updates";

const WhatsNewContext = createContext<{ unread: boolean; markSeen: () => void }>({
  unread: false,
  markSeen: () => {},
});

// Outlives a new mount of the layout, so a failed save stays hidden until the next page load.
let seen = false;

export function WhatsNewProvider({
  initialUnread,
  children,
}: {
  initialUnread: boolean;
  children: React.ReactNode;
}) {
  const [unread, setUnread] = useState(initialUnread && !seen);

  const markSeen = useCallback(() => {
    if (!unread || seen) return;
    seen = true;
    setUnread(false);
    apiFetch("/api/v1/settings", {
      method: "PUT",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ whatsNewSeenId: latestUpdate.id }),
    }).catch(() => {});
  }, [unread]);

  const value = useMemo(() => ({ unread, markSeen }), [unread, markSeen]);

  return <WhatsNewContext.Provider value={value}>{children}</WhatsNewContext.Provider>;
}

export function useWhatsNew() {
  return useContext(WhatsNewContext);
}
