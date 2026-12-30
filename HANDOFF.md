# HANDOFF.md
- Goal: Build a CV-ready .NET 10 MVC showcase for MAF (tools, DB chat history, pgvector PDF RAG, cancellation check, 2-step order draft, workflows, middleware, security).
- Verified Done: Requirements reviewed; PostgreSQL + pgvector chosen; UglyToad.PdfPig for PDF ingestion; coding vs. MAF runtime skills separated; architecture, domain schema, and instruction files finalized.
- Remaining: Slices 1–6 (see `docs/plan.md`).
- Key Decisions: Single PostgreSQL + pgvector DB; two-step order draft confirmation; deterministic status + PDF citation for cancellations; exact domain contracts in `docs/architecture.md`.
- Files Touched: AGENTS.md, HANDOFF.md, CLAUDE.md, .github/copilot-instructions.md, docs/plan.md, docs/architecture.md, docs/decisions.md.
- Last Build Status: Not yet run.
- Blockers / Gotchas: Pin exact `Microsoft.Agents.AI.*` package versions and verify `pgvector` schema setup on Slice 1; place `terms-and-conditions.pdf` under `src/PcPartsAgentMvc.Web/wwwroot/docs/`.
- Single Next Step: Scaffold `PcPartsAgentMvc.slnx`, `src/PcPartsAgentMvc.Web` (`net10.0` MVC), `tests/PcPartsAgentMvc.Tests`, and EF Core DB context + seeded domain entities per `docs/architecture.md`.