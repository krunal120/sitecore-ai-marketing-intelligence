# Sitecore AI Marketing Intelligence Platform — Project Overview & Technical Guide

## 1. Executive Summary

The **Sitecore AI Marketing Intelligence Platform** is an independent, external web application that connects to **Sitecore XP** in **strictly READ-ONLY mode** and turns raw Sitecore analytics, content, campaign, and visitor journey data into executive dashboards, automated marketing insights, natural-language AI Q&A, and traffic/conversion forecasts.

### Key Business & Technical Wins
- **Zero Impact on Sitecore**: Runs completely outside the Sitecore IIS application and solution—no Sitecore code changes, patches, or deployments required.
- **Strictly Read-Only**: Enforces `ApplicationIntent=ReadOnly` on all Sitecore SQL connections and `HTTP GET`-only calls to xConnect OData.
- **Multi-Instance & Portable**: Supports configuring, encrypting, and live-testing multiple Sitecore environments (`Master`, `Web`, `Reporting`, `ReferenceData`, `xConnect`) directly from the **Settings** UI—including `ConnectionStrings.config` XML import and `.pfx` certificate upload.
- **AI & Predictive Analytics Built-In**: Includes an AI Marketing Assistant (Gemini / OpenAI with deterministic backend tool-calling) and a zero-dependency **native C# Predictive Forecaster** (linear trend + 7-day seasonality + 80/20 holdout MAE/R²), with optional Python `scikit-learn` support.

---

## 2. How It Works (System Architecture & Data Flow)

```mermaid
flowchart LR
    User["Marketing / Admin User (Browser)"] --> FE["Next.js Frontend (:3000)"]
    FE -->|"HTTPS / REST + JWT Bearer"| API["ASP.NET Core 8 Web API (:5050)"]

    subgraph Core["Backend Services & AI"]
        API --> Auth["JWT Auth & RBAC"]
        API --> Resolver["ISitecoreConnectionResolver (Encrypted DB + .env Fallback)"]
        API --> AI["AI Assistant & Insights (Gemini / OpenAI Tool-Calling)"]
        API --> Pred["Predictive Engine (C# Trend+Seasonality / Optional Python)"]
    end

    subgraph AppDB["Isolated App Database (SQL Server)"]
        Auth --> Tables["Users, Roles, SitecoreInstances, Encrypted DataSources, Insights, Opportunities, AuditLogs"]
        Resolver --> Tables
    end

    subgraph Sitecore["Sitecore XP Environment (STRICTLY READ-ONLY)"]
        Resolver -->|"ApplicationIntent=ReadOnly"| Rep["Reporting DB (Fact_SystemMetrics, Fact_GoalMetrics, Fact_CampaignMetrics, Fact_ChannelMetrics, Fact_SegmentMetrics, Fact_PageByUrlMetrics)"]
        Resolver -->|"ApplicationIntent=ReadOnly"| Master["Master DB (Content Tree, Templates, Fields, Item Names)"]
        Resolver -->|"ApplicationIntent=ReadOnly"| Web["Web DB (Published State & Timestamps)"]
        Resolver -->|"ApplicationIntent=ReadOnly"| Ref["ReferenceData DB (xdb_refdata.Definitions)"]
        Resolver -->|"HTTP GET + mTLS Client Cert"| XC["xConnect OData (/odata/Interactions, WebVisit, Events)"]
    end
```

### How Data Flows End-to-End
1. **Authentication**: Users log in via `/login` (`POST /api/auth/login`) and receive a signed JWT containing their roles (`Admin`, `Marketer`, `Analyst`, `Viewer`).
2. **Connection Resolution**: For every Sitecore query, `ISitecoreConnectionResolver` resolves the active `SitecoreInstance` from the `SitecoreInstances` / `DataSources` tables (decrypting `EncryptedConnectionConfig` with ASP.NET Core Data Protection) and falls back to environment variables (`.env.staging` / `ConnectionStrings.config`) when no DB override is saved.
3. **Live Sitecore Aggregation**:
   - **Reporting DB** supplies visits, pageviews, engagement value, bounces, daily goal conversions, campaigns, channels, devices, countries, and audience segments.
   - **Master & Web DBs** compare authored vs. published items, detect unpublished field/item changes, check SEO metadata fields, and resolve GUIDs to human-readable Sitecore item names.
   - **ReferenceData DB** (`xdb_refdata.Definitions`) provides fallback resolution for marketing definition monikers (channels, campaigns, goals).
   - **xConnect OData** supplies anonymized visitor journey sequences (`Interactions` + `Events` + `WebVisit`) and distinct contact counts via mutual-TLS client certificates (Windows Certificate Store thumbprint or uploaded `.pfx`).
4. **AI & Predictive Processing**:
   - **AI Assistant** calls Gemini or OpenAI using strictly typed backend tools (`AnalyticsToolRegistry`)—the LLM never writes or executes SQL.
   - **Predictive Analytics** fits an OLS linear trend + 7-day day-of-week seasonality model over the last 90 days of daily visits and goal conversions, validates on an 80/20 holdout split (`MAE`, `R²`), and projects 7–60 days forward.

---

## 3. Application Modules (All 12 Pages)

