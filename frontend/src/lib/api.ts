import type {
  AIConversationDetail,
  AIConversationSummary,
  AnalyticsToolEnvelope,
  AskAssistantResponse,
  AudienceSegmentSummary,
  CampaignPerformance,
  ContentIntelligence,
  DashboardOverview,
  DiagnosticsOverview,
  GeneratedReport,
  LoginResponse,
  MarketingInsight,
  MarketingOpportunity,
  PredictiveForecast,
  SitecoreInstanceSummary,
  UserProfile,
  VisitorJourneySummary,
} from "./types";

const API_BASE = process.env.NEXT_PUBLIC_API_BASE_URL || "http://localhost:5050";

export class ApiError extends Error {
  status: number;
  constructor(message: string, status: number) {
    super(message);
    this.status = status;
  }
}

function getToken(): string | null {
  if (typeof window === "undefined") return null;
  return localStorage.getItem("sc_intel_token");
}

async function request<T>(path: string, options: RequestInit = {}): Promise<T> {
  const token = getToken();
  const headers: Record<string, string> = {
    "Content-Type": "application/json",
    ...(options.headers as Record<string, string> | undefined),
  };

  if (token) {
    headers["Authorization"] = `Bearer ${token}`;
  }

  const res = await fetch(`${API_BASE}${path}`, {
    ...options,
    headers,
  });

  if (!res.ok) {
    let message = `Request failed with status ${res.status}`;
    try {
      const body = await res.json();
      message = body.detail || body.message || body.title || message;
    } catch {
      // ignore parse errors
    }
    throw new ApiError(message, res.status);
  }

  return res.json() as Promise<T>;
}

export const apiClient = {
  login: (email: string, password: string) =>
    request<LoginResponse>("/api/auth/login", {
      method: "POST",
      body: JSON.stringify({ email, password }),
    }),

  me: () => request<UserProfile>("/api/auth/me"),

  getDashboardOverview: (preset: string, startDate?: string, endDate?: string) => {
    const params = new URLSearchParams({ preset });
    if (preset === "custom" && startDate && endDate) {
      params.set("startDate", startDate);
      params.set("endDate", endDate);
    }
    return request<DashboardOverview>(`/api/dashboard/overview?${params.toString()}`);
  },

  getDiagnostics: () => request<DiagnosticsOverview>("/api/datasources/diagnostics"),

  askAssistant: (question: string, conversationId?: string, preset = "last_30_days") =>
    request<AskAssistantResponse>("/api/aiassistant/ask", {
      method: "POST",
      body: JSON.stringify({ question, conversationId: conversationId ?? null, preset }),
    }),

  getConversations: () => request<AIConversationSummary[]>("/api/aiassistant/conversations"),

  getConversation: (id: string) => request<AIConversationDetail>(`/api/aiassistant/conversations/${id}`),

  deleteConversation: (id: string) =>
    request<void>(`/api/aiassistant/conversations/${id}`, { method: "DELETE" }),

  getInsights: (preset = "last_30_days") =>
    request<MarketingInsight[]>(`/api/intelligence/insights?preset=${preset}`),

  getOpportunities: (preset = "last_30_days") =>
    request<MarketingOpportunity[]>(`/api/intelligence/opportunities?preset=${preset}`),

  refreshOpportunities: (preset = "last_30_days") =>
    request<MarketingOpportunity[]>(`/api/intelligence/opportunities/refresh?preset=${preset}`, {
      method: "POST",
    }),

  updateOpportunityStatus: (id: string, status: number) =>
    request<MarketingOpportunity>(`/api/intelligence/opportunities/${id}/status`, {
      method: "PATCH",
      body: JSON.stringify({ status }),
    }),

  getContentIntelligence: (preset = "last_30_days") =>
    request<ContentIntelligence>(`/api/intelligence/content?preset=${preset}`),

  getJourneys: (preset = "last_30_days") =>
    request<AnalyticsToolEnvelope<VisitorJourneySummary[]>>(`/api/intelligence/journeys?preset=${preset}`),

  getSegments: (preset = "last_30_days") =>
    request<AnalyticsToolEnvelope<AudienceSegmentSummary[]>>(`/api/intelligence/segments?preset=${preset}`),

  getCampaigns: (preset = "last_30_days") =>
    request<AnalyticsToolEnvelope<CampaignPerformance[]>>(`/api/analytics/campaigns?preset=${preset}`),

  getPredictiveForecast: (horizonDays = 14) =>
    request<PredictiveForecast>(`/api/predictive/forecast?horizonDays=${horizonDays}`),

  getReportSummary: (reportType = "monthly", preset = "last_30_days") =>
    request<GeneratedReport>(`/api/reports/summary?reportType=${reportType}&preset=${preset}`),

  getInstances: () => request<SitecoreInstanceSummary[]>("/api/datasources/instances"),

  createInstance: (payload: {
    name: string;
    description: string;
    environment: number;
    providerType: number;
    sitecoreVersion: string;
  }) =>
    request<SitecoreInstanceSummary>("/api/datasources/instances", {
      method: "POST",
      body: JSON.stringify(payload),
    }),

  updateInstance: (
    id: string,
    payload: {
      name: string;
      description: string;
      environment: number;
      providerType: number;
      sitecoreVersion: string;
    }
  ) =>
    request<{ updated: boolean; id: string }>(`/api/datasources/instances/${id}`, {
      method: "PUT",
      body: JSON.stringify(payload),
    }),

  getInstanceConnections: (id: string) =>
    request<{
      instanceId: string;
      hasMaster: boolean;
      hasWeb: boolean;
      hasReporting: boolean;
      hasReferenceData: boolean;
      masterConnectionString: string;
      webConnectionString: string;
      reportingConnectionString: string;
      referenceDataConnectionString: string;
      xConnectUrl: string;
      xConnectCertThumbprint: string;
      hasXConnectPfx: boolean;
      contentRootPath: string;
      excludedItemNames: string;
      excludedTemplatePatterns: string;
    }>(`/api/datasources/instances/${id}/connections`),

  updateInstanceConnections: (
    id: string,
    payload: {
      masterConnectionString?: string;
      webConnectionString?: string;
      reportingConnectionString?: string;
      referenceDataConnectionString?: string;
      xConnectUrl?: string;
      xConnectCertThumbprint?: string;
      xConnectCertBase64?: string;
      xConnectCertPassword?: string;
      contentRootPath?: string;
      excludedItemNames?: string;
      excludedTemplatePatterns?: string;
    }
  ) =>
    request<{ saved: boolean; instanceId: string }>(`/api/datasources/instances/${id}/connections`, {
      method: "PUT",
      body: JSON.stringify(payload),
    }),

  setDefaultInstance: (id: string) =>
    request<{ defaultInstanceId: string }>(`/api/datasources/instances/${id}/default`, {
      method: "POST",
    }),

  testInstanceConnection: (payload: {
    masterConnectionString?: string;
    webConnectionString?: string;
    reportingConnectionString?: string;
    referenceDataConnectionString?: string;
    xConnectUrl?: string;
    xConnectCertThumbprint?: string;
    xConnectCertBase64?: string;
    xConnectCertPassword?: string;
  }) =>
    request<{
      results: Array<{ name: string; status: string; latencyMs: number; message: string }>;
    }>("/api/datasources/instances/test-connection", {
      method: "POST",
      body: JSON.stringify(payload),
    }),
};
