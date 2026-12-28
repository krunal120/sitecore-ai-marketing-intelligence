"use client";

import React, { useEffect, useState } from "react";
import { FileSpreadsheet, Printer } from "lucide-react";
import { apiClient } from "@/lib/api";
import type { GeneratedReport } from "@/lib/types";
import { MockDataBanner } from "@/components/MockDataBanner";

export default function ReportsPage() {
  const [reportType, setReportType] = useState("monthly");
  const [preset, setPreset] = useState("last_30_days");
  const [report, setReport] = useState<GeneratedReport | null>(null);

  useEffect(() => {
    apiClient.getReportSummary(reportType, preset).then(setReport);
  }, [reportType, preset]);

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold tracking-tight">Reports &amp; Executive Summaries</h1>
          <p className="text-sm text-slate-500 dark:text-slate-400 mt-1">
            Structured marketing summaries traceable to validated analytics metrics.
          </p>
        </div>

        <div className="flex items-center gap-2">
          <select
            value={reportType}
            onChange={(e) => setReportType(e.target.value)}
            className="text-sm bg-white dark:bg-slate-900 border border-slate-200 dark:border-slate-800 rounded-lg px-3 py-1.5"
          >
            <option value="daily">Daily Summary</option>
            <option value="weekly">Weekly Analytics</option>
            <option value="monthly">Monthly Performance</option>
          </select>

          <select
            value={preset}
            onChange={(e) => setPreset(e.target.value)}
            className="text-sm bg-white dark:bg-slate-900 border border-slate-200 dark:border-slate-800 rounded-lg px-3 py-1.5"
          >
            <option value="last_7_days">Last 7 days</option>
            <option value="last_30_days">Last 30 days</option>
            <option value="last_90_days">Last 90 days</option>
          </select>

          <button
            onClick={() => window.print()}
            className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg bg-indigo-600 hover:bg-indigo-700 text-white text-sm font-medium"
          >
            <Printer className="h-4 w-4" /> Print / Save PDF
          </button>
        </div>
      </div>

      {report?.isMockData && <MockDataBanner providerName="MockAnalyticsProvider" />}

      {report && (
        <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-6 shadow-sm space-y-5">
          <div className="flex items-center justify-between border-b border-slate-200 dark:border-slate-800 pb-4">
            <div className="flex items-center gap-2.5">
              <FileSpreadsheet className="h-5 w-5 text-indigo-600" />
              <div>
                <h2 className="text-lg font-bold">{report.title}</h2>
                <p className="text-xs text-slate-500">Period: {report.reportingPeriod}</p>
              </div>
            </div>
            <span className="text-xs text-slate-400">Generated {new Date(report.generatedAtUtc).toLocaleString()}</span>
          </div>

          <p className="text-sm leading-relaxed text-slate-700 dark:text-slate-300">{report.executiveSummary}</p>

          <div>
            <h3 className="text-sm font-semibold mb-2">Key Insights</h3>
            <ul className="space-y-1.5 text-xs text-slate-600 dark:text-slate-300 list-disc pl-5">
              {report.insights.map((ins) => (
                <li key={ins.id}>
                  <span className="font-semibold">{ins.title}:</span> {ins.recommendedAction}
                </li>
              ))}
            </ul>
          </div>
        </div>
      )}
    </div>
  );
}
