"use client";

import React, { useEffect, useState } from "react";
import { Target, Sparkles } from "lucide-react";
import { apiClient } from "@/lib/api";
import type { MarketingOpportunity } from "@/lib/types";
import { MockDataBanner } from "@/components/MockDataBanner";

const STATUS_OPTIONS = [
  { value: 0, label: "New" },
  { value: 1, label: "Reviewed" },
  { value: 2, label: "In Progress" },
  { value: 3, label: "Completed" },
  { value: 4, label: "Dismissed" },
];

const PRIORITY_LABELS = ["Low", "Medium", "High", "Critical"];

export default function OpportunitiesPage() {
  const [items, setItems] = useState<MarketingOpportunity[]>([]);
  const [loading, setLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);

  useEffect(() => {
    apiClient
      .getOpportunities()
      .then(setItems)
      .finally(() => setLoading(false));
  }, []);

  const handleRefresh = async () => {
    setRefreshing(true);
    try {
      const fresh = await apiClient.refreshOpportunities();
      setItems(fresh);
    } finally {
      setRefreshing(false);
    }
  };

  const handleStatusChange = async (id: string, status: number) => {
    const updated = await apiClient.updateOpportunityStatus(id, status);
    setItems((prev) => prev.map((o) => (o.id === id ? updated : o)));
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold tracking-tight">AI Marketing Opportunity Finder</h1>
          <p className="text-sm text-slate-500 dark:text-slate-400 mt-1">
            Prioritized optimization opportunities with workflow status persisted in the application database.
          </p>
        </div>
        <button
          type="button"
          onClick={handleRefresh}
          disabled={refreshing || loading}
          className="inline-flex items-center gap-2 px-4 py-2 rounded-lg bg-indigo-600 hover:bg-indigo-700 disabled:opacity-50 text-white text-sm font-semibold shrink-0"
        >
          <Sparkles className="h-4 w-4" />
          {refreshing ? "Analyzing with AI..." : "Refresh AI Opportunities"}
        </button>
      </div>

      {items[0]?.isMockData && <MockDataBanner providerName="MockAnalyticsProvider" />}

      {loading ? (
        <div className="h-40 rounded-xl bg-slate-200/70 dark:bg-slate-800/70 animate-pulse" />
      ) : (
        <div className="space-y-4">
          {items.map((opp) => (
            <div key={opp.id} className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-5 shadow-sm">
              <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 mb-3">
                <div className="flex items-center gap-2">
                  <Target className="h-4 w-4 text-indigo-600 dark:text-indigo-400 shrink-0" />
                  <h2 className="text-base font-semibold">{opp.problemIdentified}</h2>
                </div>
                <div className="flex items-center gap-2">
                  <span className="text-xs px-2 py-0.5 rounded bg-slate-100 dark:bg-slate-800">
                    {PRIORITY_LABELS[opp.priority] ?? "Medium"}
                  </span>
                  <select
                    value={opp.status}
                    onChange={(e) => handleStatusChange(opp.id, Number(e.target.value))}
                    className="text-xs rounded-lg border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-950 px-2.5 py-1.5 font-medium"
                  >
                    {STATUS_OPTIONS.map((opt) => (
                      <option key={opt.value} value={opt.value}>
                        {opt.label}
                      </option>
                    ))}
                  </select>
                </div>
              </div>

              <div className="grid grid-cols-1 md:grid-cols-3 gap-3 text-xs">
                <div className="p-3 rounded-lg bg-slate-50 dark:bg-slate-950/60 border border-slate-200 dark:border-slate-800">
                  <div className="font-semibold text-slate-500 mb-1">Supporting Analytics</div>
                  <div className="font-mono">{opp.supportingAnalytics}</div>
                </div>
                <div className="p-3 rounded-lg bg-slate-50 dark:bg-slate-950/60 border border-slate-200 dark:border-slate-800">
                  <div className="font-semibold text-slate-500 mb-1">Business Impact</div>
                  <div>{opp.potentialBusinessImpact}</div>
                </div>
                <div className="p-3 rounded-lg bg-emerald-50/70 dark:bg-emerald-950/30 border border-emerald-200 dark:border-emerald-900">
                  <div className="font-semibold text-emerald-800 dark:text-emerald-300 mb-1">Recommended Action</div>
                  <div>{opp.recommendedAction}</div>
                </div>
              </div>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
