"use client";

import React from "react";
import {
  ResponsiveContainer,
  AreaChart,
  Area,
  XAxis,
  YAxis,
  CartesianGrid,
  Tooltip,
  BarChart,
  Bar,
  PieChart,
  Pie,
  Cell,
} from "recharts";
import type {
  TrafficTrendPoint,
  TrafficSource,
  DeviceDistribution,
  GeographicDistribution,
  GoalConversion,
} from "@/lib/types";

const COLORS = ["#4f46e5", "#0ea5e9", "#10b981", "#f59e0b", "#ec4899"];

export function TrafficTrendsChart({ data }: { data: TrafficTrendPoint[] }) {
  return (
    <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-5 shadow-sm">
      <div className="mb-4">
        <h3 className="text-base font-semibold">Traffic &amp; Conversion Trends</h3>
        <p className="text-xs text-slate-500 dark:text-slate-400">Daily visits and goal conversions over the selected period</p>
      </div>
      <div className="h-72 w-full">
        <ResponsiveContainer width="100%" height="100%">
          <AreaChart data={data} margin={{ top: 10, right: 16, left: 0, bottom: 0 }}>
            <defs>
              <linearGradient id="visitsGrad" x1="0" y1="0" x2="0" y2="1">
                <stop offset="5%" stopColor="#4f46e5" stopOpacity={0.25} />
                <stop offset="95%" stopColor="#4f46e5" stopOpacity={0} />
              </linearGradient>
            </defs>
            <CartesianGrid strokeDasharray="3 3" stroke="#e2e8f0" vertical={false} />
            <XAxis dataKey="date" tick={{ fontSize: 11 }} tickLine={false} axisLine={false} />
            <YAxis tick={{ fontSize: 11 }} tickLine={false} axisLine={false} />
            <Tooltip
              contentStyle={{
                borderRadius: "0.75rem",
                border: "1px solid #e2e8f0",
                fontSize: "12px",
              }}
            />
            <Area
              type="monotone"
              dataKey="visits"
              name="Visits"
              stroke="#4f46e5"
              strokeWidth={2}
              fill="url(#visitsGrad)"
            />
            <Area
              type="monotone"
              dataKey="goalConversions"
              name="Conversions"
              stroke="#10b981"
              strokeWidth={2}
              fill="transparent"
            />
          </AreaChart>
        </ResponsiveContainer>
      </div>
    </div>
  );
}

export function TrafficSourcesChart({ data }: { data: TrafficSource[] }) {
  return (
    <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-5 shadow-sm">
      <div className="mb-4">
        <h3 className="text-base font-semibold">Traffic Sources</h3>
        <p className="text-xs text-slate-500 dark:text-slate-400">Visits by acquisition channel</p>
      </div>
      <div className="h-64 w-full">
        <ResponsiveContainer width="100%" height="100%">
          <BarChart data={data} layout="vertical" margin={{ top: 0, right: 20, left: 20, bottom: 0 }}>
            <CartesianGrid strokeDasharray="3 3" stroke="#e2e8f0" horizontal={false} />
            <XAxis type="number" tick={{ fontSize: 11 }} axisLine={false} tickLine={false} />
            <YAxis dataKey="source" type="category" width={100} tick={{ fontSize: 11 }} axisLine={false} tickLine={false} />
            <Tooltip contentStyle={{ borderRadius: "0.75rem", fontSize: "12px" }} />
            <Bar dataKey="visits" name="Visits" fill="#4f46e5" radius={[0, 6, 6, 0]} />
          </BarChart>
        </ResponsiveContainer>
      </div>
    </div>
  );
}

export function DeviceDistributionChart({ data }: { data: DeviceDistribution[] }) {
  return (
    <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-5 shadow-sm">
      <div className="mb-4">
        <h3 className="text-base font-semibold">Device Distribution</h3>
        <p className="text-xs text-slate-500 dark:text-slate-400">Share of visits by device category</p>
      </div>
      <div className="h-52 w-full">
        <ResponsiveContainer width="100%" height="100%">
          <PieChart>
            <Pie
              data={data}
              dataKey="visits"
              nameKey="deviceType"
              cx="50%"
              cy="50%"
              innerRadius={52}
              outerRadius={80}
              paddingAngle={3}
            >
              {data.map((_, idx) => (
                <Cell key={idx} fill={COLORS[idx % COLORS.length]} />
              ))}
            </Pie>
            <Tooltip contentStyle={{ borderRadius: "0.75rem", fontSize: "12px" }} />
          </PieChart>
        </ResponsiveContainer>
      </div>
      <div className="mt-2 flex flex-wrap justify-center gap-4">
        {data.map((item, idx) => (
          <div key={item.deviceType} className="flex items-center gap-1.5 text-xs">
            <span className="h-2.5 w-2.5 rounded-full" style={{ backgroundColor: COLORS[idx % COLORS.length] }} />
            <span className="text-slate-600 dark:text-slate-300 font-medium">{item.deviceType}</span>
            <span className="text-slate-400">({item.sharePercent}%)</span>
          </div>
        ))}
      </div>
    </div>
  );
}

export function GeographicDistributionChart({ data }: { data: GeographicDistribution[] }) {
  return (
    <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-5 shadow-sm">
      <div className="mb-4">
        <h3 className="text-base font-semibold">Geographic Distribution</h3>
        <p className="text-xs text-slate-500 dark:text-slate-400">Top visitor countries and goal conversions</p>
      </div>
      <div className="h-64 w-full">
        <ResponsiveContainer width="100%" height="100%">
          <BarChart data={data} margin={{ top: 5, right: 16, left: 0, bottom: 0 }}>
            <CartesianGrid strokeDasharray="3 3" stroke="#e2e8f0" vertical={false} />
            <XAxis dataKey="countryCode" tick={{ fontSize: 11 }} axisLine={false} tickLine={false} />
            <YAxis tick={{ fontSize: 11 }} axisLine={false} tickLine={false} />
            <Tooltip contentStyle={{ borderRadius: "0.75rem", fontSize: "12px" }} />
            <Bar dataKey="visits" name="Visits" fill="#0ea5e9" radius={[6, 6, 0, 0]} />
            <Bar dataKey="goalConversions" name="Conversions" fill="#10b981" radius={[6, 6, 0, 0]} />
          </BarChart>
        </ResponsiveContainer>
      </div>
    </div>
  );
}

export function GoalConversionsChart({ data }: { data: GoalConversion[] }) {
  return (
    <div className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-5 shadow-sm">
      <div className="mb-4">
        <h3 className="text-base font-semibold">Goal Conversions</h3>
        <p className="text-xs text-slate-500 dark:text-slate-400">Sitecore goals by completions and conversion rate</p>
      </div>
      <div className="space-y-3">
        {data.map((goal) => (
          <div key={goal.goalId} className="space-y-1">
            <div className="flex items-center justify-between text-xs">
              <span className="font-medium text-slate-800 dark:text-slate-200">{goal.goalName}</span>
              <span className="font-mono text-slate-600 dark:text-slate-400">
                {goal.conversions.toLocaleString()} ({goal.conversionRatePercent.toFixed(2)}%)
              </span>
            </div>
            <div className="h-2 w-full rounded-full bg-slate-100 dark:bg-slate-800 overflow-hidden">
              <div
                className="h-full rounded-full bg-indigo-600"
                style={{ width: `${Math.min(100, goal.conversionRatePercent * 35)}%` }}
              />
            </div>
          </div>
        ))}
      </div>
    </div>
  );
}
