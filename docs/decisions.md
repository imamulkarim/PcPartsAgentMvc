# Decisions (ADR Log)

- ADR-001 (Database and Vectors): Use one PostgreSQL database with `pgvector` for catalog, orders, chat history, and PDF embeddings. No in-memory vector store or Python sidecar.
- ADR-002 (Order Creation): Require `PrepareOrderDraft` plus active `PendingOrderDraft` session state and explicit confirmation. Totals, discounts, and VAT are server-calculated and never trusted from model output.
- ADR-003 (Cancellation Policy): Combine DB `OrderStatus`/age with section-aware cited PDF RAG. The DB verdict and concise policy summary are separate, and user-facing text excludes raw RAG trust markers.
- ADR-004 (Skills Split): Repository coding-agent skills live in `.agents/skills/`; runtime MAF skills live only in `src/PcPartsAgentMvc.Web/Storage/maf-skills/`.
- ADR-005 (AI Packages): Use Microsoft Extensions AI/OpenAI-compatible MAF packages. Do not add A2A hosting or in-memory vector connectors within the current scope.
- ADR-006 (Domain Schema): Keep the flat `ComputerPart` catalog and snapshot names, SKUs, quantities, prices, and line totals on `OrderDetail`.
- ADR-007 (Chat State): Keep `ChatSession.StateJson` for pending draft/session state separate from `ChatTurn` message transcripts. Messages retain source tags for internal safety and auditability.
- ADR-008 (Workflow and Guardrails): Route all chat support intents through `OrderSupportWorkflow`, token budgeting, structured logging, domain scope, and output sanitization. PII-free metrics use bounded intent/tool labels.
- ADR-009 (Container Runtime): Publish the web app as a non-root UID 1654 image on container port 8080. Host port `8081` avoids conflict with pgAdmin. Migrations/seeding remain idempotent and start only after PostgreSQL is healthy.
- ADR-010 (Observability): Use `prometheus-net.AspNetCore` for HTTP and bounded AI workflow metrics. Prometheus scrapes `web:8080/metrics`; Grafana consumes pre-provisioned Prometheus datasource at `prometheus:9090`.
- ADR-011 (Secret and Config Handling): Database and AI secrets are supplied by environment/user-secret configuration, never baked into images or docs. Grafana and database setup remain overridable through environment placeholders.