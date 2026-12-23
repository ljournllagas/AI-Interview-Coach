"use client";

import { useEffect } from "react";

import { useWhatsNew } from "./whats-new-provider";

export function MarkSeen() {
  const { markSeen } = useWhatsNew();

  useEffect(() => markSeen(), [markSeen]);

  return null;
}
