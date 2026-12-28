"use client";

import React, { useEffect, useState } from "react";
import { Users } from "lucide-react";
import { apiClient } from "@/lib/api";
import type { AnalyticsToolEnvelope, AudienceSegmentSummary } from "@/lib/types";
import { MockDataBanner } from "@/components/MockDataBanner";

export default function SegmentsPage() {
  const [env, setEnv] = useState<AnalyticsToolEnvelope<AudienceSegmentSummary[]> | null>(null);

  useEffect(() => {
    apiClient.getSegments().then(setEnv);
  }, []);

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight">AI Audience Segmentation</h1>
        <p className="text-sm text-slate-500 dark:text-slate-400 mt-1">
          Distinguishes native Sitecore segments from AI-generated behavioral clusters.
        </p>
      </div>

      {env?.isMockData && <MockDataBanner providerName={env.providerName} />}

      {env && (
        <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
          {env.data.map((seg) => (
            <div key={seg.segmentId} className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-5 shadow-sm space-y-3">
              <div className="flex items-start justify-between gap-2">
                <div className="flex items-center gap-2">
                  <Users className="h-4 w-4 text-indigo-600 dark:text-indigo-400 shrink-0" />
                  <h2 className="text-base font-semibold">{seg.segmentName}</h2>
                </div>
                <span className={`text-[11px] px-2 py-0.5 rounded-full font-medium ${
                  seg.isSitecoreNativeSegment
                    ? "bg-sky-50 text-sky-700 dark:bg-sky-950/60 dark:text-sky-300"
                    : "bg-purple-50 text-purple-700 dark:bg-purple-950/60 dark:text-purple-300"
                }`}>
                  {seg.isSitecoreNativeSegment ? "Sitecore Segment" : "AI Behavioral Cluster"}
                </span>
              </div>

              <p className="text-xs text-slate-500 dark:text-slate-400">{seg.criteria}</p>

              <div className="grid grid-cols-3 gap-2 pt-2 border-t border-slate-100 dark:border-slate-800 text-xs">
                <div>
                  <div className="text-slate-400">Visitors</div>
                  <div className="font-mono font-semibold">{seg.visitorCount.toLocaleString()} ({seg.sharePercent}%)</div>
                </div>
                <div>
                  <div className="text-slate-400">Engagement</div>
                  <div className="font-mono font-semibold">{seg.avgEngagementScore.toFixed(1)}</div>
                </div>
                <div>
                  <div className="text-slate-400">Conv. Rate</div>
                  <div className="font-mono font-semibold text-indigo-600 dark:text-indigo-400">{seg.conversionRatePercent.toFixed(1)}%</div>
                </div>
              </div>
            </div>
          ))}
        </div>
      )}
    </div>
  );
}
