# Architecture — Sitecore AI Marketing Intelligence Platform

## 1. Architectural Principles

1. **Complete Independence**: Runs as an external application outside the Sitecore XP solution and IIS site. Zero modifications to Sitecore are required.
2. **Strict Read-Only Sitecore Access**: All Sitecore databases and services are accessed strictly read-only (`SELECT` / `GET`). No `INSERT`, `UPDATE`, `DELETE`, `ALTER`, or publishing operations are ever executed against Sitecore.
3. **Provider Abstraction**: Business logic, AI services, and the frontend depend only on `IAnalyticsProvider`, `ISitecoreContentProvider`, `ISitecoreXConnectProvider`, and `ISitecoreReferenceDataProvider`. Dependency Injection selects `Mock` or `Sitecore` implementations based on configuration.
4. **Isolated Application Database**: Application-owned data (users, roles, Sitecore instance configs, sync history, AI conversations, insights, opportunities, audit logs) is stored in a dedicated SQL Server database.
5. **Multi-Instance Ready**: All synced analytics, insights, and opportunities are scoped by `SitecoreInstanceId` to guarantee tenant isolation.
6. **Graceful Degradation**: If Sitecore is unreachable, the external application still starts, serves cached/application data, and surfaces clear diagnostics.

---

## 2. High-Level System Architecture

```
+-----------------------------------------------------------------------+
|                        Next.js Frontend (SPA/SSR)                     |
|  Overview | AI Assistant | Insights | Journeys | Content | Campaigns  |
+-----------------------------------+-----------------------------------+
                                    | HTTPS / REST JSON (JWT Bearer)
+-----------------------------------v-----------------------------------+
|                   ASP.NET Core Web API (.NET 8 LTS)                   |
|  Controllers | Auth (JWT/RBAC) | Global Exception Middleware | Health |
+-----------------------------------+-----------------------------------+
                                    |
+-----------------------------------v-----------------------------------+
|                        Application & AI Layer                         |
|  AnalyticsService | MetricsEngine | AI Assistant (Tool Calling)       |
|  InsightEngine | OpportunityFinder | SyncOrchestrator (Hangfire)      |
+-----------------+---------------------------------+-------------------+
                  |                                 |
      +-----------v-----------+         +-----------v-----------+
      | Application SQL DB    |         | Provider Abstraction  |
      | (EF Core Read/Write)  |         | IAnalyticsProvider    |
      +-----------------------+         +-----------+-----------+
                                                    |
                         +--------------------------+--------------------------+
                         |                                                     |
             +-----------v-----------+                             +-----------v-----------+
             | MockAnalyticsProvider |                             | Sitecore Providers    |
             | (Development)         |                             | (Staging / Prod)      |
             +-----------------------+                             +-----------+-----------+
                                                                               | Read-Only
                                                    +--------------------------+--------------------------+
                                                    |                          |                          |
                                              Reporting DB              Master & Web DBs         xConnect & RefData
```

---

## 3. Backend Solution Structure

- **`SitecoreIntelligence.Domain`**: Core entities (`User`, `Role`, `SitecoreInstance`, `AnalyticsSnapshot`, `MarketingInsight`, `MarketingOpportunity`, `AIConversation`, `AuditLog`, etc.) and enums.
- **`SitecoreIntelligence.Application`**: Service interfaces, provider contracts (`IAnalyticsProvider`, `IAnalyticsDataSourceHealth`), DTOs, and business services (`AnalyticsService`, `AuthService`).
- **`SitecoreIntelligence.Infrastructure`**:
  - `Persistence/AppDbContext.cs` (EF Core + SQL Server)
  - `Providers/Mock/MockAnalyticsProvider.cs`
  - `Providers/Sitecore/` (Read-only connectors for Reporting, Master, Web, xConnect, Reference Data)
  - `Security/` (JWT token service, password hashing, encryption helpers)
- **`SitecoreIntelligence.Api`**: REST API controllers, Swagger, Hangfire, HealthChecks, Serilog/structured logging, global error handling.
- **`SitecoreIntelligence.Tests`**: xUnit test suite.

---

## 4. Application Database Design

All tables reside in the dedicated `SitecoreIntelligence` SQL Server database:

- **Authentication**: `Users`, `Roles`, `UserRoles`, `Permissions`
- **Sitecore Connections**: `SitecoreInstances`, `DataSources`, `DataSourceHealth`, `AnalyticsSyncHistory`
- **Analytics Cache**: `AnalyticsSnapshots`, `AnalyticsMetrics`, `PagePerformance`, `CampaignPerformance`, `GoalPerformance`, `TrafficSourcePerformance`
- **AI**: `AIConversations`, `AIConversationMessages`, `AIUsageLogs`, `AIModelConfigurations`, `PromptTemplates`
- **Marketing Intelligence**: `MarketingInsights`, `MarketingRecommendations`, `MarketingOpportunities`, `AudienceSegments`, `SavedReports`
- **System**: `AuditLogs`, `ApplicationSettings`, `BackgroundJobHistory`

---

## 5. Security Architecture

- **Authentication & RBAC**: JWT Bearer tokens with role-based policies (`Admin`, `Marketer`, `Analyst`, `Viewer`).
- **Credential Protection**: Sitecore connection strings and API keys are never exposed to the frontend and are stored encrypted at rest or via environment/secret providers.
- **AI Safety**: The LLM never generates or executes SQL. It invokes strictly typed, parameterized backend analytics functions with date validation, permission checks, and audit logging.
- **PII Minimization**: Contact-level xConnect data is aggregated/anonymized before AI analysis.
