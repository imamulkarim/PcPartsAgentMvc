# Implementation Plan — PcPartsAgentMvc

## Slice 1: Solution, Database Schema & MVC Pages
- [x] Scaffold `net10.0` MVC + test project, EF Core DB context (PostgreSQL + `pgvector`), seeded `ComputerPart` (read-only) & sample `Order`/`OrderDetail` records per `docs/architecture.md`.
- [x] Build `Items` (read-only), `Orders` (details + status dropdown), and `Home` (summary + PDF link opening in new tab).
- [x] Acceptance: `dotnet build` and `dotnet test` pass; all 3 pages render from DB.

## Slice 2: Chat Shell & DB-Backed Session History
- [x] Persist `ChatSession` and `ChatTurn` in DB (separate from session state bag); add left history sidebar, new session button, and streaming endpoint.
- [x] Add 4 quick-suggestion buttons in `Views/Chat/_ChatDock.cshtml` that pre-fill the chat input (without auto-sending) for:
    1. Order status: `"Give me the status of Order: ORD-2026-0001"`
    2. Cancellation check: `"Can I cancel Order: ORD-2026-0001?"`
    3. Create order: `"I want to create a new order"`
    4. Policy question: `"What is your refund and delivery policy?"`
- [x] Acceptance: Reloading or switching sessions restores transcripts from DB; clicking any suggestion button populates the prompt box.

## Slice 3: MAF Agent, Tools, Cancellation Check & Two-Step Order Draft
- [x] Register `IChatClient` + C# tools (`GetOrderStatus`, `CheckOrderCancellationEligibility`, `PrepareOrderDraft`, `ConfirmCreateOrder`).
- [x] Enforce server-side totals/VAT and explicit confirmation UI before creating an order.
- [x] Acceptance: Agent answers order status, checks cancellation eligibility, and requires confirmation to create orders.

## Slice 4: PDF RAG (`UglyToad.PdfPig` + `pgvector`) & Runtime Skills
- [x] Parse `wwwroot/docs/terms-and-conditions.pdf` with `UglyToad.PdfPig`, store embeddings in `pgvector`, and isolate MAF runtime skills under `Storage/maf-skills/`.
- [x] Stamp RAG context with `External` source metadata and return section/chunk citations.
- [x] Acceptance: Cancellation, refund, and delivery questions return grounded, cited answers.

## Slice 5: Multi-Step Workflow, Middleware & Security Hardening
- [x] Implement `OrderSupportWorkflow` (classify -> policy/order/draft branch -> guard).
- [x] Route order status, cancellation with cited policy, order drafts, policy questions, off-topic requests, and security violations.
- [x] Add `TokenBudgetMiddleware` (configurable limits and UI readout), `AgentLoggingMiddleware`, and `OutputGuardMiddleware`.
- [x] Add tests for all intent classifications, token limits, output redaction, refusals, and workflow routing; existing PostgreSQL order-draft tests cover server pricing and explicit confirmation.
- [x] Acceptance: The complete PostgreSQL-backed suite passes with 35 tests and 0 skipped using the repository runsettings file.

## Slice 5B: Containerization & Prometheus/Grafana Observability
- [ ] Add multi-stage `Dockerfile` for `PcPartsAgentMvc` (exposing `/metrics` via `prometheus-net.AspNetCore` and structured console logs without leaking secrets/PII).
- [ ] Add `monitoring/prometheus.yml` (and optional Grafana provisioning) and merge `web`, `prometheus`, and `grafana` into the root `docker-compose.yml`.
- [ ] Acceptance: Single `docker compose up -d --build` brings up `db`, `pgadmin`, `web`, `prometheus`, and `grafana`; `web:8080/metrics` is scraped (`UP` in Prometheus targets).

## Slice 6: Polish & CV Verification
- [ ] Finalize `docs/architecture.md`, `docs/decisions.md`, and `README.md`; verify zero secrets in Git; run full build/test pass.