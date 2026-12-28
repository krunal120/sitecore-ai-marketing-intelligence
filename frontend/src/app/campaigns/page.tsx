"use client";

import React, { useEffect, useState } from "react";
import { ResponsiveContainer, BarChart, Bar, XAxis, YAxis, CartesianGrid, Tooltip } from "recharts";
import { apiClient } from "@/lib/api";
import type { AnalyticsToolEnvelope, CampaignPerformance } from "@/lib/types";
import { MockDataBanner } from "@/components/MockDataBanner";

export default function CampaignsPage() {
  const [env, setEnv] = useState<AnalyticsToolEnvelope<CampaignPerformance[]> | null>(null);

  useEffect(() => {
    apiClient.getCampaigns().then(setEnv);
  }, []);

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight">Campaign Intelligence</h1>
        <p className="text-sm text-slate-500 dark:text-slate-400 mt-1">
          Compare Sitecore campaign visits, engagement scores, and goal conversion rates.
        </p>
      </div>

      {env?.isMockData && <MockDataBanner providerName={env.providerName} />}

      {env && (
        <>
          <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-5 shadow-sm">
            <h2 className="text-base font-semibold mb-4">Campaign Visits vs. Goal Conversions</h2>
            <div className="h-72 w-full">
              <ResponsiveContainer width="100%" height="100%">
                <BarChart data={env.data} margin={{ top: 10, right: 16, left: 0, bottom: 20 }}>
                  <CartesianGrid strokeDasharray="3 3" stroke="#e2e8f0" vertical={false} />
                  <XAxis
                    dataKey="campaignName"
                    interval={0}
                    angle={-18}
                    textAnchor="end"
                    height={65}
                    tick={{ fontSize: 11 }}
                    tickFormatter={(v: string) => (v.length > 22 ? `${v.slice(0, 20)}…` : v)}
                    axisLine={false}
                    tickLine={false}
                  />
                  <YAxis tick={{ fontSize: 11 }} axisLine={false} tickLine={false} />
                  <Tooltip contentStyle={{ borderRadius: "0.75rem", fontSize: "12px" }} />
                  <Bar dataKey="visits" name="Visits" fill="#4f46e5" radius={[6, 6, 0, 0]} />
                  <Bar dataKey="goalConversions" name="Conversions" fill="#10b981" radius={[6, 6, 0, 0]} />
                </BarChart>
              </ResponsiveContainer>
            </div>
          </div>

          <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-5 shadow-sm">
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
                  {env.data.map((c) => (
                    <tr key={c.campaignId}>
                      <td className="py-2.5 font-medium">{c.campaignName}</td>
                      <td className="py-2.5 text-slate-500">{c.channel}</td>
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
      )}
    </div>
  );
}
