"use client";

import React from "react";
import { FlaskConical } from "lucide-react";

export function MockDataBanner({ providerName }: { providerName: string }) {
  return (
    <div className="mb-6 flex items-start sm:items-center gap-3 rounded-xl border border-amber-300 bg-amber-50/90 dark:border-amber-800 dark:bg-amber-950/40 px-4 py-3 text-amber-900 dark:text-amber-200">
      <FlaskConical className="h-5 w-5 shrink-0 text-amber-600 dark:text-amber-400 mt-0.5 sm:mt-0" />
      <div className="text-xs sm:text-sm">
        <span className="font-semibold">Mock Analytics Mode Active:</span>{" "}
        Displaying simulated Sitecore XP 10.5 data via <code className="font-mono text-xs px-1 py-0.5 rounded bg-amber-100 dark:bg-amber-900/60">{providerName}</code>.
        Switch <code className="font-mono text-xs">Analytics:Provider</code> to <code className="font-mono text-xs">Sitecore</code> in Staging/Production for live data.
      </div>
    </div>
  );
}
