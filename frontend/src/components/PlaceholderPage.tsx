"use client";

import React from "react";
import { Layers } from "lucide-react";

interface PlaceholderPageProps {
  title: string;
  description: string;
  phase: string;
}

export function PlaceholderPage({ title, description, phase }: PlaceholderPageProps) {
  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight">{title}</h1>
        <p className="text-sm text-slate-500 dark:text-slate-400 mt-1">{description}</p>
      </div>

      <div className="bg-white dark:bg-slate-900 rounded-xl border border-dashed border-slate-300 dark:border-slate-700 p-10 text-center">
        <div className="mx-auto h-12 w-12 rounded-xl bg-indigo-50 dark:bg-indigo-950/50 text-indigo-600 dark:text-indigo-400 flex items-center justify-center mb-4">
          <Layers className="h-6 w-6" />
        </div>
        <h2 className="text-base font-semibold">Scheduled for {phase}</h2>
        <p className="text-sm text-slate-500 dark:text-slate-400 max-w-md mx-auto mt-1">
          This module is part of the incremental platform roadmap and will be wired to live analytics and AI services in {phase}.
        </p>
      </div>
    </div>
  );
}