| Page | Route | What It Does | Data Sources Used |
|---|---|---|---|
| **Overview** | `/` | Executive KPIs (Visits, Pageviews, Engagement, Bounce Rate, Conversions, Conversion Rate), period-over-period comparisons, traffic & conversion trend charts, device & geo breakdown | Reporting DB + xConnect |
| **AI Assistant** | `/ai-assistant` | Conversational marketing Q&A backed by deterministic tool calls and saved conversation history | Gemini / OpenAI + All Providers + App DB |
| **Marketing Insights** | `/insights` | Automated anomaly/trend insights with supporting evidence and business impact | Reporting DB + App DB |
| **Customer Journeys** | `/journeys` | Entry/exit page sequences, visitor counts, and goal completion rates | xConnect OData (`Interactions` / `Events`) |
| **Audience Segments** | `/segments` | Segment performance (visits, conversions, engagement) resolved from Sitecore segment definitions | Reporting DB + Master DB |
| **Content Performance** | `/content` | Master vs. Web publish status, unpublished change detection, SEO metadata audit (auto-discovers `/sitecore/content/*/Home` or uses configured `ContentRootPath`) | Master DB + Web DB |
| **Campaign Intelligence** | `/campaigns` | Campaign visits vs. goal conversions, engagement scores, and conversion rates with resolved campaign & channel names | Reporting DB + Master DB + ReferenceData DB |
| **Opportunity Finder** | `/opportunities` | Prioritized optimization opportunities (drop-off paths, low-converting pages) with persisted workflow status (`New`, `In Progress`, `Resolved`, etc.) | Reporting DB + xConnect + App DB |
| **Predictive Analytics** | `/predictive` | 7–60 day traffic & conversion forecast with confidence bands, Holdout `MAE` & `R²`, using native C# (`linear-seasonality-csharp-v1.0`) or optional Python `scikit-learn` | Reporting DB (`Fact_SystemMetrics` + `Fact_GoalMetrics`) |
| **Data Sources** | `/data-sources` | Live health diagnostics & latency checks for App SQL DB, Reporting, Master, Web, xConnect, and AI provider, plus manual sync trigger | All Connectors |
| **Reports** | `/reports` | Executive summary report generator with CSV/JSON export | Reporting DB |
| **Settings** | `/settings` | Admin multi-instance registry: register/edit instances, set default, paste `ConnectionStrings.config` XML, upload `.pfx` certs, configure `ContentRootPath`/exclusions, test live connections, and save encrypted credentials | App DB (Encrypted) + Live Connectors |

---

## 4. Security & Governance

- **Read-Only Enforcement**: Every Sitecore `SqlConnectionStringBuilder` sets `ApplicationIntent = ApplicationIntent.ReadOnly` and executes `SELECT`-only queries. xConnect uses `HttpClient.GetAsync` only.
- **Encrypted Credential Storage**: Per-instance connection strings and `.pfx` credentials are encrypted at rest in `DataSource.EncryptedConnectionConfig` using ASP.NET Core `IDataProtectionProvider`.
- **Role-Based Access Control (RBAC)**: JWT Bearer authentication with `Admin`, `Marketer`, `Analyst`, and `Viewer` roles. Connection editing and testing endpoints require `[Authorize(Roles = "Admin")]`.
- **No Arbitrary AI SQL**: The AI Assistant can only invoke predefined, parameterized C# analytics methods.

---

## 5. Build, Deployment & Operations

### Local Development
- **Backend**: `cd backend; dotnet test` (20/20 xUnit tests passing) and `dotnet run --project src/SitecoreIntelligence.Api`
- **Frontend**: `cd frontend; npm run build` (16/16 routes) and `npm run dev`

### Windows VM Deployment (`C:\Apps\SitecoreIntelligence`)
1. **Publish API + Standalone Frontend + Idempotent DB Script**:
   ```powershell
   .\deploy\scripts\publish-all.ps1 -ApiBaseUrl "http://localhost:5050"
   ```
2. **Start Both Services (One-Click)**:
   ```powershell
   .\deploy\scripts\start-vm.ps1
   ```
   - Loads `deploy\scripts\.env.staging` (auto-generating a secure JWT key on first run).
   - Auto-loads `Master`, `Web`, `Reporting`, and `xConnect` settings if `SITECORE_CONFIG_PATH` is set.
   - Launches the .NET API on port `5050` and Next.js standalone server on port `3000`.

---

## 6. Roadmap for Global / Public Distribution

To distribute the platform publicly for any external organization to self-host or run in Docker:
1. **First-Run Admin Setup**: Add a `/setup` screen when `Users` is empty so no default credentials are needed.
2. **Docker Compose + Same-Origin `/api` Proxy**: Package App DB + API + Frontend in `docker-compose.yml` with Next.js `/api/*` rewrites.
3. **Persistent Data Protection Keys & Hangfire Caching**: Store encryption keys in SQL Server (`PersistKeysToDbContext`) and schedule Hangfire background syncs for high-volume production Sitecore databases.
4. **AI Privacy & User Management UI**: Add PII scrubbing before LLM calls, configurable OpenAI-compatible endpoints (Azure OpenAI / local LLM), and an Admin user-management screen in `/settings`.
