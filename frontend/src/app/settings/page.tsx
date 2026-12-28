"use client";

import React, { useEffect, useState } from "react";
import { Server, Plus, ShieldCheck } from "lucide-react";
import { apiClient } from "@/lib/api";
import type { SitecoreInstanceSummary } from "@/lib/types";

const ENV_LABELS = ["Development", "Staging", "Production"];

export default function SettingsPage() {
  const [instances, setInstances] = useState<SitecoreInstanceSummary[]>([]);
  const [name, setName] = useState("");
  const [description, setDescription] = useState("");
  const [environment, setEnvironment] = useState(1);
  const [saving, setSaving] = useState(false);

  const load = () => {
    apiClient.getInstances().then(setInstances);
  };

  useEffect(() => {
    load();
  }, []);

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!name.trim()) return;
    setSaving(true);
    try {
      await apiClient.createInstance({
        name,
        description,
        environment,
        providerType: environment === 0 ? 0 : 1,
        sitecoreVersion: "10.5",
      });
      setName("");
      setDescription("");
      load();
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight">Platform Settings &amp; Multi-Instance Registry</h1>
        <p className="text-sm text-slate-500 dark:text-slate-400 mt-1">
          Manage tenant-isolated Sitecore XP 10.5 instances and read-only governance settings.
        </p>
      </div>

      <div className="bg-emerald-50 dark:bg-emerald-950/40 border border-emerald-200 dark:border-emerald-900 rounded-xl p-4 flex items-center gap-3 text-xs text-emerald-800 dark:text-emerald-300">
        <ShieldCheck className="h-5 w-5 shrink-0" />
        <span>
          <strong>Strict Read-Only Policy Enforced:</strong> All Sitecore instances are configured with read-only connectors. Secrets and connection strings are managed via environment variables, never stored in client code.
        </span>
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-3 gap-6">
        <div className="lg:col-span-2 bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-5 shadow-sm">
          <h2 className="text-base font-semibold mb-4">Registered Sitecore Instances</h2>
          <div className="space-y-3">
            {instances.map((inst) => (
              <div key={inst.id} className="p-4 rounded-xl border border-slate-200 dark:border-slate-800 flex items-center justify-between">
                <div className="flex items-center gap-3">
                  <Server className="h-5 w-5 text-indigo-600" />
                  <div>
                    <div className="text-sm font-semibold">
                      {inst.name}{" "}
                      {inst.isDefault && (
                        <span className="ml-1.5 text-[11px] px-2 py-0.5 rounded-full bg-indigo-50 text-indigo-700 dark:bg-indigo-950 dark:text-indigo-300">
                          Default
                        </span>
                      )}
                    </div>
                    <div className="text-xs text-slate-500">{inst.description || "Sitecore XP " + inst.sitecoreVersion}</div>
                  </div>
                </div>
                <span className="text-xs px-2.5 py-1 rounded-full bg-slate-100 dark:bg-slate-800 font-medium">
                  {ENV_LABELS[inst.environment] ?? "Staging"} • XP {inst.sitecoreVersion}
                </span>
              </div>
            ))}
          </div>
        </div>

        <form onSubmit={handleCreate} className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-5 shadow-sm space-y-4 h-fit">
          <h2 className="text-base font-semibold flex items-center gap-2">
            <Plus className="h-4 w-4 text-indigo-600" /> Add Sitecore Instance
          </h2>
          <div>
            <label className="block text-xs font-medium mb-1">Instance Name</label>
            <input
              type="text"
              required
              value={name}
              onChange={(e) => setName(e.target.value)}
              placeholder="e.g. EMEA Corporate XP 10.5"
              className="w-full px-3 py-2 text-sm rounded-lg border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-950"
            />
          </div>
          <div>
            <label className="block text-xs font-medium mb-1">Description</label>
            <input
              type="text"
              value={description}
              onChange={(e) => setDescription(e.target.value)}
              placeholder="Staging or Production Sitecore instance"
              className="w-full px-3 py-2 text-sm rounded-lg border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-950"
            />
          </div>
          <div>
            <label className="block text-xs font-medium mb-1">Environment</label>
            <select
              value={environment}
              onChange={(e) => setEnvironment(Number(e.target.value))}
              className="w-full px-3 py-2 text-sm rounded-lg border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-950"
            >
              <option value={0}>Development (Mock)</option>
              <option value={1}>Staging (Sitecore)</option>
              <option value={2}>Production (Sitecore)</option>
            </select>
          </div>
          <button
            type="submit"
            disabled={saving}
            className="w-full py-2 px-4 rounded-lg bg-indigo-600 hover:bg-indigo-700 disabled:opacity-50 text-white text-sm font-semibold"
          >
            {saving ? "Registering..." : "Register Instance"}
          </button>
        </form>
      </div>
    </div>
  );
}
