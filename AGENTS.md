# Repository Engineering Guidelines (`AGENTS.md`)

This file defines the engineering, security, and verification standards for **Sitecore AI Marketing Intelligence Platform** across all human and AI-assisted contributions.

## 1. Non-Negotiable Architecture & Security Rules
- **Strictly Read-Only Sitecore Access**: Never execute `INSERT`, `UPDATE`, `DELETE`, `ALTER`, or publishing calls against Sitecore (`Master`, `Web`, `Reporting`, `ReferenceData`, or `xConnect`). Always set `ApplicationIntent=ReadOnly` on Sitecore SQL connections and use `HTTP GET` only for xConnect OData.
- **No Secrets in Git**: Never commit API keys (`Gemini`, `OpenAI`), SQL passwords, `.pfx` certificates, or `.env.staging` files. Use environment variables or encrypted `DataSource.EncryptedConnectionConfig`.
- **No Arbitrary AI SQL**: LLMs may only call strongly-typed, parameterized methods in `AnalyticsToolRegistry` or receive pre-aggregated JSON snapshots.
- **Tenant & Environment Isolation**: Always scope persisted insights, opportunities, and connections by `SitecoreInstanceId` via `ISitecoreConnectionResolver`.

## 2. Build & Verification Commands (Required Before Commit)
- **Backend**:
  ```powershell
  cd backend
  dotnet test
  ```
- **Frontend**:
  ```powershell
  cd frontend
  npm run lint
  npm run build
  ```

## 3. SDLC Workflow
1. **Specify & Plan**: Define scope, affected layers (`Domain` → `Application` → `Infrastructure` → `Api` → `frontend`), and acceptance criteria before editing.
2. **Implement Small & Clean**: Keep changes focused; preserve existing comments/docstrings; never hardcode tenant-specific names, URLs, or credentials.
3. **Verify**: Run `dotnet test`, `npm run lint`, and `npm run build` after the final edit.
4. **Review & Release**: Use feature branches + Pull Requests against `main`; verify CI passes before merging and publishing to VM/production.
