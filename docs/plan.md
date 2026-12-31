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
- [ ] Implement `OrderSupportWorkflow` (classify -> policy/order/draft branch -> guard).
- [ ] Verify `CheckOrderCancellationEligibility` end-to-end inside the workflow by combining **Slice 3** (DB `OrderStatus`/age) with **Slice 4** (cited PDF cancellation clause).
- [ ] Add `TokenBudgetMiddleware` (check & UI readout), `AgentLoggingMiddleware`, and `OutputGuardMiddleware`.
- [ ] Verify secret/config refusal, output sanitization, off-topic refusal, and two-step order security with unit tests.
- [ ] Acceptance: Security and pricing tests pass; oversized prompts surface token limits cleanly.

## Slice 6: Polish & CV Verification
- [ ] Finalize `docs/architecture.md` and `docs/decisions.md`, verify zero secrets in Git, run full build/test pass.