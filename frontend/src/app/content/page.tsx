"use client";

import React, { useEffect, useState } from "react";
import { CheckCircle2, AlertTriangle, XCircle } from "lucide-react";
import { apiClient } from "@/lib/api";
import type { ContentIntelligence } from "@/lib/types";
import { MockDataBanner } from "@/components/MockDataBanner";

export default function ContentPage() {
  const [data, setData] = useState<ContentIntelligence | null>(null);

  useEffect(() => {
    apiClient.getContentIntelligence().then(setData);
  }, []);

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight">Content Performance Analyzer</h1>
        <p className="text-sm text-slate-500 dark:text-slate-400 mt-1">
          Page engagement metrics paired with Master vs. Web publication status and SEO metadata checks.
        </p>
      </div>

      {data?.isMockData && <MockDataBanner providerName="MockSitecoreContentProvider" />}

      {data && (
        <>
          <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-5 shadow-sm">
            <h2 className="text-base font-semibold mb-3">Sitecore Content Items (Master vs. Web Read-Only)</h2>
            <div className="overflow-x-auto">
              <table className="w-full text-left text-xs">
                <thead className="border-b border-slate-200 dark:border-slate-800 text-slate-500">
                  <tr>
                    <th className="pb-2 font-medium">Item Name</th>
                    <th className="pb-2 font-medium">Sitecore Path</th>
                    <th className="pb-2 font-medium">Template</th>
                    <th className="pb-2 font-medium">Published (Web)</th>
                    <th className="pb-2 font-medium">Unpublished Changes</th>
                    <th className="pb-2 font-medium">SEO Metadata</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
                  {data.contentItems.map((item) => (
                    <tr key={item.itemId}>
                      <td className="py-2.5 font-medium">{item.name}</td>
                      <td className="py-2.5 font-mono text-[11px] text-slate-500">{item.path}</td>
                      <td className="py-2.5">{item.templateName}</td>
                      <td className="py-2.5">
                        {item.isPublishedToWeb ? (
                          <span className="inline-flex items-center gap-1 text-emerald-600"><CheckCircle2 className="h-3.5 w-3.5" /> Published</span>
                        ) : (
                          <span className="inline-flex items-center gap-1 text-rose-600"><XCircle className="h-3.5 w-3.5" /> Draft Only</span>
                        )}
                      </td>
                      <td className="py-2.5">
                        {item.hasUnpublishedChanges ? (
                          <span className="inline-flex items-center gap-1 text-amber-600"><AlertTriangle className="h-3.5 w-3.5" /> Pending Publish</span>
                        ) : (
                          <span className="text-slate-400">In Sync</span>
                        )}
                      </td>
                      <td className="py-2.5">
                        {item.hasSeoMetadata ? (
                          <span className="text-emerald-600">Complete</span>
                        ) : (
                          <span className="text-amber-600">Missing Meta</span>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>

          <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-5 shadow-sm">
            <h2 className="text-base font-semibold mb-3">All Pages Performance</h2>
            <div className="overflow-x-auto">
              <table className="w-full text-left text-xs">
                <thead className="border-b border-slate-200 dark:border-slate-800 text-slate-500">
                  <tr>
                    <th className="pb-2 font-medium">Page</th>
                    <th className="pb-2 font-medium text-right">Visits</th>
                    <th className="pb-2 font-medium text-right">Page Views</th>
                    <th className="pb-2 font-medium text-right">Avg Time (s)</th>
                    <th className="pb-2 font-medium text-right">Engagement</th>
                    <th className="pb-2 font-medium text-right">Bounce %</th>
                    <th className="pb-2 font-medium text-right">Exit %</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
                  {data.pages.map((p) => (
                    <tr key={p.pageId}>
                      <td className="py-2.5">
                        <div className="font-medium">{p.pageName}</div>
                        <div className="text-[11px] text-slate-400">{p.url}</div>
                      </td>
                      <td className="py-2.5 text-right font-mono">{p.visits.toLocaleString()}</td>
                      <td className="py-2.5 text-right font-mono">{p.pageViews.toLocaleString()}</td>
                      <td className="py-2.5 text-right font-mono">{p.avgTimeOnPageSeconds}s</td>
                      <td className="py-2.5 text-right font-mono">{p.engagementScore.toFixed(1)}</td>
                      <td className="py-2.5 text-right font-mono">{p.bounceRatePercent.toFixed(1)}%</td>
                      <td className="py-2.5 text-right font-mono">{p.exitRatePercent.toFixed(1)}%</td>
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
