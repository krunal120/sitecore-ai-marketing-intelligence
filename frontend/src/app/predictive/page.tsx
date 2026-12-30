"use client";

import React, { useEffect, useState } from "react";
import { TrendingUp, AlertCircle, Cpu } from "lucide-react";
import {
  ResponsiveContainer,
  AreaChart,
  Area,
  XAxis,
  YAxis,
  CartesianGrid,
  Tooltip,
} from "recharts";
import { apiClient } from "@/lib/api";
import type { PredictiveForecast } from "@/lib/types";
import { MockDataBanner } from "@/components/MockDataBanner";

export default function PredictivePage() {
  const [horizon, setHorizon] = useState(14);
  const [data, setData] = useState<PredictiveForecast | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    let active = true;
    apiClient
      .getPredictiveForecast(horizon)
      .then((res) => {
        if (active) setData(res);
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, [horizon]);

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-bold tracking-tight">Predictive Analytics</h1>
          <p className="text-sm text-slate-500 dark:text-slate-400 mt-1">
            Traffic &amp; conversion forecasting powered by Python scikit-learn with holdout validation metrics.
          </p>
        </div>

        <select
          value={horizon}
          onChange={(e) => {
            setLoading(true);
            setHorizon(Number(e.target.value));
          }}
          className="text-sm bg-white dark:bg-slate-900 border border-slate-200 dark:border-slate-800 rounded-lg px-3 py-1.5"
        >
          <option value={7}>7-day forecast</option>
          <option value={14}>14-day forecast</option>
          <option value={30}>30-day forecast</option>
        </select>
      </div>

      {data?.isMockData && <MockDataBanner providerName="MockAnalyticsProvider" />}

      {loading ? (
        <div className="h-64 rounded-xl bg-slate-200/70 dark:bg-slate-800/70 animate-pulse" />
      ) : (
        data && (
          <>
            <div className="grid grid-cols-1 sm:grid-cols-4 gap-4">
              <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-4">
                <div className="text-xs text-slate-500">Model Version</div>
                <div className="text-sm font-semibold mt-1 flex items-center gap-1.5">
                  <Cpu className="h-4 w-4 text-indigo-600" /> {data.modelVersion}
                </div>
              </div>
              <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-4">
                <div className="text-xs text-slate-500">Engine</div>
                <div className="text-sm font-semibold mt-1">
                  {data.usedPythonEngine ? "Python scikit-learn" : "Baseline Fallback"}
                </div>
              </div>
              <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-4">
                <div className="text-xs text-slate-500">Holdout MAE</div>
                <div className="text-sm font-semibold font-mono mt-1">
                  {data.evaluation.mae !== null ? `${data.evaluation.mae.toFixed(1)} visits` : "N/A"}
                </div>
              </div>
              <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-4">
                <div className="text-xs text-slate-500">Holdout R²</div>
                <div className="text-sm font-semibold font-mono mt-1">
                  {data.evaluation.r2 !== null ? data.evaluation.r2.toFixed(3) : "N/A"}
                </div>
              </div>
            </div>

            <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-5 shadow-sm">
              <div className="flex items-center gap-2 mb-4">
                <TrendingUp className="h-4 w-4 text-indigo-600" />
                <h2 className="text-base font-semibold">Projected Visits ({horizon} Days)</h2>
                <span className="text-xs text-slate-400">Training: {data.trainingPeriod}</span>
              </div>
              <div className="h-72 w-full">
                <ResponsiveContainer width="100%" height="100%">
                  <AreaChart data={data.forecast}>
                    <CartesianGrid strokeDasharray="3 3" stroke="#e2e8f0" vertical={false} />
                    <XAxis dataKey="date" tick={{ fontSize: 11 }} axisLine={false} tickLine={false} />
                    <YAxis tick={{ fontSize: 11 }} axisLine={false} tickLine={false} />
                    <Tooltip contentStyle={{ borderRadius: "0.75rem", fontSize: "12px" }} />
                    <Area type="monotone" dataKey="upperBoundVisits" name="Upper Bound" stroke="#cbd5e1" fill="#f1f5f9" />
                    <Area type="monotone" dataKey="predictedVisits" name="Predicted Visits" stroke="#4f46e5" strokeWidth={2} fill="#eef2ff" />
                    <Area type="monotone" dataKey="predictedConversions" name="Predicted Conversions" stroke="#10b981" strokeWidth={2} fill="transparent" />
                  </AreaChart>
                </ResponsiveContainer>
              </div>
            </div>

            <div className="rounded-xl border border-slate-200 dark:border-slate-800 bg-slate-50 dark:bg-slate-900/50 p-4 text-xs text-slate-600 dark:text-slate-400 space-y-1">
              <div className="font-semibold flex items-center gap-1.5 text-slate-700 dark:text-slate-300">
                <AlertCircle className="h-4 w-4" /> Model Limitations &amp; Validation Notes
              </div>
              {data.limitations.map((l, i) => (
                <div key={i}>• {l}</div>
              ))}
            </div>
          </>
        )
      )}
    </div>
  );
}
