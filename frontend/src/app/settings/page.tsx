"use client";

import React, { useEffect, useState } from "react";
import { Server, Plus, ShieldCheck, Pencil, CheckCircle2, AlertTriangle, Star, Eye, EyeOff } from "lucide-react";
import { apiClient } from "@/lib/api";
import type { SitecoreInstanceSummary } from "@/lib/types";

const ENV_LABELS = ["Development", "Staging", "Production"];

interface ConnectionFormState {
  masterConnectionString: string;
  webConnectionString: string;
  reportingConnectionString: string;
  referenceDataConnectionString: string;
  xConnectUrl: string;
  xConnectCertThumbprint: string;
  xConnectCertBase64: string;
  xConnectCertPassword: string;
  contentRootPath: string;
  excludedItemNames: string;
  excludedTemplatePatterns: string;
}

const emptyConnForm: ConnectionFormState = {
  masterConnectionString: "",
  webConnectionString: "",
  reportingConnectionString: "",
  referenceDataConnectionString: "",
  xConnectUrl: "",
  xConnectCertThumbprint: "",
  xConnectCertBase64: "",
  xConnectCertPassword: "",
  contentRootPath: "",
  excludedItemNames: "",
  excludedTemplatePatterns: "",
};

export default function SettingsPage() {
  const [instances, setInstances] = useState<SitecoreInstanceSummary[]>([]);
  const [name, setName] = useState("");
  const [description, setDescription] = useState("");
  const [environment, setEnvironment] = useState(1);
  const [sitecoreVersion, setSitecoreVersion] = useState("10.5");
  const [saving, setSaving] = useState(false);

  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [editMeta, setEditMeta] = useState({ name: "", description: "", environment: 1, sitecoreVersion: "10.5" });
  const [showSecrets, setShowSecrets] = useState(false);
  const [connForm, setConnForm] = useState<ConnectionFormState>(emptyConnForm);
  const [connStatus, setConnStatus] = useState<{
    hasMaster: boolean;
    hasWeb: boolean;
    hasReporting: boolean;
    hasReferenceData: boolean;
    hasXConnectPfx: boolean;
  } | null>(null);
  const [xmlPaste, setXmlPaste] = useState("");
  const [testResults, setTestResults] = useState<Array<{ name: string; status: string; latencyMs: number; message: string }>>([]);
  const [testing, setTesting] = useState(false);
  const [savingConn, setSavingConn] = useState(false);
  const [saveMessage, setSaveMessage] = useState<string | null>(null);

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
        sitecoreVersion: sitecoreVersion.trim() || "10.5",
      });
      setName("");
      setDescription("");
      load();
    } finally {
      setSaving(false);
    }
  };

  const openConfigure = async (inst: SitecoreInstanceSummary) => {
    setSelectedId(inst.id);
    setEditMeta({
      name: inst.name,
      description: inst.description,
      environment: inst.environment,
      sitecoreVersion: inst.sitecoreVersion || "10.5",
    });
    setTestResults([]);
    setSaveMessage(null);
    setXmlPaste("");
    try {
      const cfg = await apiClient.getInstanceConnections(inst.id);
      setConnStatus({
        hasMaster: cfg.hasMaster,
        hasWeb: cfg.hasWeb,
        hasReporting: cfg.hasReporting,
        hasReferenceData: cfg.hasReferenceData,
        hasXConnectPfx: cfg.hasXConnectPfx,
      });
      setConnForm({
        ...emptyConnForm,
        masterConnectionString: cfg.masterConnectionString || "",
        webConnectionString: cfg.webConnectionString || "",
        reportingConnectionString: cfg.reportingConnectionString || "",
        referenceDataConnectionString: cfg.referenceDataConnectionString || "",
        xConnectUrl: cfg.xConnectUrl,
        xConnectCertThumbprint: cfg.xConnectCertThumbprint,
        contentRootPath: cfg.contentRootPath,
        excludedItemNames: cfg.excludedItemNames,
        excludedTemplatePatterns: cfg.excludedTemplatePatterns,
      });
    } catch {
      setConnForm(emptyConnForm);
      setConnStatus(null);
    }
  };

  const parseConnectionStringsXml = () => {
    if (!xmlPaste.trim()) return;
    const parser = new DOMParser();
    const doc = parser.parseFromString(xmlPaste, "text/xml");
    const adds = Array.from(doc.querySelectorAll("add"));
    const next = { ...connForm };

    for (const el of adds) {
      const key = (el.getAttribute("name") || "").toLowerCase();
      const val = el.getAttribute("connectionString") || "";
      if (!val) continue;
      if (key === "master") next.masterConnectionString = val;
      else if (key === "web") next.webConnectionString = val;
      else if (key === "reporting") next.reportingConnectionString = val;
      else if (key.includes("referencedata") || key.includes("xdb.marketingdefinitions")) next.referenceDataConnectionString = val;
      else if (key === "xconnect.collection") next.xConnectUrl = val;
      else if (key === "xconnect.collection.certificate") next.xConnectCertThumbprint = val;
    }

    setConnForm(next);
    setSaveMessage("Parsed ConnectionStrings.config values into the form below. Click Test or Save.");
  };

  const handlePfxUpload = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;
    const buffer = await file.arrayBuffer();
    const bytes = new Uint8Array(buffer);
    let binary = "";
    for (let i = 0; i < bytes.length; i++) binary += String.fromCharCode(bytes[i]);
    setConnForm((prev) => ({ ...prev, xConnectCertBase64: btoa(binary) }));
  };

  const handleTest = async () => {
    setTesting(true);
    setTestResults([]);
    try {
      const res = await apiClient.testInstanceConnection({
        masterConnectionString: connForm.masterConnectionString || undefined,
        webConnectionString: connForm.webConnectionString || undefined,
        reportingConnectionString: connForm.reportingConnectionString || undefined,
        referenceDataConnectionString: connForm.referenceDataConnectionString || undefined,
        xConnectUrl: connForm.xConnectUrl || undefined,
        xConnectCertThumbprint: connForm.xConnectCertThumbprint || undefined,
        xConnectCertBase64: connForm.xConnectCertBase64 || undefined,
        xConnectCertPassword: connForm.xConnectCertPassword || undefined,
      });
      setTestResults(res.results);
    } finally {
      setTesting(false);
    }
  };

  const handleSaveConnections = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!selectedId) return;
    setSavingConn(true);
    setSaveMessage(null);
    try {
      await apiClient.updateInstance(selectedId, {
        name: editMeta.name,
        description: editMeta.description,
        environment: editMeta.environment,
        providerType: editMeta.environment === 0 ? 0 : 1,
        sitecoreVersion: editMeta.sitecoreVersion || "10.5",
      });
      await apiClient.updateInstanceConnections(selectedId, {
        masterConnectionString: connForm.masterConnectionString || undefined,
        webConnectionString: connForm.webConnectionString || undefined,
        reportingConnectionString: connForm.reportingConnectionString || undefined,
        referenceDataConnectionString: connForm.referenceDataConnectionString || undefined,
        xConnectUrl: connForm.xConnectUrl || undefined,
        xConnectCertThumbprint: connForm.xConnectCertThumbprint || undefined,
        xConnectCertBase64: connForm.xConnectCertBase64 || undefined,
        xConnectCertPassword: connForm.xConnectCertPassword || undefined,
        contentRootPath: connForm.contentRootPath || undefined,
        excludedItemNames: connForm.excludedItemNames || undefined,
        excludedTemplatePatterns: connForm.excludedTemplatePatterns || undefined,
      });
      setSaveMessage("Instance details and encrypted connections saved.");
      load();
    } finally {
      setSavingConn(false);
    }
  };

  const handleSetDefault = async (id: string) => {
    await apiClient.setDefaultInstance(id);
    load();
  };

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight">Platform Settings &amp; Multi-Instance Registry</h1>
        <p className="text-sm text-slate-500 dark:text-slate-400 mt-1">
          Connect and manage tenant-isolated Sitecore XP instances with encrypted read-only connectors.
        </p>
      </div>

      <div className="bg-emerald-50 dark:bg-emerald-950/40 border border-emerald-200 dark:border-emerald-900 rounded-xl p-4 flex items-center gap-3 text-xs text-emerald-800 dark:text-emerald-300">
        <ShieldCheck className="h-5 w-5 shrink-0" />
        <span>
          <strong>Strict Read-Only Policy Enforced:</strong> All Sitecore connectors enforce <code className="font-mono">ApplicationIntent=ReadOnly</code> and HTTP GET-only xConnect calls. Credentials are encrypted at rest via ASP.NET Core Data Protection.
        </span>
      </div>

      <div className="grid grid-cols-1 lg:grid-cols-3 gap-6">
        <div className="lg:col-span-2 bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-5 shadow-sm space-y-4">
          <h2 className="text-base font-semibold">Registered Sitecore Instances</h2>
          <div className="space-y-3">
            {instances.map((inst) => (
              <div key={inst.id} className="p-4 rounded-xl border border-slate-200 dark:border-slate-800 flex flex-wrap items-center justify-between gap-3">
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
                <div className="flex items-center gap-2">
                  <span className="text-xs px-2.5 py-1 rounded-full bg-slate-100 dark:bg-slate-800 font-medium">
                    {ENV_LABELS[inst.environment] ?? "Staging"} • XP {inst.sitecoreVersion}
                  </span>
                  {!inst.isDefault && (
                    <button
                      type="button"
                      onClick={() => handleSetDefault(inst.id)}
                      className="text-xs px-2.5 py-1.5 rounded-lg border border-slate-200 dark:border-slate-700 hover:bg-slate-100 dark:hover:bg-slate-800 inline-flex items-center gap-1"
                    >
                      <Star className="h-3.5 w-3.5" /> Set Default
                    </button>
                  )}
                  <button
                    type="button"
                    onClick={() => openConfigure(inst)}
                    className="text-xs px-3 py-1.5 rounded-lg bg-indigo-50 text-indigo-700 hover:bg-indigo-100 dark:bg-indigo-950 dark:text-indigo-300 font-medium inline-flex items-center gap-1.5"
                  >
                    <Pencil className="h-3.5 w-3.5" /> Edit / Configure
                  </button>
                </div>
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
              placeholder="e.g. Corporate Sitecore XP"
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
          <div className="grid grid-cols-2 gap-3">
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
            <div>
              <label className="block text-xs font-medium mb-1">Sitecore Version</label>
              <input
                type="text"
                value={sitecoreVersion}
                onChange={(e) => setSitecoreVersion(e.target.value)}
                placeholder="10.5"
                className="w-full px-3 py-2 text-sm rounded-lg border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-950"
              />
            </div>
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

      {selectedId && (
        <form onSubmit={handleSaveConnections} className="bg-white dark:bg-slate-900 rounded-xl border border-slate-200 dark:border-slate-800 p-6 shadow-sm space-y-5">
          <div className="flex items-center justify-between gap-4">
            <div>
              <h2 className="text-base font-semibold">Edit Instance &amp; Connections</h2>
              <p className="text-xs text-slate-500 mt-0.5">
                Update instance details, inspect or edit saved connection strings, and test live connectivity.
              </p>
            </div>
            <div className="flex items-center gap-3">
              <button
                type="button"
                onClick={() => setShowSecrets((s) => !s)}
                className="text-xs px-2.5 py-1.5 rounded-lg border border-slate-200 dark:border-slate-700 hover:bg-slate-100 dark:hover:bg-slate-800 inline-flex items-center gap-1.5"
              >
                {showSecrets ? <EyeOff className="h-3.5 w-3.5" /> : <Eye className="h-3.5 w-3.5" />}
                {showSecrets ? "Hide Secrets" : "Show Secrets"}
              </button>
              <button type="button" onClick={() => setSelectedId(null)} className="text-xs text-slate-500 hover:underline">
                Close
              </button>
            </div>
          </div>

          <div className="grid grid-cols-1 md:grid-cols-4 gap-4">
            <div>
              <label className="block text-xs font-medium mb-1">Instance Name</label>
              <input
                type="text"
                required
                value={editMeta.name}
                onChange={(e) => setEditMeta({ ...editMeta, name: e.target.value })}
                className="w-full px-3 py-2 text-xs rounded-lg border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-950"
              />
            </div>
            <div>
              <label className="block text-xs font-medium mb-1">Description</label>
              <input
                type="text"
                value={editMeta.description}
                onChange={(e) => setEditMeta({ ...editMeta, description: e.target.value })}
                className="w-full px-3 py-2 text-xs rounded-lg border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-950"
              />
            </div>
            <div>
              <label className="block text-xs font-medium mb-1">Environment</label>
              <select
                value={editMeta.environment}
                onChange={(e) => setEditMeta({ ...editMeta, environment: Number(e.target.value) })}
                className="w-full px-3 py-2 text-xs rounded-lg border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-950"
              >
                <option value={0}>Development (Mock)</option>
                <option value={1}>Staging (Sitecore)</option>
                <option value={2}>Production (Sitecore)</option>
              </select>
            </div>
            <div>
              <label className="block text-xs font-medium mb-1">Sitecore Version</label>
              <input
                type="text"
                value={editMeta.sitecoreVersion}
                onChange={(e) => setEditMeta({ ...editMeta, sitecoreVersion: e.target.value })}
                className="w-full px-3 py-2 text-xs rounded-lg border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-950"
              />
            </div>
          </div>

          <div className="p-4 rounded-lg bg-slate-50 dark:bg-slate-950 border border-slate-200 dark:border-slate-800 space-y-2">
            <label className="block text-xs font-semibold">Quick Import: Paste ConnectionStrings.config XML (Optional)</label>
            <textarea
              rows={3}
              value={xmlPaste}
              onChange={(e) => setXmlPaste(e.target.value)}
              placeholder='<connectionStrings><add name="master" connectionString="..." />...</connectionStrings>'
              className="w-full px-3 py-2 text-xs font-mono rounded-lg border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-900"
            />
            <button
              type="button"
              onClick={parseConnectionStringsXml}
              className="text-xs px-3 py-1.5 rounded-lg bg-slate-200 dark:bg-slate-800 hover:bg-slate-300 dark:hover:bg-slate-700 font-medium"
            >
              Auto-Fill from XML
            </button>
          </div>

          <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
            <div>
              <label className="block text-xs font-medium mb-1">
                Master DB Connection String {connStatus?.hasMaster && <span className="text-emerald-600">(Configured)</span>}
              </label>
              <input
                type={showSecrets ? "text" : "password"}
                value={connForm.masterConnectionString}
                onChange={(e) => setConnForm({ ...connForm, masterConnectionString: e.target.value })}
                placeholder="Server=...;Database=..._Master;..."
                className="w-full px-3 py-2 text-xs font-mono rounded-lg border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-950"
              />
            </div>
            <div>
              <label className="block text-xs font-medium mb-1">
                Web DB Connection String {connStatus?.hasWeb && <span className="text-emerald-600">(Configured)</span>}
              </label>
              <input
                type={showSecrets ? "text" : "password"}
                value={connForm.webConnectionString}
                onChange={(e) => setConnForm({ ...connForm, webConnectionString: e.target.value })}
                placeholder="Server=...;Database=..._Web;..."
                className="w-full px-3 py-2 text-xs font-mono rounded-lg border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-950"
              />
            </div>
            <div>
              <label className="block text-xs font-medium mb-1">
                Reporting DB Connection String {connStatus?.hasReporting && <span className="text-emerald-600">(Configured)</span>}
              </label>
              <input
                type={showSecrets ? "text" : "password"}
                value={connForm.reportingConnectionString}
                onChange={(e) => setConnForm({ ...connForm, reportingConnectionString: e.target.value })}
                placeholder="Server=...;Database=..._Reporting;..."
                className="w-full px-3 py-2 text-xs font-mono rounded-lg border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-950"
              />
            </div>
            <div>
              <label className="block text-xs font-medium mb-1">
                ReferenceData DB Connection String (Optional) {connStatus?.hasReferenceData && <span className="text-emerald-600">(Configured)</span>}
              </label>
              <input
                type={showSecrets ? "text" : "password"}
                value={connForm.referenceDataConnectionString}
                onChange={(e) => setConnForm({ ...connForm, referenceDataConnectionString: e.target.value })}
                placeholder="Server=...;Database=..._ReferenceData;..."
                className="w-full px-3 py-2 text-xs font-mono rounded-lg border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-950"
              />
            </div>
            <div>
              <label className="block text-xs font-medium mb-1">xConnect Collection URL</label>
              <input
                type="text"
                value={connForm.xConnectUrl}
                onChange={(e) => setConnForm({ ...connForm, xConnectUrl: e.target.value })}
                placeholder="https://your-xconnect.dev.local"
                className="w-full px-3 py-2 text-xs rounded-lg border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-950"
              />
            </div>
            <div>
              <label className="block text-xs font-medium mb-1">xConnect Client Cert Thumbprint (Windows Store)</label>
              <input
                type="text"
                value={connForm.xConnectCertThumbprint}
                onChange={(e) => setConnForm({ ...connForm, xConnectCertThumbprint: e.target.value })}
                placeholder="Thumbprint or FindValue=... string"
                className="w-full px-3 py-2 text-xs font-mono rounded-lg border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-950"
              />
            </div>
            <div>
              <label className="block text-xs font-medium mb-1">
                Or Upload xConnect .pfx Certificate (Linux/Docker) {connStatus?.hasXConnectPfx && <span className="text-emerald-600">(Configured)</span>}
              </label>
              <input
                type="file"
                accept=".pfx,.p12"
                onChange={handlePfxUpload}
                className="w-full text-xs"
              />
            </div>
            <div>
              <label className="block text-xs font-medium mb-1">.pfx Password (if uploading .pfx)</label>
              <input
                type="password"
                value={connForm.xConnectCertPassword}
                onChange={(e) => setConnForm({ ...connForm, xConnectCertPassword: e.target.value })}
                placeholder="Certificate password"
                className="w-full px-3 py-2 text-xs rounded-lg border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-950"
              />
            </div>
            <div>
              <label className="block text-xs font-medium mb-1">Content Root Path (Blank = Auto-Discover Sites)</label>
              <input
                type="text"
                value={connForm.contentRootPath}
                onChange={(e) => setConnForm({ ...connForm, contentRootPath: e.target.value })}
                placeholder="/sitecore/content/YourSite/Home"
                className="w-full px-3 py-2 text-xs font-mono rounded-lg border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-950"
              />
            </div>
            <div>
              <label className="block text-xs font-medium mb-1">Excluded Item Names (Comma-separated)</label>
              <input
                type="text"
                value={connForm.excludedItemNames}
                onChange={(e) => setConnForm({ ...connForm, excludedItemNames: e.target.value })}
                placeholder="Data"
                className="w-full px-3 py-2 text-xs rounded-lg border border-slate-300 dark:border-slate-700 bg-white dark:bg-slate-950"
              />
            </div>
          </div>

          {testResults.length > 0 && (
            <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-3">
              {testResults.map((r) => (
                <div key={r.name} className="p-3 rounded-lg border border-slate-200 dark:border-slate-800 text-xs flex items-start gap-2">
                  {r.status === "Healthy" ? (
                    <CheckCircle2 className="h-4 w-4 text-emerald-600 shrink-0 mt-0.5" />
                  ) : (
                    <AlertTriangle className="h-4 w-4 text-amber-500 shrink-0 mt-0.5" />
                  )}
                  <div>
                    <div className="font-semibold">
                      {r.name}: {r.status} ({r.latencyMs}ms)
                    </div>
                    <div className="text-slate-500 break-all">{r.message}</div>
                  </div>
                </div>
              ))}
            </div>
          )}

          {saveMessage && (
            <div className="text-xs text-emerald-700 dark:text-emerald-300 bg-emerald-50 dark:bg-emerald-950/40 px-3 py-2 rounded-lg">
              {saveMessage}
            </div>
          )}

          <div className="flex items-center gap-3">
            <button
              type="button"
              onClick={handleTest}
              disabled={testing}
              className="px-4 py-2 rounded-lg border border-slate-300 dark:border-slate-700 hover:bg-slate-100 dark:hover:bg-slate-800 text-sm font-semibold"
            >
              {testing ? "Testing..." : "Test Connections"}
            </button>
            <button
              type="submit"
              disabled={savingConn}
              className="px-4 py-2 rounded-lg bg-indigo-600 hover:bg-indigo-700 disabled:opacity-50 text-white text-sm font-semibold"
            >
              {savingConn ? "Encrypting & Saving..." : "Save Encrypted Connections"}
            </button>
          </div>
        </form>
      )}
    </div>
  );
}
