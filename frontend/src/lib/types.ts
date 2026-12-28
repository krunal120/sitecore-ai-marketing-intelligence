export interface MetricValue<T> {
  value: T | null;
  isAvailable: boolean;
  unavailableReason?: string | null;
}

export interface KpiComparison {
  totalVisits: MetricValue<number>;
  visitsChangePercent: number | null;
  uniqueVisitors: MetricValue<number>;
  uniqueVisitorsChangePercent: number | null;
  pageViews: MetricValue<number>;
  pageViewsChangePercent: number | null;
  avgEngagementScore: MetricValue<number>;
  avgEngagementChangePercent: number | null;
  bounceRatePercent: MetricValue<number>;
  bounceRateChangePercent: number | null;
  goalConversions: MetricValue<number>;
  goalConversionsChangePercent: number | null;
  conversionRatePercent: MetricValue<number>;
  conversionRateChangePercent: number | null;
}

export interface TrafficTrendPoint {
  date: string;
  visits: number;
  pageViews: number;
  goalConversions: number;
  avgEngagement: number;
}

export interface PagePerformance {
  pageId: string;
  pageName: string;
  url: string;
  visits: number;
  pageViews: number;
  avgTimeOnPageSeconds: number;
  bounceRatePercent: number;
  engagementScore: number;
  goalConversions: number;
  exitRatePercent: number;
}

export interface CampaignPerformance {
  campaignId: string;
  campaignName: string;
  channel: string;
  visits: number;
  engagementScore: number;
  goalConversions: number;
  conversionRatePercent: number;
}

export interface TrafficSource {
  source: string;
  medium: string;
  visits: number;
  sharePercent: number;
  goalConversions: number;
  conversionRatePercent: number;
}

export interface DeviceDistribution {
  deviceType: string;
  visits: number;
  sharePercent: number;
}

export interface GeographicDistribution {
  country: string;
  countryCode: string;
  visits: number;
  sharePercent: number;
  goalConversions: number;
}

export interface GoalConversion {
  goalId: string;
  goalName: string;
  conversions: number;
  conversionRatePercent: number;
  engagementValue: number;
}

export interface DashboardOverview {
  providerName: string;
  isMockData: boolean;
  reportingPeriodLabel: string;
  startDateUtc: string;
  endDateUtc: string;
  kpis: KpiComparison;
  trafficTrends: TrafficTrendPoint[];
  topPages: PagePerformance[];
  underperformingPages: PagePerformance[];
  topCampaigns: CampaignPerformance[];
  trafficSources: TrafficSource[];
  deviceDistribution: DeviceDistribution[];
  geographicDistribution: GeographicDistribution[];
  goalConversions: GoalConversion[];
  dataSourcesUsed: string[];
  limitations: string[];
}

export interface UserProfile {
  id: string;
  email: string;
  fullName: string;
  roles: string[];
  createdAtUtc: string;
  lastLoginAtUtc?: string | null;
}

export interface LoginResponse {
  accessToken: string;
  expiresAtUtc: string;
  user: UserProfile;
}

export interface DataSourceStatus {
  name: string;
  type: number;
  status: number; // 0=Healthy, 1=Degraded, 2=Unavailable, 3=NotConfigured
  isReadOnly: boolean;
  message: string;
  latencyMs: number;
  checkedAtUtc: string;
}

export interface DiagnosticsOverview {
  activeProvider: string;
  isMockMode: boolean;
  environmentName: string;
  checkedAtUtc: string;
  sources: DataSourceStatus[];
}

export interface AIVisualization {
  type: string;
  title: string;
  xKey: string;
  yKey: string;
  data: Record<string, unknown>[];
}

export interface AIStructuredResponse {
  answer: string;
  reportingPeriod: string;
  insights: string[];
  recommendations: string[];
  visualization?: AIVisualization | null;
  dataSources: string[];
  limitations: string[];
  isMockData: boolean;
  usedOpenAI: boolean;
}

export interface AskAssistantResponse {
  conversationId: string;
  conversationTitle: string;
  messageId: string;
  response: AIStructuredResponse;
}

export interface AIConversationSummary {
  id: string;
  title: string;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface AIConversationMessage {
  id: string;
  role: "user" | "assistant";
  content: string;
  structuredResponse?: AIStructuredResponse | null;
  createdAtUtc: string;
}

export interface AIConversationDetail {
  id: string;
  title: string;
  createdAtUtc: string;
  updatedAtUtc: string;
  messages: AIConversationMessage[];
}

export interface MarketingInsight {
  id: string;
  title: string;
  description: string;
  supportingAnalytics: string;
  reportingPeriod: string;
  comparisonPeriod: string;
  businessImpact: string;
  recommendedAction: string;
  priority: number; // 0=Low, 1=Medium, 2=High, 3=Critical
  confidence: number;
  isMockData: boolean;
  generatedAtUtc: string;
}

export interface MarketingOpportunity {
  id: string;
  problemIdentified: string;
  supportingAnalytics: string;
  potentialBusinessImpact: string;
  recommendedAction: string;
  priority: number;
  confidence: number;
  status: number; // 0=New, 1=Reviewed, 2=InProgress, 3=Completed, 4=Dismissed
  isMockData: boolean;
  createdAtUtc: string;
  updatedAtUtc?: string | null;
}

export interface ContentItemSummary {
  itemId: string;
  name: string;
  path: string;
  templateName: string;
  isPublishedToWeb: boolean;
  hasUnpublishedChanges: boolean;
  hasSeoMetadata: boolean;
}

export interface ContentIntelligence {
  isMockData: boolean;
  pages: PagePerformance[];
  contentItems: ContentItemSummary[];
}

export interface VisitorJourneySummary {
  journeyId: string;
  entryPage: string;
  exitPage: string;
  pageSequence: string[];
  visitorCount: number;
  completionRatePercent: number;
}

export interface AudienceSegmentSummary {
  segmentId: string;
  segmentName: string;
  criteria: string;
  isSitecoreNativeSegment: boolean;
  visitorCount: number;
  sharePercent: number;
  avgEngagementScore: number;
  conversionRatePercent: number;
}

export interface AnalyticsToolEnvelope<T> {
  toolName: string;
  providerName: string;
  isMockData: boolean;
  reportingPeriod: string;
  data: T;
  limitations: string[];
}

export interface ForecastPoint {
  date: string;
  predictedVisits: number;
  predictedConversions: number;
  lowerBoundVisits: number;
  upperBoundVisits: number;
}

export interface PredictiveForecast {
  modelVersion: string;
  trainingPeriod: string;
  predictionDateUtc: string;
  isReliable: boolean;
  isMockData: boolean;
  usedPythonEngine: boolean;
  evaluation: { mae: number | null; r2: number | null };
  forecast: ForecastPoint[];
  limitations: string[];
}

export interface GeneratedReport {
  reportType: string;
  title: string;
  reportingPeriod: string;
  isMockData: boolean;
  generatedAtUtc: string;
  executiveSummary: string;
  kpis: KpiComparison;
  topPages: PagePerformance[];
  topCampaigns: CampaignPerformance[];
  insights: MarketingInsight[];
}

export interface SitecoreInstanceSummary {
  id: string;
  name: string;
  description: string;
  environment: number;
  providerType: number;
  sitecoreVersion: string;
  isActive: boolean;
  isDefault: boolean;
  lastSyncAtUtc?: string | null;
}
