## Summary
<!-- Describe what changed and why -->

## Affected Areas
- [ ] Backend (`Domain` / `Application` / `Infrastructure` / `Api`)
- [ ] Frontend (`frontend/src`)
- [ ] Deployment / Docs

## Security & Sitecore Governance Checklist
- [ ] All Sitecore SQL access remains strictly `ApplicationIntent=ReadOnly` (`SELECT` only)
- [ ] All xConnect OData calls remain `HTTP GET` only
- [ ] No hardcoded tenant names, URLs, passwords, or API keys committed
- [ ] Any new LLM usage goes through typed/parameterized data (no arbitrary AI SQL)

## Verification
- [ ] `cd backend && dotnet test` passed
- [ ] `cd frontend && npm run lint && npm run build` passed
