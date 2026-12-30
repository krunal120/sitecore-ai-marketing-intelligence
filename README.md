# Sitecore AI Marketing Intelligence Platform

An independent, enterprise-grade AI-powered Marketing Intelligence Platform designed to integrate in **strictly READ-ONLY mode** with **Sitecore XP 10.5**.

The platform transforms raw Sitecore analytics, content, campaign, and visitor journey data into actionable marketing intelligence—without requiring any modifications to the Sitecore installation or deployment inside the Sitecore solution.

---

## Key Capabilities

- **Executive AI Marketing Dashboard**: KPIs, period-over-period comparisons, traffic/conversion trends, device & geo distribution, and downloadable reports.
- **Conversational AI Marketing Assistant**: Natural-language analytics Q&A powered by OpenAI tool-calling against validated backend analytics functions (never arbitrary SQL).
- **Automated Marketing Insights & Opportunity Finder**: Evidence-based trend detection and prioritized action items with workflow tracking.
- **Customer Journey & Content Performance**: Funnel/path analysis, Master vs. Web publication comparison, SEO metadata checks, and campaign intelligence.
- **Provider Abstraction**: Seamless switching between `Mock` (local development) and `Sitecore` (Staging/Production) via Dependency Injection.
- **Multi-Instance Ready**: Tenant-isolated architecture prepared for multiple Sitecore XP instances.

---

## Technology Stack

| Layer | Technology |
|---|---|
| **Frontend** | Next.js (App Router), React, TypeScript, Tailwind CSS, Recharts, Lucide Icons |
| **Backend** | ASP.NET Core Web API (.NET 8 LTS), C#, Entity Framework Core, Hangfire |
| **Application DB** | Microsoft SQL Server (isolated from Sitecore databases) |
| **AI Integration** | OpenAI API (Function/Tool Calling, Structured JSON) *(Phase 3)* |
| **Predictive Analytics** | Python, scikit-learn *(Phase 7)* |
| **Sitecore Target** | Sitecore XP 10.5 (Reporting DB, Master DB, Web DB, xConnect, Reference Data — Read-Only) |

---

## Local Development Prerequisites

- [.NET 8.0 SDK (LTS)](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Node.js 20+ LTS & npm](https://nodejs.org/)
- SQL Server (LocalDB `MSSQLLocalDB` or SQL Server 2022+)

---

## Quick Start (Local Development)

### 1. Backend (ASP.NET Core Web API)

```powershell
cd "d:\AACN Analytics tool\backend"
dotnet restore
dotnet build
dotnet run --project src/SitecoreIntelligence.Api
```

By default in `Development`, the backend:
- Uses `AnalyticsProvider = Mock` (realistic mock analytics data, clearly labeled in the UI).
- Connects to `(localdb)\MSSQLLocalDB` database `SitecoreIntelligence_Dev` and applies EF Core migrations automatically on startup.
- Exposes Swagger/OpenAPI at `http://localhost:5050/swagger` and health checks at `http://localhost:5050/health`.

### 2. Frontend (Next.js)

```powershell
cd "d:\AACN Analytics tool\frontend"
npm install
npm run dev
```

Open `http://localhost:3000` in your browser.

### 3. Default Local Development Credentials

On first run in `Development`, the database seeds a default administrator account for local testing:
- **Email**: `admin@sitecoreintel.local`
- **Password**: `Admin@12345!`

> Change or remove seeded credentials in Staging/Production; use environment variables or secret stores for all sensitive configuration.

---

## Environment Configuration

The backend supports `Development`, `Staging`, and `Production` via:
- `appsettings.Development.json`
- `appsettings.Staging.json`
- `appsettings.Production.json`

Never commit secrets, API keys, or VM connection strings to Git. Override via environment variables or User Secrets.

---

## Documentation

- [PROJECT-OVERVIEW.md](./PROJECT-OVERVIEW.md) — Executive summary, end-to-end architecture diagram, all 12 modules, security, deployment, and global roadmap.
- [SDLC-PLAYBOOK.md](./SDLC-PLAYBOOK.md) — 6-stage AI-native SDLC workflow, CI/CD gates, and engineering standards ([AGENTS.md](./AGENTS.md)).
- [ARCHITECTURE.md](./ARCHITECTURE.md) — System architecture, provider pattern, AI engine, database & security design.
- [DEPLOYMENT.md](./DEPLOYMENT.md) — Windows Server VM deployment (IIS, Node.js, HTTPS, rollback, troubleshooting).
- [SITECORE-INTEGRATION.md](./SITECORE-INTEGRATION.md) — Sitecore XP 10.5 read-only integration design, connectors, and schema discovery plan.
