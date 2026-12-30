"use client";

import React, { useEffect, useState } from "react";
import { Lightbulb, ArrowRight, RefreshCw } from "lucide-react";
import { apiClient } from "@/lib/api";
import type { MarketingInsight } from "@/lib/types";
import { MockDataBanner } from "@/components/MockDataBanner";

const PRIORITY_LABELS = ["Low", "Medium", "High", "Critical"];
const PRIORITY_CLASSES = [
  "bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-300",
  "bg-sky-50 text-sky-700 dark:bg-sky-950/60 dark:text-sky-300",
  "bg-amber-50 text-amber-700 dark:bg-amber-950/60 dark:text-amber-300",
  "bg-rose-50 text-rose-700 dark:bg-rose-950/60 dark:text-rose-300",
];

export default function InsightsPage() {
  const [insights, setInsights] = useState<MarketingInsight[]>([]);
  const [loading, setLoading] = useState(true);

  const load = async () => {
    setLoading(true);
    try {
      setInsights(await apiClient.getInsights());
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    apiClient
      .getInsights()
      .then(setInsights)
      .finally(() => setLoading(false));
  }, []);

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-bold tracking-tight">AI Marketing Insights</h1>
          <p className="text-sm text-slate-500 dark:text-slate-400 mt-1">
            Evidence-based marketing trends, anomalies, and conversion bottlenecks.
          </p>
        </div>
        <button
          onClick={load}
          disabled={loading}
          className="inline-flex items-center gap-1.5 px-3 py-2 rounded-lg bg-white dark:bg-slate-900 border border-slate-200 dark:border-slate-800 text-sm font-medium shadow-sm"
        >
          <RefreshCw className={`h-4 w-4 ${loading ? "animate-spin" : ""}`} /> Refresh
        </button>
      </div>

      {insights[0]?.isMockData && <MockDataBanner providerName="MockAnalyticsProvider" />}

      <div className="grid grid-cols-1 gap-4">
        {insights.map((ins) => (
          <div key={ins.id} className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-5 shadow-sm space-y-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="flex items-center gap-2">
                <Lightbulb className="h-4 w-4 text-indigo-600 dark:text-indigo-400" />
                <h2 className="text-base font-semibold">{ins.title}</h2>
              </div>
              <div className="flex items-center gap-2 text-xs">
                <span className={`px-2 py-0.5 rounded-full font-medium ${PRIORITY_CLASSES[ins.priority] ?? PRIORITY_CLASSES[1]}`}>
                  {PRIORITY_LABELS[ins.priority] ?? "Medium"} Priority
                </span>
                <span className="px-2 py-0.5 rounded-full bg-slate-100 dark:bg-slate-800 text-slate-600 dark:text-slate-300">
                  Confidence: {Math.round(ins.confidence * 100)}%
                </span>
              </div>
            </div>

            <p className="text-sm text-slate-700 dark:text-slate-300">{ins.description}</p>

            <div className="grid grid-cols-1 md:grid-cols-2 gap-3 text-xs">
              <div className="rounded-lg bg-slate-50 dark:bg-slate-950/60 border border-slate-200 dark:border-slate-800 p-3">
                <div className="font-semibold text-slate-500 mb-1">Supporting Evidence ({ins.reportingPeriod})</div>
                <div className="font-mono text-slate-700 dark:text-slate-300">{ins.supportingAnalytics}</div>
              </div>
              <div className="rounded-lg bg-emerald-50/70 dark:bg-emerald-950/30 border border-emerald-200 dark:border-emerald-900 p-3">
                <div className="font-semibold text-emerald-800 dark:text-emerald-300 mb-1 flex items-center gap-1">
                  <ArrowRight className="h-3.5 w-3.5" /> Recommended Action
                </div>
                <div className="text-slate-700 dark:text-slate-300">{ins.recommendedAction}</div>
              </div>
            </div>
          </div>
        ))}
      </div>
    </div>
  );
}
