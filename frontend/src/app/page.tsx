"use client";

import React, { useEffect, useState, useCallback } from "react";
import {
  Users,
  Eye,
  MousePointerClick,
  Activity,
  TrendingDown,
  Target,
  Percent,
  Calendar,
  RefreshCw,
  AlertTriangle,
  Download,
} from "lucide-react";
import { apiClient } from "@/lib/api";
import type { DashboardOverview } from "@/lib/types";
import { KpiCard } from "@/components/KpiCard";
import { MockDataBanner } from "@/components/MockDataBanner";
import {
  TrafficTrendsChart,
  TrafficSourcesChart,
  DeviceDistributionChart,
  GeographicDistributionChart,
  GoalConversionsChart,
} from "@/components/DashboardCharts";

const PRESETS = [
  { value: "today", label: "Today" },
  { value: "yesterday", label: "Yesterday" },
  { value: "last_7_days", label: "Last 7 days" },
  { value: "last_30_days", label: "Last 30 days" },
  { value: "last_90_days", label: "Last 90 days" },
  { value: "last_12_months", label: "Last 12 months" },
  { value: "custom", label: "Custom range" },
];

export default function OverviewPage() {
  const [preset, setPreset] = useState("last_30_days");
  const [startDate, setStartDate] = useState("");
  const [endDate, setEndDate] = useState("");
  const [data, setData] = useState<DashboardOverview | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const fetchOverview = useCallback(async () => {
    if (preset === "custom" && (!startDate || !endDate)) return;
    setLoading(true);
    setError(null);
    try {
      const res = await apiClient.getDashboardOverview(preset, startDate, endDate);
      setData(res);
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to load dashboard overview.");
    } finally {
      setLoading(false);
    }
  }, [preset, startDate, endDate]);

  useEffect(() => {
    if (preset === "custom" && (!startDate || !endDate)) return;
    let active = true;
    apiClient
      .getDashboardOverview(preset, startDate, endDate)
      .then((res) => {
        if (active) {
          setData(res);
          setError(null);
        }
      })
      .catch((err) => {
        if (active) {
          setError(err instanceof Error ? err.message : "Failed to load dashboard overview.");
        }
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, [preset, startDate, endDate]);

  const exportCsv = () => {
    if (!data) return;
    const rows = [
      ["Section", "Name", "Metric", "Value"],
      ["KPI", "Total Visits", "Count", String(data.kpis.totalVisits.value ?? "Unavailable")],
      ["KPI", "Unique Visitors", "Count", String(data.kpis.uniqueVisitors.value ?? "Unavailable")],
      ["KPI", "Page Views", "Count", String(data.kpis.pageViews.value ?? "Unavailable")],
      ["KPI", "Avg Engagement", "Score", String(data.kpis.avgEngagementScore.value ?? "Unavailable")],
      ["KPI", "Goal Conversions", "Count", String(data.kpis.goalConversions.value ?? "Unavailable")],
      ...data.topPages.map((p) => ["Top Page", p.pageName, "Visits", String(p.visits)]),
      ...data.topCampaigns.map((c) => ["Campaign", c.campaignName, "Conversions", String(c.goalConversions)]),
    ];
    const csv = rows.map((r) => r.map((v) => `"${v.replace(/"/g, '""')}"`).join(",")).join("\n");
    const blob = new Blob([csv], { type: "text/csv;charset=utf-8;" });
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = `sitecore-analytics-${preset}.csv`;
    a.click();
    URL.revokeObjectURL(url);
  };

  return (
    <div className="space-y-6">
      {/* Header & Date Filter Bar */}
      <div className="flex flex-col md:flex-row md:items-center md:justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold tracking-tight">Executive Marketing Overview</h1>
          <p className="text-sm text-slate-500 dark:text-slate-400 mt-0.5">
            {data ? `Reporting period: ${data.reportingPeriodLabel}` : "Loading analytics..."}
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <div className="flex items-center gap-2 bg-white dark:bg-slate-900 border border-slate-200 dark:border-slate-800 rounded-lg px-3 py-1.5 shadow-sm">
            <Calendar className="h-4 w-4 text-slate-400" />
            <select
              value={preset}
              onChange={(e) => setPreset(e.target.value)}
              className="text-sm bg-transparent focus:outline-none text-slate-700 dark:text-slate-200"
            >
              {PRESETS.map((p) => (
                <option key={p.value} value={p.value} className="dark:bg-slate-900">
                  {p.label}
                </option>
              ))}
            </select>
          </div>

          {preset === "custom" && (
            <div className="flex items-center gap-2">
              <input
                type="date"
                value={startDate}
                onChange={(e) => setStartDate(e.target.value)}
                className="text-sm bg-white dark:bg-slate-900 border border-slate-200 dark:border-slate-800 rounded-lg px-2.5 py-1.5"
              />
              <span className="text-xs text-slate-400">to</span>
              <input
                type="date"
                value={endDate}
                onChange={(e) => setEndDate(e.target.value)}
                className="text-sm bg-white dark:bg-slate-900 border border-slate-200 dark:border-slate-800 rounded-lg px-2.5 py-1.5"
              />
            </div>
          )}

          <button
            onClick={fetchOverview}
            disabled={loading}
            className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg bg-white dark:bg-slate-900 border border-slate-200 dark:border-slate-800 text-sm font-medium hover:bg-slate-50 dark:hover:bg-slate-800 transition-colors shadow-sm"
          >
            <RefreshCw className={`h-4 w-4 ${loading ? "animate-spin" : ""}`} />
            <span>Refresh</span>
          </button>

          <button
            onClick={exportCsv}
            disabled={!data}
            className="inline-flex items-center gap-1.5 px-3 py-1.5 rounded-lg bg-indigo-600 hover:bg-indigo-700 disabled:opacity-50 text-white text-sm font-medium transition-colors shadow-sm"
          >
            <Download className="h-4 w-4" />
            <span>Export CSV</span>
          </button>
        </div>
      </div>

      {data?.isMockData && <MockDataBanner providerName={data.providerName} />}

      {error && (
        <div className="flex items-center gap-3 rounded-xl border border-rose-300 bg-rose-50 dark:border-rose-900 dark:bg-rose-950/40 p-4 text-sm text-rose-800 dark:text-rose-200">
          <AlertTriangle className="h-5 w-5 shrink-0" />
          <div>
            <div className="font-semibold">Unable to load analytics</div>
            <div className="text-xs opacity-90">{error}</div>
          </div>
        </div>
      )}

      {loading && !data ? (
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
          {Array.from({ length: 4 }).map((_, i) => (
            <div key={i} className="h-32 rounded-xl bg-slate-200/70 dark:bg-slate-800/70 animate-pulse" />
          ))}
        </div>
      ) : (
        data && (
          <>
            {/* KPI Grid */}
            <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
              <KpiCard
                title="Total Visits"
                metric={data.kpis.totalVisits}
                changePercent={data.kpis.visitsChangePercent}
                icon={<MousePointerClick className="h-4 w-4" />}
              />
              <KpiCard
                title="Unique Visitors"
                metric={data.kpis.uniqueVisitors}
                changePercent={data.kpis.uniqueVisitorsChangePercent}
                icon={<Users className="h-4 w-4" />}
              />
              <KpiCard
                title="Page Views"
                metric={data.kpis.pageViews}
                changePercent={data.kpis.pageViewsChangePercent}
                icon={<Eye className="h-4 w-4" />}
              />
              <KpiCard
                title="Avg Engagement"
                metric={data.kpis.avgEngagementScore}
                changePercent={data.kpis.avgEngagementChangePercent}
                format="score"
                icon={<Activity className="h-4 w-4" />}
              />
              <KpiCard
                title="Bounce Rate"
                metric={data.kpis.bounceRatePercent}
                changePercent={data.kpis.bounceRateChangePercent}
                format="percent"
                invertTrendColor
                icon={<TrendingDown className="h-4 w-4" />}
              />
              <KpiCard
                title="Goal Conversions"
                metric={data.kpis.goalConversions}
                changePercent={data.kpis.goalConversionsChangePercent}
                icon={<Target className="h-4 w-4" />}
              />
              <KpiCard
                title="Conversion Rate"
                metric={data.kpis.conversionRatePercent}
                changePercent={data.kpis.conversionRateChangePercent}
                format="percent"
                icon={<Percent className="h-4 w-4" />}
              />
            </div>

            {/* Primary Charts */}
            <TrafficTrendsChart data={data.trafficTrends} />

            <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
              <TrafficSourcesChart data={data.trafficSources} />
              <DeviceDistributionChart data={data.deviceDistribution} />
            </div>

            <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
              <GeographicDistributionChart data={data.geographicDistribution} />
              <GoalConversionsChart data={data.goalConversions} />
            </div>

            {/* Pages Tables */}
            <div className="grid grid-cols-1 lg:grid-cols-2 gap-6">
              <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-5 shadow-sm">
                <h3 className="text-base font-semibold mb-1">Top-Performing Pages</h3>
                <p className="text-xs text-slate-500 dark:text-slate-400 mb-4">Highest traffic &amp; engagement</p>
                <div className="overflow-x-auto">
                  <table className="w-full text-left text-xs">
                    <thead className="border-b border-slate-200 dark:border-slate-800 text-slate-500">
                      <tr>
                        <th className="pb-2 font-medium">Page</th>
                        <th className="pb-2 font-medium text-right">Visits</th>
                        <th className="pb-2 font-medium text-right">Engagement</th>
                        <th className="pb-2 font-medium text-right">Conversions</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
                      {data.topPages.map((p) => (
                        <tr key={p.pageId}>
                          <td className="py-2.5 pr-2">
                            <div className="font-medium text-slate-900 dark:text-slate-100">{p.pageName}</div>
                            <div className="text-[11px] text-slate-400">{p.url}</div>
                          </td>
                          <td className="py-2.5 text-right font-mono">{p.visits.toLocaleString()}</td>
                          <td className="py-2.5 text-right font-mono text-emerald-600 dark:text-emerald-400">{p.engagementScore.toFixed(1)}</td>
                          <td className="py-2.5 text-right font-mono">{p.goalConversions.toLocaleString()}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </div>

              <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-5 shadow-sm">
                <h3 className="text-base font-semibold mb-1">Underperforming Pages</h3>
                <p className="text-xs text-slate-500 dark:text-slate-400 mb-4">High traffic with low engagement (&lt; 45)</p>
                <div className="overflow-x-auto">
                  <table className="w-full text-left text-xs">
                    <thead className="border-b border-slate-200 dark:border-slate-800 text-slate-500">
                      <tr>
                        <th className="pb-2 font-medium">Page</th>
                        <th className="pb-2 font-medium text-right">Visits</th>
                        <th className="pb-2 font-medium text-right">Engagement</th>
                        <th className="pb-2 font-medium text-right">Bounce %</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
                      {data.underperformingPages.map((p) => (
                        <tr key={p.pageId}>
                          <td className="py-2.5 pr-2">
                            <div className="font-medium text-slate-900 dark:text-slate-100">{p.pageName}</div>
                            <div className="text-[11px] text-slate-400">{p.url}</div>
                          </td>
                          <td className="py-2.5 text-right font-mono">{p.visits.toLocaleString()}</td>
                          <td className="py-2.5 text-right font-mono text-amber-600 dark:text-amber-400">{p.engagementScore.toFixed(1)}</td>
                          <td className="py-2.5 text-right font-mono">{p.bounceRatePercent.toFixed(1)}%</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </div>
            </div>

            {/* Top Campaigns */}
            <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-5 shadow-sm">
              <h3 className="text-base font-semibold mb-1">Campaign Performance</h3>
              <p className="text-xs text-slate-500 dark:text-slate-400 mb-4">Active campaigns across channels</p>
              <div className="overflow-x-auto">
                <table className="w-full text-left text-xs">
                  <thead className="border-b border-slate-200 dark:border-slate-800 text-slate-500">
                    <tr>
                      <th className="pb-2 font-medium">Campaign</th>
                      <th className="pb-2 font-medium">Channel</th>
                      <th className="pb-2 font-medium text-right">Visits</th>
                      <th className="pb-2 font-medium text-right">Engagement</th>
                      <th className="pb-2 font-medium text-right">Conversions</th>
                      <th className="pb-2 font-medium text-right">Conv. Rate</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
                    {data.topCampaigns.map((c) => (
                      <tr key={c.campaignId}>
                        <td className="py-2.5 font-medium text-slate-900 dark:text-slate-100">{c.campaignName}</td>
                        <td className="py-2.5 text-slate-500 dark:text-slate-400">{c.channel}</td>
                        <td className="py-2.5 text-right font-mono">{c.visits.toLocaleString()}</td>
                        <td className="py-2.5 text-right font-mono">{c.engagementScore.toFixed(1)}</td>
                        <td className="py-2.5 text-right font-mono">{c.goalConversions.toLocaleString()}</td>
                        <td className="py-2.5 text-right font-mono text-indigo-600 dark:text-indigo-400">{c.conversionRatePercent.toFixed(2)}%</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          </>
        )
      )}
    </div>
  );
}
