"use client";

import React from "react";
import { ArrowDownRight, ArrowUpRight, AlertCircle } from "lucide-react";
import type { MetricValue } from "@/lib/types";

interface KpiCardProps {
  title: string;
  metric: MetricValue<number>;
  changePercent: number | null;
  format?: "number" | "percent" | "score";
  invertTrendColor?: boolean;
  icon: React.ReactNode;
}

export function KpiCard({
  title,
  metric,
  changePercent,
  format = "number",
  invertTrendColor = false,
  icon,
}: KpiCardProps) {
  const formatVal = (val: number) => {
    if (format === "percent") return `${val.toFixed(2)}%`;
    if (format === "score") return val.toFixed(1);
    return val.toLocaleString();
  };

  const isPositive = (changePercent ?? 0) >= 0;
  const isGood = invertTrendColor ? !isPositive : isPositive;

  return (
    <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-5 shadow-sm hover:shadow-md transition-shadow">
      <div className="flex items-center justify-between mb-3">
        <span className="text-xs font-medium uppercase tracking-wider text-slate-500 dark:text-slate-400">
          {title}
        </span>
        <div className="p-2 rounded-lg bg-indigo-50 dark:bg-indigo-950/50 text-indigo-600 dark:text-indigo-400">
          {icon}
        </div>
      </div>

      {metric.isAvailable && metric.value !== null ? (
        <>
          <div className="text-2xl font-bold tracking-tight text-slate-900 dark:text-white">
            {formatVal(metric.value)}
          </div>
          {changePercent !== null && (
            <div className="mt-2 flex items-center gap-1.5 text-xs">
              <span
                className={`inline-flex items-center gap-0.5 font-semibold px-1.5 py-0.5 rounded ${
                  isGood
                    ? "bg-emerald-50 text-emerald-700 dark:bg-emerald-950/60 dark:text-emerald-300"
                    : "bg-rose-50 text-rose-700 dark:bg-rose-950/60 dark:text-rose-300"
                }`}
              >
                {isPositive ? <ArrowUpRight className="h-3.5 w-3.5" /> : <ArrowDownRight className="h-3.5 w-3.5" />}
                {Math.abs(changePercent).toFixed(1)}%
              </span>
              <span className="text-slate-500 dark:text-slate-400">vs previous period</span>
            </div>
          )}
        </>
      ) : (
        <div className="mt-1 flex items-start gap-2 text-amber-700 dark:text-amber-300 bg-amber-50 dark:bg-amber-950/40 rounded-lg p-2.5 text-xs">
          <AlertCircle className="h-4 w-4 shrink-0 mt-0.5" />
          <div>
            <div className="font-semibold">Unavailable</div>
            <div className="text-[11px] opacity-90">
              {metric.unavailableReason || "Metric not provided by active data source."}
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
