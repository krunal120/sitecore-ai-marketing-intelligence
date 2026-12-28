# Deployment Guide — Windows Server VM (Sitecore XP 10.5)

This guide covers deploying the **Sitecore AI Marketing Intelligence Platform** as an independent external application on your Windows Server VM alongside an existing Sitecore XP 10.5 installation.

Zero modifications to Sitecore are required.

---

## 1. Windows Server VM Prerequisites

- **.NET 8.0 Hosting Bundle** (includes .NET 8 Runtime + ASP.NET Core Module v2 for IIS)
- **IIS** with:
  - **URL Rewrite** module
  - **Application Request Routing (ARR)** (enable Proxy in ARR Server Proxy Settings if reverse-proxying Next.js via IIS)
- **Node.js 20+ LTS** (for Next.js standalone server, or Docker Engine/Desktop)
- **SQL Server** for the isolated `SitecoreIntelligence` application database
- **Read-Only SQL Login** on Sitecore databases (`Reporting`, `Master`, `Web`) with `db_datareader` only
- **xConnect Client Certificate** (optional, read access for the API IIS AppPool identity if xConnect is enabled)

---

## 2. Build & Publish Package (From Local Machine)

Run the publish script from PowerShell:

```powershell
cd "d:\AACN Analytics tool"
.\deploy\scripts\publish-all.ps1 -ApiBaseUrl "https://analytics-api.yourdomain.local"
```

This generates:
- `publish\api\` — ASP.NET Core Release build + `web.config` ([api-web.config](./deploy/iis/api-web.config))
- `publish\frontend\` — Next.js standalone production build + reverse-proxy `web.config` ([frontend-reverse-proxy-web.config](./deploy/iis/frontend-reverse-proxy-web.config))
- `publish\database\SitecoreIntelligence_Idempotent.sql` — Idempotent EF Core schema script

---

## 3. Application Database Setup

1. Create an empty SQL Server database named `SitecoreIntelligence` (do **not** use any Sitecore database).
2. Execute `publish\database\SitecoreIntelligence_Idempotent.sql` against `SitecoreIntelligence`.
3. Grant the API service account `db_owner` (or `db_datareader`, `db_datawriter`, `db_ddladmin` for Hangfire) on `SitecoreIntelligence` only.

---

## 4. Environment Variables & Secrets

Configure these on the Windows Server VM (System Environment Variables or IIS AppPool `environmentVariables` — **never** commit secrets to Git):

| Variable | Example / Purpose |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Staging` or `Production` |
| `ConnectionStrings__AppDatabase` | Connection string to `SitecoreIntelligence` |
| `Analytics__Provider` | `Sitecore` (or `Mock` for initial smoke testing) |
| `Jwt__SecretKey` | Strong 32+ char random signing key |
| `Cors__AllowedOrigins__0` | `https://analytics.yourdomain.local` |
| `OpenAI__ApiKey` | OpenAI API key (for Phase 3 AI Assistant) |
| `Sitecore__ReportingConnectionString` | Read-only SQL connection to Sitecore Reporting DB |
| `Sitecore__MasterConnectionString` | Read-only SQL connection to Sitecore Master DB |
| `Sitecore__WebConnectionString` | Read-only SQL connection to Sitecore Web DB |
| `Sitecore__XConnectUrl` | Sitecore xConnect base URL |

---

## 5. IIS & Node.js Hosting Setup

### Backend API (IIS)
1. Copy `publish\api\` to `C:\inetpub\SitecoreIntelligence\api\`.
2. Create an IIS Application Pool with **.NET CLR Version = No Managed Code** and **Integrated** pipeline.
3. Create an IIS Site pointing to `C:\inetpub\SitecoreIntelligence\api\` with an HTTPS binding.
4. Ensure `ASPNETCORE_ENVIRONMENT` in `web.config` matches `Staging` or `Production`.

### Frontend (Node.js + IIS Reverse Proxy)
1. Copy `publish\frontend\` to `C:\inetpub\SitecoreIntelligence\frontend\`.
2. Run `node C:\inetpub\SitecoreIntelligence\frontend\server.js` on `127.0.0.1:3000` (managed by NSSM / Windows Service / PM2).
3. Create an IIS Site pointing to `C:\inetpub\SitecoreIntelligence\frontend\` with an HTTPS binding; the included `web.config` reverse-proxies traffic to `http://127.0.0.1:3000`.

### Docker Alternative
Use [docker-compose.yml](./deploy/docker/docker-compose.yml) with environment variables supplied via `.env` (never committed).

---

## 6. Deployment Validation

1. Open `https://analytics-api.yourdomain.local/health` → must return `Healthy`.
2. Sign in to the frontend at `https://analytics.yourdomain.local/login`.
3. Open **Data Sources** (`/data-sources`) and click **Run Diagnostics** to verify Application DB, Sitecore DBs, and OpenAI status.

---

## 7. Rollback & Troubleshooting

- **Rollback**: Stop the IIS AppPool and Node.js service, restore the previous `api\` and `frontend\` folders, and restart. No Sitecore files or databases are affected.
- **API 500.30 / Startup Failure**: Check `C:\inetpub\SitecoreIntelligence\api\logs\stdout_*.log` and Windows Event Viewer.
- **CORS Errors**: Verify `Cors__AllowedOrigins__0` matches the exact HTTPS origin of the frontend.
