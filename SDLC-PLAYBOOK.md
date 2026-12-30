# AI-Native SDLC Playbook — Sitecore AI Marketing Intelligence Platform

This playbook defines our end-to-end Software Development Lifecycle (SDLC) following **spec-driven, guardrailed, test-verified** engineering practices.

---

## 1. The 6-Stage SDLC Loop

```mermaid
flowchart LR
    S1["1. Specify & Align"] --> S2["2. Plan & Design"]
    S2 --> S3["3. Implement (Guardrailed)"]
    S3 --> S4["4. Verify (Tests + Lint + Build)"]
    S4 --> S5["5. Review & CI Gate"]
    S5 --> S6["6. Release & Observe"]
```

### Stage 1 — Specify & Align
- Start every feature or bugfix with a clear problem statement, target route/endpoint, and measurable acceptance criteria.
- Confirm whether the change touches:
  - `SitecoreIntelligence.Domain` / `Application` (contracts, DTOs, services)
  - `SitecoreIntelligence.Infrastructure` (SQL/xConnect/AI/EF Core)
  - `SitecoreIntelligence.Api` (controllers, auth, DI)
  - `frontend` (Next.js pages, API client, UI components)

### Stage 2 — Plan & Design
- For multi-file or architectural changes, write and agree on a short implementation plan **before** editing code.
- Check `AGENTS.md` / `CLAUDE.md` invariants:
  - Strictly read-only Sitecore access (`ApplicationIntent=ReadOnly`, `HTTP GET` only).
  - Multi-instance safe (`ISitecoreConnectionResolver`, no hardcoded site names or hostnames).
  - AI prompts grounded strictly on deterministic backend metrics (no invented numbers, no arbitrary SQL).

### Stage 3 — Implement (Guardrailed)
- Work on short-lived branches (`feat/...`, `fix/...`, `docs/...`) off `main`.
- Keep functions small and single-purpose; reuse existing services (`IAICompletionService`, `ISitecoreConnectionResolver`, `DateRangeResolver`).
- Never commit `.env.staging`, API keys, connection strings, or `.pfx` certificates.

### Stage 4 — Verify (Mandatory Local Gate)
Every change must pass all checks **after the final edit**:
- **Backend unit tests**: `cd backend; dotnet test`
- **Frontend lint & production build**: `cd frontend; npm run lint; npm run build`
- **Live smoke test (when touching Sitecore/AI/UI)**: verify in staging (`http://localhost:3000`) and check API logs for warnings/errors.

### Stage 5 — Review & CI Gate
- Open a Pull Request using `.github/pull_request_template.md`.
- Automated GitHub Actions CI (`.github/workflows/ci.yml`) runs:
  - `backend`: `dotnet restore`, `dotnet build -c Release`, `dotnet test -c Release`
  - `frontend`: `npm ci`, `npm run lint`, `npm run build`
- Require passing CI + security checklist review before merging to `main`.

### Stage 6 — Release & Observe
1. Pull `main` on target host/VM.
2. Publish clean artifacts:
   ```powershell
   .\deploy\scripts\publish-all.ps1 -ApiBaseUrl "http://localhost:5050"
   ```
3. Launch and monitor Serilog output + `/health` + `/api/datasources/diagnostics`.
4. Roll back by checking out the previous tagged commit and re-running `publish-all.ps1` + `start-vm.ps1`.
