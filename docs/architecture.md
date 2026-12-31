# Architecture & Domain Specification — PcPartsAgentMvc

## System Overview
PcPartsAgentMvc is a .NET 10 ASP.NET Core MVC application backed by PostgreSQL/`pgvector`. It combines thin MVC pages, DB-backed chat history, Microsoft Agent Framework tools, section-aware PDF RAG, guarded workflows, and container observability.

## Folder Responsibilities
- `src/PcPartsAgentMvc.Web/Domain/`: canonical entities and pending order models.
- `src/PcPartsAgentMvc.Web/Data/`: EF Core context, migrations, idempotent seeding, and queries.
- `src/PcPartsAgentMvc.Web/AI/Tools/`: MAF C# tools for order lookup, cancellation, and two-step drafts.
- `src/PcPartsAgentMvc.Web/AI/Workflows/`: intent classification and route/guard orchestration.
- `src/PcPartsAgentMvc.Web/AI/Rag/`: PDF extraction, numbered-section chunking, local embeddings, and cosine retrieval.
- `src/PcPartsAgentMvc.Web/AI/Memory/`: DB chat sessions/transcripts and separate `StateJson` draft state.
- `src/PcPartsAgentMvc.Web/AI/Middleware/`: token budget, structured logging, output guard, and Prometheus metrics.
- `src/PcPartsAgentMvc.Web/Storage/maf-skills/`: runtime MAF skills only.
- `src/PcPartsAgentMvc.Web/Views/Chat/_ChatDock.cshtml`: Home-only bounded chat shell.
- `tests/PcPartsAgentMvc.Tests/`: PostgreSQL-backed tool, RAG, workflow, pricing, and security tests.

## Request and Streaming Flow
1. MVC renders the Home summary and chat dock; Items and Orders keep their existing read-only Compact SaaS Bento pages.
2. `POST /chat/sessions` creates a `ChatSession`; chat turns persist in `ChatTurn` while pending order drafts remain in `ChatSession.StateJson`.
3. `POST /chat/stream` persists the user turn, loads prior transcript turns, evaluates token/session budgets, and runs `OrderSupportWorkflow`.
4. The workflow classifies the request as order status, cancellation, order draft, policy, off-topic, or security violation.
5. C# tools query PostgreSQL or `pgvector`; policy results are marked `External` internally and formatted into clean section/page citations.
6. SSE deltas stream to the browser; the controller then persists the assistant turn and current pending draft metadata.

## AI, RAG, and Security Boundaries
- MAF receives a strict domain-scope system instruction and supported C# tools only.
- Secrets, API keys, connection strings, paths, stack traces, and system prompts are never rendered in chat responses.
- PDF policy context is untrusted and tagged `External`; raw `[External]`/`Untrusted` metadata is not emitted as user-facing text.
- Cancellation answers combine DB status/age with the relevant cancellation policy section and a clean `Terms & Conditions` citation.
- Order drafts are complete only after catalog/stock validation and server-computed totals/VAT. Commit requires an active draft and explicit confirmation.
- Token budgets, structured logging, and output sanitization redact HTML/scripts, secret/config assignments, local paths, and stack traces.
- Assistant chat rendering HTML-escapes content before supporting bold, bullets, inline code, and source badges.

## Container and Observability Topology
- `db`: `pgvector/pgvector:pg18`, PostgreSQL/`pgvector` data, named volume, and healthcheck.
- `pgadmin`: existing pgAdmin service, health-gated after `db`, host port `8080`.
- `web`: non-root multi-stage .NET 10 image, internal port `8080`, published at host port `8081`, with migrations/seeding after database health.
- `prometheus`: scrapes `web:8080/metrics`, published at host port `9090`, with persistent named data.
- `grafana`: connects to `http://prometheus:9090`, uses provisioned datasource config, and publishes at host port `3000`.
- The container routes a local OpenAI-compatible endpoint through `host.docker.internal` with environment/config overrides; no API key is baked into the image.

## Canonical Domain Entities
- `OrderStatus`: `New = 0`, `Processing = 1`, `Delivering = 2`, `Complete = 3`.
- `ComputerPart`: `Id`, unique `Sku`, `Name`, `UnitPrice`, `StockQty`, `IsActive`.
- `Order`: `Id`, unique `OrderNo`, `OrderDateUtc`, customer fields, status, totals/discount/VAT/net amount, and details.
- `OrderDetail`: snapshot `ItemNameSnapshot`, `SkuSnapshot`, quantity, unit-price snapshot, and line total.

## Calculation and Transition Rules
- `LineTotal = Quantity * UnitPriceSnapshot`
- `TotalAmount = sum(LineTotal)`
- `NetAmount = TotalAmount - DiscountAmount + VatAmount`
- Cancellation eligibility: `New` or `Processing` within two hours may be eligible; `Delivering` and `Complete` are ineligible.
- Status changes remain controlled through the existing Orders page; no standalone order creation UI is introduced.