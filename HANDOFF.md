# HANDOFF.md
- Goal: Deliver the .NET 10 MVC PcPartsAgentMvc showcase with MAF, PostgreSQL chat history, policy RAG, order support, and hardened workflow controls.
- Verified Done: Slice 5 is complete. The Home-only chat dock uses a bounded flex layout with independent transcript/history scrolling, opaque header/compose sections, and auto-scroll on session load and streamed content. The existing Compact SaaS Bento styling and other pages are unchanged.
- Remaining: Slice 6 only.
- Key Decisions: No schema, seed, workflow, or security-rule changes in this bugfix pass. The runsettings file remains unchanged. Full test command from the repository root: `dotnet test PcPartsAgentMvc.slnx --settings tests\PcPartsAgentMvc.Tests\test.runsettings`.
- Files Touched: `src/PcPartsAgentMvc.Web/Views/Chat/_ChatDock.cshtml`; `src/PcPartsAgentMvc.Web/wwwroot/css/site.css`; `src/PcPartsAgentMvc.Web/wwwroot/js/chat-dock.js`; `plan.md`; `docs/plan.md`; `HANDOFF.md`.
- Migration Status: None; no database schema changes.
- Build/Test Status: `dotnet build PcPartsAgentMvc.slnx` succeeded with 0 errors. `dotnet test PcPartsAgentMvc.slnx --settings tests\PcPartsAgentMvc.Tests\test.runsettings` passed all 35 tests with 0 skipped. Existing NU1902/NU1903 advisories for `System.Security.Cryptography.Pkcs` 9.0.0 remain non-blocking.
- Blockers / Gotchas: None.
- Single Next Step: Slice 6 — finalize the architecture/decision docs, verify no secrets are committed, and run the final full build/test pass.
