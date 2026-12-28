"use client";

import React, { useEffect, useState } from "react";
import { ArrowRight, Route } from "lucide-react";
import { apiClient } from "@/lib/api";
import type { AnalyticsToolEnvelope, VisitorJourneySummary } from "@/lib/types";
import { MockDataBanner } from "@/components/MockDataBanner";

export default function JourneysPage() {
  const [env, setEnv] = useState<AnalyticsToolEnvelope<VisitorJourneySummary[]> | null>(null);

  useEffect(() => {
    apiClient.getJourneys().then(setEnv);
  }, []);

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight">Customer Journey Analyzer</h1>
        <p className="text-sm text-slate-500 dark:text-slate-400 mt-1">
          Common visitor page sequences, entry/exit points, and goal completion rates.
        </p>
      </div>

      {env?.isMockData && <MockDataBanner providerName={env.providerName} />}

      {env && (
        <div className="space-y-4">
          {env.data.map((j) => (
            <div key={j.journeyId} className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-5 shadow-sm space-y-3">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <div className="flex items-center gap-2 text-sm font-semibold">
                  <Route className="h-4 w-4 text-indigo-600 dark:text-indigo-400" />
                  <span>Entry: {j.entryPage}</span>
                  <span className="text-slate-400">•</span>
                  <span>Exit: {j.exitPage}</span>
                </div>
                <div className="flex items-center gap-3 text-xs">
                  <span className="font-mono">{j.visitorCount.toLocaleString()} visitors</span>
                  <span className={`px-2 py-0.5 rounded-full font-semibold ${
                    j.completionRatePercent >= 15
                      ? "bg-emerald-50 text-emerald-700 dark:bg-emerald-950/60 dark:text-emerald-300"
                      : "bg-amber-50 text-amber-700 dark:bg-amber-950/60 dark:text-amber-300"
                  }`}>
                    {j.completionRatePercent.toFixed(1)}% completion
                  </span>
                </div>
              </div>

              <div className="flex flex-wrap items-center gap-2">
                {j.pageSequence.map((step, idx) => (
                  <React.Fragment key={`${j.journeyId}-${idx}`}>
                    <span className="px-2.5 py-1 rounded-lg bg-slate-100 dark:bg-slate-800 font-mono text-xs">
                      {step}
                    </span>
                    {idx < j.pageSequence.length - 1 && <ArrowRight className="h-3.5 w-3.5 text-slate-400" />}
                  </React.Fragment>
                ))}
              </div>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
