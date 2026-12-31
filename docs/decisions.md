# Decisions (ADR Log)

- ADR-001 (DB & Vectors): Single PostgreSQL + `pgvector` database for relational data, chat history, and PDF embeddings (no in-memory DB).
- ADR-002 (Order Creation): Two-step draft + explicit confirmation with server-calculated totals, discounts, and VAT.
- ADR-003 (Cancellation Check): Combine DB `OrderStatus` and order age with PDF RAG citations; never let LLM guess alone.
- ADR-004 (Skills Split): Repo coding-agent skills in `.agents/skills/`; MAF runtime skills in `Storage/maf-skills/`.
- ADR-005 (Packages): Keep `OpenAI`, `Workflows`, `Harness` (optional); omit `A2A` and `InMemory` vector connectors unless scope changes.
- ADR-006 (Domain Schema): Flat `ComputerPart` table (no group/subgroup/supplier tables) and snapshotted line prices on `OrderDetail`.