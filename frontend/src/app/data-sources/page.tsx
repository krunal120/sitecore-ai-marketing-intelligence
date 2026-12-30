"use client";

import React, { useEffect, useState } from "react";
import { CheckCircle2, AlertTriangle, XCircle, HelpCircle, RefreshCw, ShieldCheck } from "lucide-react";
import { apiClient } from "@/lib/api";
import type { DiagnosticsOverview } from "@/lib/types";

function StatusBadge({ status }: { status: number }) {
  switch (status) {
    case 0:
      return (
        <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-medium bg-emerald-50 text-emerald-700 dark:bg-emerald-950/60 dark:text-emerald-300">
          <CheckCircle2 className="h-3.5 w-3.5" /> Healthy
        </span>
      );
    case 1:
      return (
        <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-medium bg-amber-50 text-amber-700 dark:bg-amber-950/60 dark:text-amber-300">
          <AlertTriangle className="h-3.5 w-3.5" /> Degraded
        </span>
      );
    case 2:
      return (
        <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-medium bg-rose-50 text-rose-700 dark:bg-rose-950/60 dark:text-rose-300">
          <XCircle className="h-3.5 w-3.5" /> Unavailable
        </span>
      );
    default:
      return (
        <span className="inline-flex items-center gap-1 px-2 py-0.5 rounded-full text-xs font-medium bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-300">
          <HelpCircle className="h-3.5 w-3.5" /> Not Configured
        </span>
      );
  }
}

export default function DataSourcesPage() {
  const [diag, setDiag] = useState<DiagnosticsOverview | null>(null);
  const [loading, setLoading] = useState(true);

  const load = async () => {
    setLoading(true);
    try {
      const res = await apiClient.getDiagnostics();
      setDiag(res);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    apiClient
      .getDiagnostics()
      .then(setDiag)
      .finally(() => setLoading(false));
  }, []);

  return (
    <div className="space-y-6">
      <div className="flex items-center justify-between">
        <div>
          <h1 className="text-2xl font-bold tracking-tight">Data Sources &amp; Connection Diagnostics</h1>
          <p className="text-sm text-slate-500 dark:text-slate-400 mt-1">
            Live connectivity status for the Application SQL DB, Sitecore XP 10.5 read-only resources, and OpenAI.
          </p>
        </div>
        <button
          onClick={load}
          disabled={loading}
          className="inline-flex items-center gap-1.5 px-3 py-2 rounded-lg bg-white dark:bg-slate-900 border border-slate-200 dark:border-slate-800 text-sm font-medium hover:bg-slate-50 dark:hover:bg-slate-800 shadow-sm"
        >
          <RefreshCw className={`h-4 w-4 ${loading ? "animate-spin" : ""}`} />
          <span>Run Diagnostics</span>
        </button>
      </div>

      {diag && (
        <>
          <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
            <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-4">
              <div className="text-xs text-slate-500 dark:text-slate-400">Active Analytics Provider</div>
              <div className="text-sm font-semibold mt-1">{diag.activeProvider}</div>
            </div>
            <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-4">
              <div className="text-xs text-slate-500 dark:text-slate-400">Environment</div>
              <div className="text-sm font-semibold mt-1">{diag.environmentName}</div>
            </div>
            <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-4">
              <div className="text-xs text-slate-500 dark:text-slate-400">Last Checked (UTC)</div>
              <div className="text-sm font-semibold mt-1">{new Date(diag.checkedAtUtc).toLocaleString()}</div>
            </div>
          </div>

          <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 overflow-hidden shadow-sm">
            <table className="w-full text-left text-sm">
              <thead className="bg-slate-50 dark:bg-slate-800/50 border-b border-slate-200 dark:border-slate-800 text-xs text-slate-500">
                <tr>
                  <th className="px-5 py-3 font-medium">Data Source</th>
                  <th className="px-5 py-3 font-medium">Access Mode</th>
                  <th className="px-5 py-3 font-medium">Status</th>
                  <th className="px-5 py-3 font-medium">Latency</th>
                  <th className="px-5 py-3 font-medium">Details</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100 dark:divide-slate-800 text-xs">
                {diag.sources.map((s) => (
                  <tr key={s.name}>
                    <td className="px-5 py-3.5 font-medium text-slate-900 dark:text-slate-100">{s.name}</td>
                    <td className="px-5 py-3.5">
                      {s.isReadOnly ? (
                        <span className="inline-flex items-center gap-1 text-emerald-700 dark:text-emerald-400 font-medium">
                          <ShieldCheck className="h-3.5 w-3.5" /> Read-Only
                        </span>
                      ) : (
                        <span className="text-slate-600 dark:text-slate-300">Read / Write (App Owned)</span>
                      )}
                    </td>
                    <td className="px-5 py-3.5">
                      <StatusBadge status={s.status} />
                    </td>
                    <td className="px-5 py-3.5 font-mono">{s.latencyMs} ms</td>
                    <td className="px-5 py-3.5 text-slate-500 dark:text-slate-400">{s.message}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </div>
  );
}
