## Summary
Describe the changes and motivation.

## Verification Checklist
- [ ] `dotnet build ReelManager/ReelManager.sln -c Release` passes with 0 warnings, 0 errors
- [ ] `ClientApp` `npm run lint && npm run typecheck && npm run build` passes
- [ ] `ReelManagerDeskop` `npm run build` passes
- [ ] Single `appsettings.json` rule preserved (no `.env`, no env-specific `appsettings.*.json`)
- [ ] No Entity Framework, Prisma, or API versioning introduced
- [ ] Database changes tested across affected SQL provider scripts
